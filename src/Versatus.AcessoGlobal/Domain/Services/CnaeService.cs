using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Location;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Pagination;
using Versatus.Framework.Sequences;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Domain.Services;

public interface ICnaeService
{
    Task<PagedResult<CnaeResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo, CancellationToken ct = default);
    Task<CnaeResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default);
    Task<Result<CnaeResponseDto>> CriarAsync(SalvarCnaeDto dto, CancellationToken ct = default);
    Task<Result<CnaeResponseDto>> AtualizarAsync(int id, SalvarCnaeDto dto, CancellationToken ct = default);
    Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default);
}

// Origem: acesso.global/Cnae.cs (Validate:61-78, OnBeforeExecutarPersistir:82-98) e FCnae.cs (rotina 14).
// Spec: docs/spec_cadastro_cnae.md v1.0 — VAL-CN-01..04, VAL-CD-01, OP-CN-01..03, OP-CD-01, CN-D1.
public class CnaeService : ICnaeService
{
    private const string SequencialNome = "Cnae";
    private const int LimiteLookup = 50;

    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly IGeradorSequencial _sequencial;
    private readonly IContextoExecucao _contexto;
    private readonly IViolacaoChaveEstrangeira _fk;

    public CnaeService(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read, IGeradorSequencial sequencial,
        IContextoExecucao contexto, IViolacaoChaveEstrangeira fk)
    {
        _context = context;
        _read = read;
        _sequencial = sequencial;
        _contexto = contexto;
        _fk = fk;
    }

