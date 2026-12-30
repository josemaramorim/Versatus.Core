using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.Commercial;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Pagination;
using Versatus.Framework.Sequences;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Domain.Services;

public interface ITipoBemService
{
    Task<PagedResult<TipoBemResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo, CancellationToken ct = default);
    Task<TipoBemResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default);
    Task<Result<TipoBemResponseDto>> CriarAsync(SalvarTipoBemDto dto, CancellationToken ct = default);
    Task<Result<TipoBemResponseDto>> AtualizarAsync(int id, SalvarTipoBemDto dto, CancellationToken ct = default);
    Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default);
}

// Origem: acesso.global/TipoBem.cs (FormGrade; OnBeforeExecutarPersistir = auditoria).
// Rotina 161 (cadastro em grade). Spec: docs/spec_cadastros_cliente_grade.md v1.0 — campo obrigatório, VAL-CD-01, OP-CD-01.
public class TipoBemService : ITipoBemService
{
    private const string SequencialNome = "TipoBem";

    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly IGeradorSequencial _sequencial;
    private readonly IContextoExecucao _contexto;
    private readonly IViolacaoChaveEstrangeira _fk;

    public TipoBemService(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read, IGeradorSequencial sequencial,
        IContextoExecucao contexto, IViolacaoChaveEstrangeira fk)
    {
        _context = context;
        _read = read;
        _sequencial = sequencial;
        _contexto = contexto;
        _fk = fk;
    }

    public async Task<PagedResult<TipoBemResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo,
        CancellationToken ct = default)
    {
        var query = _read.TiposBem.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(t => t.Descricao.Contains(search));
        if (ativo.HasValue)
            query = query.Where(t => t.Ativo == ativo.Value);

        // SQL Server 2008: materializa antes de paginar.
        var todos = await query.OrderBy(t => t.Descricao).ToListAsync(ct);
        if (page < 1) page = 1;
        if (limit < 1) limit = 10;
        var pagina = todos.Skip((page - 1) * limit).Take(limit).ToList();
        return new PagedResult<TipoBemResponseDto>(pagina.Select(t => ParaDto(t)).ToList(), todos.Count);
    }

    public async Task<TipoBemResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default)
    {
        var t = await _read.TiposBem.AsNoTracking().FirstOrDefaultAsync(x => x.IdTipoBem == id, ct);
        if (t == null)
            return null;
        return ParaDto(t);
    }

    public async Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default)
    {
        var query = _read.TiposBem.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(texto))
        {
            var t = texto.Trim();
            // O código exato acha também o inativo (descrição de um valor já gravado); a busca por texto, só os ativos.
            query = int.TryParse(t, out var id)
                ? query.Where(x => x.IdTipoBem == id || (x.Ativo && x.Descricao.Contains(t)))
                : query.Where(x => x.Ativo && x.Descricao.Contains(t));
        }
        else
            query = query.Where(x => x.Ativo);
        var lista = await query.OrderBy(x => x.Descricao).ToListAsync(ct);
        return lista.Select(x => new CadastroLookupDto(x.IdTipoBem.ToString(), x.Descricao)).ToList();
    }

    public async Task<Result<TipoBemResponseDto>> CriarAsync(SalvarTipoBemDto dto, CancellationToken ct = default)
    {
        var erro = await ValidarAsync(dto, ct);
        if (erro != null)
            return Result<TipoBemResponseDto>.Fail(erro);

        var agora = DateTime.Now;
        var t = new TipoBem
        {
            IdTipoBem = await _sequencial.ProximoAsync(SequencialNome, SequencialTipo.Geral, ct),
            IdUsuarioInclusao = _contexto.IdUsuario,
            DataInclusao = agora.Date,
            HoraInclusao = agora,
        };
        Aplicar(t, dto);
        _context.TiposBem.Add(t);
        await _context.SaveChangesAsync(ct);
        return Result<TipoBemResponseDto>.Ok(await DtoAsync(t, ct));
    }

    public async Task<Result<TipoBemResponseDto>> AtualizarAsync(int id, SalvarTipoBemDto dto, CancellationToken ct = default)
    {
        var t = await _context.TiposBem.FirstOrDefaultAsync(x => x.IdTipoBem == id, ct);
        if (t == null)
            return Result<TipoBemResponseDto>.Fail(new ValidationError("IdTipoBem", $"Tipo de bem com ID {id} não encontrado."));

        var erro = await ValidarAsync(dto, ct);
        if (erro != null)
            return Result<TipoBemResponseDto>.Fail(erro);

        var agora = DateTime.Now;
        Aplicar(t, dto);
        t.IdUsuarioAlteracao = _contexto.IdUsuario;
        t.DataAlteracao = agora.Date;
        t.HoraAlteracao = agora;
        await _context.SaveChangesAsync(ct);
        return Result<TipoBemResponseDto>.Ok(await DtoAsync(t, ct));
    }

    public async Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default)
    {
        var t = await _context.TiposBem.FirstOrDefaultAsync(x => x.IdTipoBem == id, ct);
        if (t == null)
            return Result<bool>.Fail(new ValidationError("IdTipoBem", $"Tipo de bem com ID {id} não encontrado."));

        _context.TiposBem.Remove(t);
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (_fk.Eh(e))
        {
            _context.ChangeTracker.Clear();
            return Result<bool>.Fail(new ValidationError("IdTipoBem", CadastroRegras.MsgEmUso));
        }
        return Result<bool>.Ok(true);
    }

    internal static ValidationError? ValidarCampos(SalvarTipoBemDto dto) =>
        CadastroRegras.Obrigatorio("Descricao", "Descrição", dto.Descricao)
        ?? CadastroRegras.Tamanho("Descricao", "Descrição", dto.Descricao, 30);                                   // VAL-CD-01

    private async Task<ValidationError?> ValidarAsync(SalvarTipoBemDto dto, CancellationToken ct)
    {
        var erro = ValidarCampos(dto);
        await Task.CompletedTask;
        return erro;
    }

    private void Aplicar(TipoBem t, SalvarTipoBemDto dto)
    {
        t.Descricao = dto.Descricao!;
        t.Ativo = dto.Ativo;
    }

    private async Task<TipoBemResponseDto> DtoAsync(TipoBem t, CancellationToken ct)
    {
        await Task.CompletedTask;
        return ParaDto(t);
    }

    private static TipoBemResponseDto ParaDto(TipoBem t) =>
        new(t.IdTipoBem, t.Descricao, t.Ativo, t.IdUsuarioInclusao, t.DataInclusao, t.HoraInclusao,
            t.IdUsuarioAlteracao, t.DataAlteracao, t.HoraAlteracao);
}
