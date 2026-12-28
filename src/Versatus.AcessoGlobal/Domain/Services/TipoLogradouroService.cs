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

public interface ITipoLogradouroService
{
    Task<PagedResult<TipoLogradouroResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo, CancellationToken ct = default);
    Task<TipoLogradouroResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default);
    Task<Result<TipoLogradouroResponseDto>> CriarAsync(SalvarTipoLogradouroDto dto, CancellationToken ct = default);
    Task<Result<TipoLogradouroResponseDto>> AtualizarAsync(int id, SalvarTipoLogradouroDto dto, CancellationToken ct = default);
    Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default);
}

// Origem: acesso.global/TipoLogradouro.cs (OnBeforeExecutarPersistir:61-77; a classe não tem outra regra).
// Rotina 19 (cadastro dinâmico). Spec: docs/spec_cadastro_dinamico.md v1.0 — VAL-TL-01, VAL-CD-01, OP-CD-01.
public class TipoLogradouroService : ITipoLogradouroService
{
    private const string SequencialNome = "TipoLogradouro";

    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly IGeradorSequencial _sequencial;
    private readonly IContextoExecucao _contexto;
    private readonly IViolacaoChaveEstrangeira _fk;

    public TipoLogradouroService(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read, IGeradorSequencial sequencial,
        IContextoExecucao contexto, IViolacaoChaveEstrangeira fk)
    {
        _context = context;
        _read = read;
        _sequencial = sequencial;
        _contexto = contexto;
        _fk = fk;
    }

    public async Task<PagedResult<TipoLogradouroResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo,
        CancellationToken ct = default)
    {
        var query = _read.TiposLogradouro.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(t => t.Descricao.Contains(search));
        if (ativo.HasValue)
            query = query.Where(t => t.Ativo == ativo.Value);

        // SQL Server 2008: materializa antes de paginar.
        var todos = await query.OrderBy(t => t.Descricao).ToListAsync(ct);
        if (page < 1) page = 1;
        if (limit < 1) limit = 10;
        return new PagedResult<TipoLogradouroResponseDto>(todos.Skip((page - 1) * limit).Take(limit).Select(ParaDto).ToList(), todos.Count);
    }

    public async Task<TipoLogradouroResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default)
    {
        var t = await _read.TiposLogradouro.AsNoTracking().FirstOrDefaultAsync(x => x.IdTipoLogradouro == id, ct);
        return t == null ? null : ParaDto(t);
    }

    public async Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default)
    {
        var query = _read.TiposLogradouro.AsNoTracking().Where(t => t.Ativo);
        if (!string.IsNullOrWhiteSpace(texto))
        {
            var t = texto.Trim();
            query = int.TryParse(t, out var id)
                ? query.Where(x => x.IdTipoLogradouro == id || x.Descricao.Contains(t))
                : query.Where(x => x.Descricao.Contains(t) || (x.Abreviacao != null && x.Abreviacao.Contains(t)));
        }
        var lista = await query.OrderBy(x => x.Descricao).ToListAsync(ct);
        return lista.Select(x => new CadastroLookupDto(x.IdTipoLogradouro.ToString(), x.Descricao)).ToList();
    }

    public async Task<Result<TipoLogradouroResponseDto>> CriarAsync(SalvarTipoLogradouroDto dto, CancellationToken ct = default)
    {
        var erro = Validar(dto);
        if (erro != null)
            return Result<TipoLogradouroResponseDto>.Fail(erro);

        var agora = DateTime.Now;
        var t = new TipoLogradouro
        {
            IdTipoLogradouro = await _sequencial.ProximoAsync(SequencialNome, SequencialTipo.Geral, ct),
            IdUsuarioInclusao = _contexto.IdUsuario,
            DataInclusao = agora.Date,
            HoraInclusao = agora,
        };
        Aplicar(t, dto);
        _context.TiposLogradouro.Add(t);
        await _context.SaveChangesAsync(ct);
        return Result<TipoLogradouroResponseDto>.Ok(ParaDto(t));
    }

    public async Task<Result<TipoLogradouroResponseDto>> AtualizarAsync(int id, SalvarTipoLogradouroDto dto, CancellationToken ct = default)
    {
        var t = await _context.TiposLogradouro.FirstOrDefaultAsync(x => x.IdTipoLogradouro == id, ct);
        if (t == null)
            return Result<TipoLogradouroResponseDto>.Fail(new ValidationError("IdTipoLogradouro", $"Tipo de logradouro com ID {id} não encontrado."));

        var erro = Validar(dto);
        if (erro != null)
            return Result<TipoLogradouroResponseDto>.Fail(erro);

        var agora = DateTime.Now;
        Aplicar(t, dto);
        t.IdUsuarioAlteracao = _contexto.IdUsuario;
        t.DataAlteracao = agora.Date;
        t.HoraAlteracao = agora;
        await _context.SaveChangesAsync(ct);
        return Result<TipoLogradouroResponseDto>.Ok(ParaDto(t));
    }

    public async Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default)
    {
        var t = await _context.TiposLogradouro.FirstOrDefaultAsync(x => x.IdTipoLogradouro == id, ct);
        if (t == null)
            return Result<bool>.Fail(new ValidationError("IdTipoLogradouro", $"Tipo de logradouro com ID {id} não encontrado."));

        _context.TiposLogradouro.Remove(t);
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (_fk.Eh(e))
        {
            _context.ChangeTracker.Clear();
            return Result<bool>.Fail(new ValidationError("IdTipoLogradouro", CadastroRegras.MsgEmUso));
        }
        return Result<bool>.Ok(true);
    }

    internal static ValidationError? Validar(SalvarTipoLogradouroDto dto) =>
        CadastroRegras.Obrigatorio("Descricao", "Descrição", dto.Descricao)                               // VAL-TL-01
        ?? CadastroRegras.Tamanho("Descricao", "Descrição", dto.Descricao, 30)                            // VAL-CD-01
        ?? CadastroRegras.Tamanho("Abreviacao", "Abreviação", dto.Abreviacao, 5);

    private static void Aplicar(TipoLogradouro t, SalvarTipoLogradouroDto dto)
    {
        t.Descricao = dto.Descricao!;
        t.Abreviacao = CadastroRegras.Opcional(dto.Abreviacao);
        t.Ativo = dto.Ativo;
    }

    private static TipoLogradouroResponseDto ParaDto(TipoLogradouro t) =>
        new(t.IdTipoLogradouro, t.Descricao, t.Abreviacao, t.Ativo, t.IdUsuarioInclusao, t.DataInclusao, t.HoraInclusao,
            t.IdUsuarioAlteracao, t.DataAlteracao, t.HoraAlteracao);
}