    public async Task<PagedResult<CnaeResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo,
        CancellationToken ct = default)
    {
        var query = _read.Cnaes.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(t => t.Descricao.Contains(search) || t.Classificacao.Contains(search));
        if (ativo.HasValue)
            query = query.Where(t => t.Ativo == ativo.Value);

        // SQL Server 2008: materializa antes de paginar.
        var todos = await query.OrderBy(t => t.Descricao).ToListAsync(ct);
        if (page < 1) page = 1;
        if (limit < 1) limit = 10;
        return new PagedResult<CnaeResponseDto>(todos.Skip((page - 1) * limit).Take(limit).Select(ParaDto).ToList(), todos.Count);
    }

    public async Task<CnaeResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default)
    {
        var t = await _read.Cnaes.AsNoTracking().FirstOrDefaultAsync(x => x.IdCnae == id, ct);
        return t == null ? null : ParaDto(t);
    }

    public async Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default)
    {
        var query = _read.Cnaes.AsNoTracking().Where(t => t.Ativo);
        int? idExato = null;
        if (!string.IsNullOrWhiteSpace(texto))
        {
            var t = texto.Trim();
            // Só é id o número sem zero à esquerda: "0111" é o começo de uma classificação, não o id 111.
            if (int.TryParse(t, out var id) && id.ToString() == t) idExato = id;
            query = idExato.HasValue
                ? query.Where(x => x.IdCnae == id || x.Classificacao.Contains(t) || x.Descricao.Contains(t))
                : query.Where(x => x.Classificacao.Contains(t) || x.Descricao.Contains(t));
        }
        // O id exato vem primeiro: é como o Lookup resolve a descrição do valor gravado (o limite não pode cortá-lo).
        var lista = (await query.ToListAsync(ct))
            .OrderBy(x => x.IdCnae == idExato ? 0 : 1).ThenBy(x => x.Classificacao).ThenBy(x => x.Descricao);
        return lista.Take(LimiteLookup)
            .Select(x => new CadastroLookupDto(x.IdCnae.ToString(), DescricaoLookup(x.Classificacao, x.Descricao))).ToList();
    }

    /// <summary>CN-D1: "{Classificação} - {Descrição}" (há classificações repetidas no banco).</summary>
    public static string DescricaoLookup(string classificacao, string descricao) => $"{classificacao} - {descricao}";

    public async Task<Result<CnaeResponseDto>> CriarAsync(SalvarCnaeDto dto, CancellationToken ct = default)
    {
        var erro = Validar(dto);
        if (erro != null)
            return Result<CnaeResponseDto>.Fail(erro);

        var agora = DateTime.Now;
        var t = new Cnae
        {
            IdCnae = await _sequencial.ProximoAsync(SequencialNome, SequencialTipo.Geral, ct),
            IdUsuarioInclusao = _contexto.IdUsuario,
            DataInclusao = agora.Date,
            HoraInclusao = agora,
        };
        Aplicar(t, dto);
        _context.Cnaes.Add(t);
        await _context.SaveChangesAsync(ct);
        return Result<CnaeResponseDto>.Ok(ParaDto(t));
    }

    public async Task<Result<CnaeResponseDto>> AtualizarAsync(int id, SalvarCnaeDto dto, CancellationToken ct = default)
    {
        var t = await _context.Cnaes.FirstOrDefaultAsync(x => x.IdCnae == id, ct);
        if (t == null)
            return Result<CnaeResponseDto>.Fail(new ValidationError("IdCnae", $"CNAE com ID {id} não encontrado."));

        var erro = Validar(dto);
        if (erro != null)
            return Result<CnaeResponseDto>.Fail(erro);

        var agora = DateTime.Now;
        Aplicar(t, dto);
        t.IdUsuarioAlteracao = _contexto.IdUsuario;
        t.DataAlteracao = agora.Date;
        t.HoraAlteracao = agora;
        await _context.SaveChangesAsync(ct);
        return Result<CnaeResponseDto>.Ok(ParaDto(t));
    }

    public async Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default)
    {
        var t = await _context.Cnaes.FirstOrDefaultAsync(x => x.IdCnae == id, ct);
        if (t == null)
            return Result<bool>.Fail(new ValidationError("IdCnae", $"CNAE com ID {id} não encontrado."));

        _context.Cnaes.Remove(t);
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (_fk.Eh(e))
        {
            _context.ChangeTracker.Clear();
            return Result<bool>.Fail(new ValidationError("IdCnae", CadastroRegras.MsgEmUso));
        }
        return Result<bool>.Ok(true);
    }

    internal static ValidationError? Validar(SalvarCnaeDto dto) =>
        CadastroRegras.Obrigatorio("Descricao", "Descrição", dto.Descricao)                               // VAL-CN-01
        ?? CadastroRegras.Obrigatorio("Classificacao", "Classificação", dto.Classificacao)                // VAL-CN-02
        ?? CadastroRegras.Tamanho("Descricao", "Descrição", dto.Descricao, 200)                           // VAL-CD-01
        ?? CadastroRegras.Tamanho("Classificacao", "Classificação", dto.Classificacao, 9)
        ?? (dto.Classificacao!.Length < 7                                                                  // VAL-CN-03 (Cnae.cs:66)
            ? new ValidationError("Classificacao", MsgClassificacaoTamanho)
            : !TextoLegado.ValidarStringNumerica(dto.Classificacao)                                       // VAL-CN-04 (Cnae.cs:72)
                ? new ValidationError("Classificacao", MsgClassificacaoNumerica)
                : null);

    public const string MsgClassificacaoTamanho = "A classificação do CNAE, deve conter 7 (sete) caracteres numéricos.";
    public const string MsgClassificacaoNumerica = "A classificação do CNAE, deve conter SOMENTE caracteres numéricos.";

    private static void Aplicar(Cnae t, SalvarCnaeDto dto)
    {
        t.Descricao = dto.Descricao!;
        t.Classificacao = dto.Classificacao!; // a Classificação anterior fica como está (OP-CN-03)
        t.Ativo = dto.Ativo;
    }

    private static CnaeResponseDto ParaDto(Cnae t) =>
        new(t.IdCnae, t.Descricao, t.Classificacao, t.ClassificacaoAnterior, t.Ativo, t.IdUsuarioInclusao, t.DataInclusao, t.HoraInclusao,
            t.IdUsuarioAlteracao, t.DataAlteracao, t.HoraAlteracao);
}
