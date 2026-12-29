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

public interface IPaisService
{
    Task<PagedResult<PaisResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo, CancellationToken ct = default);
    Task<PaisResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default);
    Task<Result<PaisResponseDto>> CriarAsync(SalvarPaisDto dto, CancellationToken ct = default);
    Task<Result<PaisResponseDto>> AtualizarAsync(int id, SalvarPaisDto dto, CancellationToken ct = default);
    Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default);
}

// Origem: acesso.global/Pais.cs (Validate:61-65, OnBeforeExecutarPersistir:70-86, ValidarCodigoBacen:92-112).
// Rotina 48 (FPais, tela fora do snapshot — CD-D1). Spec: docs/spec_cadastro_dinamico.md v1.0 — VAL-PA-01..04.
public class PaisService : IPaisService
{
    public const string MsgBacenVazio = "Deve ser informado o código do BACEN.";
    public const string MsgBacenTamanho = "O código do BACEN deve conter 4 caracteres numéricos.";
    public const string MsgBacenNumerico = "O código do BACEN deve conter somente caracteres numéricos.";
    private const string SequencialNome = "Pais";

    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly IGeradorSequencial _sequencial;
    private readonly IContextoExecucao _contexto;
    private readonly IViolacaoChaveEstrangeira _fk;

    public PaisService(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read, IGeradorSequencial sequencial,
        IContextoExecucao contexto, IViolacaoChaveEstrangeira fk)
    {
        _context = context;
        _read = read;
        _sequencial = sequencial;
        _contexto = contexto;
        _fk = fk;
    }

    public async Task<PagedResult<PaisResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo,
        CancellationToken ct = default)
    {
        var query = _read.Paises.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(p => p.Descricao.Contains(search));
        if (ativo.HasValue)
            query = query.Where(p => p.Ativo == ativo.Value);

        // SQL Server 2008: materializa antes de paginar.
        var todos = await query.OrderBy(p => p.Descricao).ToListAsync(ct);
        if (page < 1) page = 1;
        if (limit < 1) limit = 10;
        return new PagedResult<PaisResponseDto>(todos.Skip((page - 1) * limit).Take(limit).Select(ParaDto).ToList(), todos.Count);
    }

    public async Task<PaisResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default)
    {
        var p = await _read.Paises.AsNoTracking().FirstOrDefaultAsync(x => x.IdPais == id, ct);
        return p == null ? null : ParaDto(p);
    }

    public async Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default)
    {
        var query = _read.Paises.AsNoTracking().Where(p => p.Ativo);
        if (!string.IsNullOrWhiteSpace(texto))
        {
            var t = texto.Trim();
            query = int.TryParse(t, out var id)
                ? query.Where(p => p.IdPais == id || p.Descricao.Contains(t))
                : query.Where(p => p.Descricao.Contains(t));
        }
        var lista = await query.OrderBy(p => p.Descricao).ToListAsync(ct);
        return lista.Select(p => new CadastroLookupDto(p.IdPais.ToString(), p.Descricao)).ToList();
    }

    public async Task<Result<PaisResponseDto>> CriarAsync(SalvarPaisDto dto, CancellationToken ct = default)
    {
        var erro = Validar(dto);
        if (erro != null)
            return Result<PaisResponseDto>.Fail(erro);

        var agora = DateTime.Now;
        var p = new Pais
        {
            IdPais = await _sequencial.ProximoAsync(SequencialNome, SequencialTipo.Geral, ct),
            IdUsuarioInclusao = _contexto.IdUsuario,
            DataInclusao = agora.Date,
            HoraInclusao = agora,
        };
        Aplicar(p, dto);
        _context.Paises.Add(p);
        await _context.SaveChangesAsync(ct);
        return Result<PaisResponseDto>.Ok(ParaDto(p));
    }

    public async Task<Result<PaisResponseDto>> AtualizarAsync(int id, SalvarPaisDto dto, CancellationToken ct = default)
    {
        var p = await _context.Paises.FirstOrDefaultAsync(x => x.IdPais == id, ct);
        if (p == null)
            return Result<PaisResponseDto>.Fail(new ValidationError("IdPais", $"País com ID {id} não encontrado."));

        var erro = Validar(dto);
        if (erro != null)
            return Result<PaisResponseDto>.Fail(erro);

        var agora = DateTime.Now;
        Aplicar(p, dto);
        p.IdUsuarioAlteracao = _contexto.IdUsuario;
        p.DataAlteracao = agora.Date;
        p.HoraAlteracao = agora;
        await _context.SaveChangesAsync(ct);
        return Result<PaisResponseDto>.Ok(ParaDto(p));
    }

    public async Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default)
    {
        var p = await _context.Paises.FirstOrDefaultAsync(x => x.IdPais == id, ct);
        if (p == null)
            return Result<bool>.Fail(new ValidationError("IdPais", $"País com ID {id} não encontrado."));

        _context.Paises.Remove(p);
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (_fk.Eh(e))
        {
            _context.ChangeTracker.Clear();
            return Result<bool>.Fail(new ValidationError("IdPais", CadastroRegras.MsgEmUso));
        }
        return Result<bool>.Ok(true);
    }

    /// <summary>Base.Validate (obrigatório e tamanho) e ValidarCodigoBacen: o primeiro erro interrompe, como no legado.</summary>
    internal static ValidationError? Validar(SalvarPaisDto dto)
    {
        var erro = CadastroRegras.Obrigatorio("Descricao", "Descrição", dto.Descricao)                    // VAL-PA-01
            ?? CadastroRegras.Tamanho("Descricao", "Descrição", dto.Descricao, 50)
            ?? CadastroRegras.Tamanho("Abreviacao", "Abreviação", dto.Abreviacao, 3);
        if (erro != null)
            return erro;

        var bacen = dto.CodigoBACEN;
        if (string.IsNullOrEmpty(bacen))
            return new ValidationError("CodigoBACEN", MsgBacenVazio);                                     // VAL-PA-02
        if (bacen.Length != 4)
            return new ValidationError("CodigoBACEN", MsgBacenTamanho);                                   // VAL-PA-03
        if (!TextoLegado.ValidarStringNumerica(bacen))
            return new ValidationError("CodigoBACEN", MsgBacenNumerico);                                  // VAL-PA-04
        return null;
    }

    private static void Aplicar(Pais p, SalvarPaisDto dto)
    {
        p.Descricao = dto.Descricao!;
        p.Abreviacao = CadastroRegras.Opcional(dto.Abreviacao);
        p.CodigoBACEN = dto.CodigoBACEN;
        p.Ativo = dto.Ativo;
    }

    private static PaisResponseDto ParaDto(Pais p) =>
        new(p.IdPais, p.Descricao, p.Abreviacao, p.CodigoBACEN, p.Ativo, p.IdUsuarioInclusao, p.DataInclusao, p.HoraInclusao,
            p.IdUsuarioAlteracao, p.DataAlteracao, p.HoraAlteracao);
}
