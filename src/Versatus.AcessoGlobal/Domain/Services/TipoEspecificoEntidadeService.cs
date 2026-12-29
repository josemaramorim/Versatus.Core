using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Location;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Pagination;
using Versatus.Framework.Sequences;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Domain.Services;

public interface ITipoEspecificoEntidadeService
{
    Task<PagedResult<TipoEspecificoEntidadeResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo, CancellationToken ct = default);
    Task<TipoEspecificoEntidadeResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, int? fisicaJuridica, CancellationToken ct = default);
    Task<Result<TipoEspecificoEntidadeResponseDto>> CriarAsync(SalvarTipoEspecificoEntidadeDto dto, CancellationToken ct = default);
    Task<Result<TipoEspecificoEntidadeResponseDto>> AtualizarAsync(int id, SalvarTipoEspecificoEntidadeDto dto, CancellationToken ct = default);
    Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default);
}

// Origem: acesso.global/TipoEspecificoEntidade.cs (OnBeforeExecutarPersistir:66-82, setter FisicaJuridica:253-265) e
// FTipoEspecificoEntidade.cs (rotina 417). Spec: docs/spec_cadastro_tipo_especifico.md v1.0 — VAL-TE-01/02, VAL-CD-01,
// OP-TE-01..03, OP-CD-01, TE-D2..D4.
public class TipoEspecificoEntidadeService : ITipoEspecificoEntidadeService
{
    private const string SequencialNome = "TipoEspecificoEntidade";
    private const int LimiteLookup = 50;

    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly IGeradorSequencial _sequencial;
    private readonly IContextoExecucao _contexto;
    private readonly IViolacaoChaveEstrangeira _fk;

    public TipoEspecificoEntidadeService(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read, IGeradorSequencial sequencial,
        IContextoExecucao contexto, IViolacaoChaveEstrangeira fk)
    {
        _context = context;
        _read = read;
        _sequencial = sequencial;
        _contexto = contexto;
        _fk = fk;
    }

