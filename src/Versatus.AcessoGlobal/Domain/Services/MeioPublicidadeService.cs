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

public interface IMeioPublicidadeService
{
    Task<PagedResult<MeioPublicidadeResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo, CancellationToken ct = default);
    Task<MeioPublicidadeResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default);
    Task<Result<MeioPublicidadeResponseDto>> CriarAsync(SalvarMeioPublicidadeDto dto, CancellationToken ct = default);
    Task<Result<MeioPublicidadeResponseDto>> AtualizarAsync(int id, SalvarMeioPublicidadeDto dto, CancellationToken ct = default);
    Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default);
}

// Origem: acesso.global/MeioPublicidade.cs (FormGrade; OnBeforeExecutarPersistir = auditoria).
// Rotina 41 (cadastro em grade). Spec: docs/spec_cadastros_cliente_grade.md v1.0 — campo obrigatório, VAL-CD-01, OP-CD-01.
public class MeioPublicidadeService : IMeioPublicidadeService
{
    private const string SequencialNome = "MeioPublicidade";

    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly IGeradorSequencial _sequencial;
    private readonly IContextoExecucao _contexto;
    private readonly IViolacaoChaveEstrangeira _fk;

    public MeioPublicidadeService(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read, IGeradorSequencial sequencial,
        IContextoExecucao contexto, IViolacaoChaveEstrangeira fk)
    {
        _context = context;
        _read = read;
        _sequencial = sequencial;
        _contexto = contexto;
        _fk = fk;
    }

    public async Task<PagedResult<MeioPublicidadeResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo,
        CancellationToken ct = default)
    {
        var query = _read.MeiosPublicidade.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(t => t.Descricao.Contains(search));
        if (ativo.HasValue)
            query = query.Where(t => t.Ativo == ativo.Value);

        // SQL Server 2008: materializa antes de paginar.
        var todos = await query.OrderBy(t => t.Descricao).ToListAsync(ct);
        if (page < 1) page = 1;
        if (limit < 1) limit = 10;
        var pagina = todos.Skip((page - 1) * limit).Take(limit).ToList();
        return new PagedResult<MeioPublicidadeResponseDto>(pagina.Select(t => ParaDto(t)).ToList(), todos.Count);
    }

    public async Task<MeioPublicidadeResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default)
    {
        var t = await _read.MeiosPublicidade.AsNoTracking().FirstOrDefaultAsync(x => x.IdMeioPublicidade == id, ct);
        if (t == null)
            return null;
        return ParaDto(t);
    }

    public async Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default)
    {
        var query = _read.MeiosPublicidade.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(texto))
        {
            var t = texto.Trim();
            // O código exato acha também o inativo (descrição de um valor já gravado); a busca por texto, só os ativos.
            query = int.TryParse(t, out var id)
                ? query.Where(x => x.IdMeioPublicidade == id || (x.Ativo && x.Descricao.Contains(t)))
                : query.Where(x => x.Ativo && x.Descricao.Contains(t));
        }
        else
            query = query.Where(x => x.Ativo);
        var lista = await query.OrderBy(x => x.Descricao).ToListAsync(ct);
        return lista.Select(x => new CadastroLookupDto(x.IdMeioPublicidade.ToString(), x.Descricao)).ToList();
    }

    public async Task<Result<MeioPublicidadeResponseDto>> CriarAsync(SalvarMeioPublicidadeDto dto, CancellationToken ct = default)
    {
        var erro = await ValidarAsync(dto, ct);
        if (erro != null)
            return Result<MeioPublicidadeResponseDto>.Fail(erro);

        var agora = DateTime.Now;
        var t = new MeioPublicidade
        {
            IdMeioPublicidade = await _sequencial.ProximoAsync(SequencialNome, SequencialTipo.Geral, ct),
            IdUsuarioInclusao = _contexto.IdUsuario,
            DataInclusao = agora.Date,
            HoraInclusao = agora,
        };
        Aplicar(t, dto);
        _context.MeiosPublicidade.Add(t);
        await _context.SaveChangesAsync(ct);
        return Result<MeioPublicidadeResponseDto>.Ok(await DtoAsync(t, ct));
    }

    public async Task<Result<MeioPublicidadeResponseDto>> AtualizarAsync(int id, SalvarMeioPublicidadeDto dto, CancellationToken ct = default)
    {
        var t = await _context.MeiosPublicidade.FirstOrDefaultAsync(x => x.IdMeioPublicidade == id, ct);
        if (t == null)
            return Result<MeioPublicidadeResponseDto>.Fail(new ValidationError("IdMeioPublicidade", $"Meio de publicidade com ID {id} não encontrado."));

        var erro = await ValidarAsync(dto, ct);
        if (erro != null)
            return Result<MeioPublicidadeResponseDto>.Fail(erro);

        var agora = DateTime.Now;
        Aplicar(t, dto);
        t.IdUsuarioAlteracao = _contexto.IdUsuario;
        t.DataAlteracao = agora.Date;
        t.HoraAlteracao = agora;
        await _context.SaveChangesAsync(ct);
        return Result<MeioPublicidadeResponseDto>.Ok(await DtoAsync(t, ct));
    }

    public async Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default)
    {
        var t = await _context.MeiosPublicidade.FirstOrDefaultAsync(x => x.IdMeioPublicidade == id, ct);
        if (t == null)
            return Result<bool>.Fail(new ValidationError("IdMeioPublicidade", $"Meio de publicidade com ID {id} não encontrado."));

        _context.MeiosPublicidade.Remove(t);
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (_fk.Eh(e))
        {
            _context.ChangeTracker.Clear();
            return Result<bool>.Fail(new ValidationError("IdMeioPublicidade", CadastroRegras.MsgEmUso));
        }
        return Result<bool>.Ok(true);
    }

    internal static ValidationError? ValidarCampos(SalvarMeioPublicidadeDto dto) =>
        CadastroRegras.Obrigatorio("Descricao", "Descrição", dto.Descricao)
        ?? CadastroRegras.Tamanho("Descricao", "Descrição", dto.Descricao, 50);                                   // VAL-CD-01

    private async Task<ValidationError?> ValidarAsync(SalvarMeioPublicidadeDto dto, CancellationToken ct)
    {
        var erro = ValidarCampos(dto);
        await Task.CompletedTask;
        return erro;
    }

    private void Aplicar(MeioPublicidade t, SalvarMeioPublicidadeDto dto)
    {
        t.Descricao = dto.Descricao!;
        t.Ativo = dto.Ativo;
    }

    private async Task<MeioPublicidadeResponseDto> DtoAsync(MeioPublicidade t, CancellationToken ct)
    {
        await Task.CompletedTask;
        return ParaDto(t);
    }

    private static MeioPublicidadeResponseDto ParaDto(MeioPublicidade t) =>
        new(t.IdMeioPublicidade, t.Descricao, t.Ativo, t.IdUsuarioInclusao, t.DataInclusao, t.HoraInclusao,
            t.IdUsuarioAlteracao, t.DataAlteracao, t.HoraAlteracao);
}
