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

public interface IGrauInstrucaoService
{
    Task<PagedResult<GrauInstrucaoResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo, CancellationToken ct = default);
    Task<GrauInstrucaoResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default);
    Task<Result<GrauInstrucaoResponseDto>> CriarAsync(SalvarGrauInstrucaoDto dto, CancellationToken ct = default);
    Task<Result<GrauInstrucaoResponseDto>> AtualizarAsync(int id, SalvarGrauInstrucaoDto dto, CancellationToken ct = default);
    Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default);
}

// Origem: Gestao.RH/GrauInstrucao.cs (FormGrade, OnBeforeExecutarPersistir:61-77), rotina 142 (cadastro dinâmico). No Acesso
// Global até o MOD-09 existir (GI-D1). Spec: docs/spec_cadastro_natureza_grau.md v1.0 — VAL-GI-01/02, VAL-CD-01,
// OP-GI-01/02, OP-CD-01.
public class GrauInstrucaoService : IGrauInstrucaoService
{
    private const string SequencialNome = "GrauInstrucao";
    private const int LimiteLookup = 50;

    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly IGeradorSequencial _sequencial;
    private readonly IContextoExecucao _contexto;
    private readonly IViolacaoChaveEstrangeira _fk;

    public GrauInstrucaoService(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read, IGeradorSequencial sequencial,
        IContextoExecucao contexto, IViolacaoChaveEstrangeira fk)
    {
        _context = context;
        _read = read;
        _sequencial = sequencial;
        _contexto = contexto;
        _fk = fk;
    }

    public async Task<PagedResult<GrauInstrucaoResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo,
        CancellationToken ct = default)
    {
        var query = _read.GrausInstrucao.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(t => t.Descricao.Contains(search));
        if (ativo.HasValue)
            query = query.Where(t => t.Ativo == ativo.Value);

        // SQL Server 2008: materializa antes de paginar.
        var todos = await query.OrderBy(t => t.Descricao).ToListAsync(ct);
        if (page < 1) page = 1;
        if (limit < 1) limit = 10;
        return new PagedResult<GrauInstrucaoResponseDto>(todos.Skip((page - 1) * limit).Take(limit).Select(ParaDto).ToList(), todos.Count);
    }

    public async Task<GrauInstrucaoResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default)
    {
        var t = await _read.GrausInstrucao.AsNoTracking().FirstOrDefaultAsync(x => x.IdGrauInstrucao == id, ct);
        return t == null ? null : ParaDto(t);
    }

    /// <summary>NJ-D2: mostra a Descrição.</summary>
    public async Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default)
    {
        var query = _read.GrausInstrucao.AsNoTracking().Where(t => t.Ativo);
        int? idExato = null;
        if (!string.IsNullOrWhiteSpace(texto))
        {
            var t = texto.Trim();
            if (int.TryParse(t, out var id)) idExato = id;
            query = idExato.HasValue
                ? query.Where(x => x.IdGrauInstrucao == id || x.Descricao.Contains(t))
                : query.Where(x => x.Descricao.Contains(t));
        }
        // O id exato vem primeiro: é como o Lookup resolve a descrição do valor gravado (o limite não pode cortá-lo).
        var lista = (await query.ToListAsync(ct)).OrderBy(x => x.IdGrauInstrucao == idExato ? 0 : 1).ThenBy(x => x.Descricao);
        return lista.Take(LimiteLookup).Select(x => new CadastroLookupDto(x.IdGrauInstrucao.ToString(), x.Descricao)).ToList();
    }

    public async Task<Result<GrauInstrucaoResponseDto>> CriarAsync(SalvarGrauInstrucaoDto dto, CancellationToken ct = default)
    {
        var erro = Validar(dto);
        if (erro != null)
            return Result<GrauInstrucaoResponseDto>.Fail(erro);

        var agora = DateTime.Now;
        var t = new GrauInstrucao
        {
            IdGrauInstrucao = await _sequencial.ProximoAsync(SequencialNome, SequencialTipo.Geral, ct),
            IdUsuarioInclusao = _contexto.IdUsuario,
            DataInclusao = agora.Date,
            HoraInclusao = agora,
        };
        Aplicar(t, dto);
        _context.GrausInstrucao.Add(t);
        await _context.SaveChangesAsync(ct);
        return Result<GrauInstrucaoResponseDto>.Ok(ParaDto(t));
    }

    public async Task<Result<GrauInstrucaoResponseDto>> AtualizarAsync(int id, SalvarGrauInstrucaoDto dto, CancellationToken ct = default)
    {
        var t = await _context.GrausInstrucao.FirstOrDefaultAsync(x => x.IdGrauInstrucao == id, ct);
        if (t == null)
            return Result<GrauInstrucaoResponseDto>.Fail(new ValidationError("IdGrauInstrucao", $"Grau de instrução com ID {id} não encontrado."));

        var erro = Validar(dto);
        if (erro != null)
            return Result<GrauInstrucaoResponseDto>.Fail(erro);

        var agora = DateTime.Now;
        Aplicar(t, dto);
        t.IdUsuarioAlteracao = _contexto.IdUsuario;
        t.DataAlteracao = agora.Date;
        t.HoraAlteracao = agora;
        await _context.SaveChangesAsync(ct);
        return Result<GrauInstrucaoResponseDto>.Ok(ParaDto(t));
    }

    public async Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default)
    {
        var t = await _context.GrausInstrucao.FirstOrDefaultAsync(x => x.IdGrauInstrucao == id, ct);
        if (t == null)
            return Result<bool>.Fail(new ValidationError("IdGrauInstrucao", $"Grau de instrução com ID {id} não encontrado."));

        _context.GrausInstrucao.Remove(t);
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (_fk.Eh(e))
        {
            _context.ChangeTracker.Clear();
            return Result<bool>.Fail(new ValidationError("IdGrauInstrucao", CadastroRegras.MsgEmUso));
        }
        return Result<bool>.Ok(true);
    }

    internal static ValidationError? Validar(SalvarGrauInstrucaoDto dto) =>
        CadastroRegras.Obrigatorio("Descricao", "Descrição", dto.Descricao)                               // VAL-GI-01
        ?? CadastroRegras.Tamanho("Descricao", "Descrição", dto.Descricao, 50);                           // VAL-CD-01

    private static void Aplicar(GrauInstrucao t, SalvarGrauInstrucaoDto dto)
    {
        t.Descricao = dto.Descricao!;
        t.CodigoGrauInstrucao = dto.CodigoGrauInstrucao; // VAL-GI-02: int; vazio na tela vale 0, como no legado
        t.Ativo = dto.Ativo;
    }

    private static GrauInstrucaoResponseDto ParaDto(GrauInstrucao t) =>
        new(t.IdGrauInstrucao, t.Descricao, t.CodigoGrauInstrucao, t.Ativo,
            t.IdUsuarioInclusao, t.DataInclusao, t.HoraInclusao, t.IdUsuarioAlteracao, t.DataAlteracao, t.HoraAlteracao);
}