    public async Task<PagedResult<TipoEspecificoEntidadeResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo,
        CancellationToken ct = default)
    {
        var query = _read.TiposEspecificoEntidade.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(t => t.Descricao.Contains(search));
        if (ativo.HasValue)
            query = query.Where(t => t.Ativo == ativo.Value);

        // SQL Server 2008: materializa antes de paginar.
        var todos = await query.OrderBy(t => t.Descricao).ToListAsync(ct);
        if (page < 1) page = 1;
        if (limit < 1) limit = 10;
        return new PagedResult<TipoEspecificoEntidadeResponseDto>(todos.Skip((page - 1) * limit).Take(limit).Select(ParaDto).ToList(), todos.Count);
    }

    public async Task<TipoEspecificoEntidadeResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default)
    {
        var t = await _read.TiposEspecificoEntidade.AsNoTracking().FirstOrDefaultAsync(x => x.IdTipoEspecificoEntidade == id, ct);
        return t == null ? null : ParaDto(t);
    }

    /// <summary>
    /// TE-D4: mostra a Descrição. TE-D3: <paramref name="fisicaJuridica"/> é o filtro da busca da Entidade
    /// (FEntidade.lookupEditTipoEspecificoEntidade_GetExtraFilter), usado no RV-39.
    /// </summary>
    public async Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, int? fisicaJuridica, CancellationToken ct = default)
    {
        var query = _read.TiposEspecificoEntidade.AsNoTracking().Where(t => t.Ativo);
        if (fisicaJuridica.HasValue)
        {
            var tipo = (EntidadeTipoPessoa)fisicaJuridica.Value;
            query = query.Where(t => t.FisicaJuridica == tipo);
        }
        int? idExato = null;
        if (!string.IsNullOrWhiteSpace(texto))
        {
            var t = texto.Trim();
            if (int.TryParse(t, out var id)) idExato = id;
            query = idExato.HasValue
                ? query.Where(x => x.IdTipoEspecificoEntidade == id || x.Descricao.Contains(t))
                : query.Where(x => x.Descricao.Contains(t));
        }
        // O id exato vem primeiro: é como o Lookup resolve a descrição do valor gravado (o limite não pode cortá-lo).
        var lista = (await query.ToListAsync(ct))
            .OrderBy(x => x.IdTipoEspecificoEntidade == idExato ? 0 : 1).ThenBy(x => x.Descricao);
        return lista.Take(LimiteLookup)
            .Select(x => new CadastroLookupDto(x.IdTipoEspecificoEntidade.ToString(), x.Descricao)).ToList();
    }

    public async Task<Result<TipoEspecificoEntidadeResponseDto>> CriarAsync(SalvarTipoEspecificoEntidadeDto dto, CancellationToken ct = default)
    {
        var erro = Validar(dto);
        if (erro != null)
            return Result<TipoEspecificoEntidadeResponseDto>.Fail(erro);

        var agora = DateTime.Now;
        var t = new TipoEspecificoEntidade
        {
            IdTipoEspecificoEntidade = await _sequencial.ProximoAsync(SequencialNome, SequencialTipo.Geral, ct),
            IdUsuarioInclusao = _contexto.IdUsuario,
            DataInclusao = agora.Date,
            HoraInclusao = agora,
        };
        Aplicar(t, dto);
        _context.TiposEspecificoEntidade.Add(t);
        await _context.SaveChangesAsync(ct);
        return Result<TipoEspecificoEntidadeResponseDto>.Ok(ParaDto(t));
    }

    public async Task<Result<TipoEspecificoEntidadeResponseDto>> AtualizarAsync(int id, SalvarTipoEspecificoEntidadeDto dto,
        CancellationToken ct = default)
    {
        var t = await _context.TiposEspecificoEntidade.FirstOrDefaultAsync(x => x.IdTipoEspecificoEntidade == id, ct);
        if (t == null)
            return Result<TipoEspecificoEntidadeResponseDto>.Fail(
                new ValidationError("IdTipoEspecificoEntidade", $"Tipo específico de entidade com ID {id} não encontrado."));

        var erro = Validar(dto);
        if (erro != null)
            return Result<TipoEspecificoEntidadeResponseDto>.Fail(erro);

        var agora = DateTime.Now;
        Aplicar(t, dto);
        t.IdUsuarioAlteracao = _contexto.IdUsuario;
        t.DataAlteracao = agora.Date;
        t.HoraAlteracao = agora;
        await _context.SaveChangesAsync(ct);
        return Result<TipoEspecificoEntidadeResponseDto>.Ok(ParaDto(t));
    }

    public async Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default)
    {
        var t = await _context.TiposEspecificoEntidade.FirstOrDefaultAsync(x => x.IdTipoEspecificoEntidade == id, ct);
        if (t == null)
            return Result<bool>.Fail(
                new ValidationError("IdTipoEspecificoEntidade", $"Tipo específico de entidade com ID {id} não encontrado."));

        _context.TiposEspecificoEntidade.Remove(t);
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (_fk.Eh(e))
        {
            _context.ChangeTracker.Clear();
            return Result<bool>.Fail(new ValidationError("IdTipoEspecificoEntidade", CadastroRegras.MsgEmUso));
        }
        return Result<bool>.Ok(true);
    }

    internal static ValidationError? Validar(SalvarTipoEspecificoEntidadeDto dto) =>
        CadastroRegras.Obrigatorio("Descricao", "Descrição", dto.Descricao)                               // VAL-TE-01
        ?? CadastroRegras.Tamanho("Descricao", "Descrição", dto.Descricao, 100)                           // VAL-CD-01
        ?? (dto.FisicaJuridica is (int)EntidadeTipoPessoa.Fisica or (int)EntidadeTipoPessoa.Juridica       // VAL-TE-02 (TE-D2)
            ? null
            : new ValidationError("FisicaJuridica", CadastroRegras.MsgObrigatorio("Disponível pessoa")));

    private static void Aplicar(TipoEspecificoEntidade t, SalvarTipoEspecificoEntidadeDto dto)
    {
        t.Descricao = dto.Descricao!;
        t.Ativo = dto.Ativo;
        t.FisicaJuridica = (EntidadeTipoPessoa)dto.FisicaJuridica!.Value;
        // Setter do legado (OP-TE-03): Jurídica desmarca o "Sugerir física do tipo jurídica".
        t.AutoMarcarEntidadeFisicaJuridica = t.FisicaJuridica != EntidadeTipoPessoa.Juridica && dto.AutoMarcarEntidadeFisicaJuridica;
    }

    private static TipoEspecificoEntidadeResponseDto ParaDto(TipoEspecificoEntidade t) =>
        new(t.IdTipoEspecificoEntidade, t.Descricao, t.Ativo, (int)t.FisicaJuridica, t.AutoMarcarEntidadeFisicaJuridica,
            t.IdUsuarioInclusao, t.DataInclusao, t.HoraInclusao, t.IdUsuarioAlteracao, t.DataAlteracao, t.HoraAlteracao);
}
