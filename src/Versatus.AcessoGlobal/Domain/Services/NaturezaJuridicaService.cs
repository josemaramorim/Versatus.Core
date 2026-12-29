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

public interface INaturezaJuridicaService
{
    Task<PagedResult<NaturezaJuridicaResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo, CancellationToken ct = default);
    Task<NaturezaJuridicaResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default);
    Task<Result<NaturezaJuridicaResponseDto>> CriarAsync(SalvarNaturezaJuridicaDto dto, CancellationToken ct = default);
    Task<Result<NaturezaJuridicaResponseDto>> AtualizarAsync(int id, SalvarNaturezaJuridicaDto dto, CancellationToken ct = default);
    Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default);
}

// Origem: acesso.global/NaturezaJuridica.cs (snapshot: FormGrade, OnBeforeExecutarPersistir:63-79) e o banco de uma versão
// mais nova (rotina 16 FNaturezaJuridica, IDTIPOENTEGOVERNAMENTAL). Spec: docs/spec_cadastro_natureza_grau.md v1.0 —
// VAL-NJ-01..03, VAL-CD-01, OP-NJ-01/02, OP-CD-01, NJ-D1, NJ-D2.
public class NaturezaJuridicaService : INaturezaJuridicaService
{
    private const string SequencialNome = "NaturezaJuridica";
    private const int LimiteLookup = 50;

    /// <summary>GLOTIPOENUMERADO: pai do "Tipo natureza" (IndicadorNaturezaJuridica, [TipoEnumerado(920)]).</summary>
    public const int PaiTipoNatureza = 920;
    /// <summary>GLOTIPOENUMERADO: pai do "Tipo ente governamental" (só no banco).</summary>
    public const int PaiTipoEnte = 2041;
    /// <summary>"Entidade governamental" (2046): o único tipo com ente (NJ-D1).</summary>
    public const int EntidadeGovernamental = 2046;

    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly IGeradorSequencial _sequencial;
    private readonly IContextoExecucao _contexto;
    private readonly IViolacaoChaveEstrangeira _fk;

    public NaturezaJuridicaService(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read, IGeradorSequencial sequencial,
        IContextoExecucao contexto, IViolacaoChaveEstrangeira fk)
    {
        _context = context;
        _read = read;
        _sequencial = sequencial;
        _contexto = contexto;
        _fk = fk;
    }

    public async Task<PagedResult<NaturezaJuridicaResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo,
        CancellationToken ct = default)
    {
        var query = _read.NaturezasJuridicas.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(t => t.Descricao.Contains(search) || (t.Classificacao != null && t.Classificacao.Contains(search)));
        if (ativo.HasValue)
            query = query.Where(t => t.Ativo == ativo.Value);

        // SQL Server 2008: materializa antes de paginar.
        var todos = await query.OrderBy(t => t.Descricao).ToListAsync(ct);
        if (page < 1) page = 1;
        if (limit < 1) limit = 10;
        return new PagedResult<NaturezaJuridicaResponseDto>(todos.Skip((page - 1) * limit).Take(limit).Select(ParaDto).ToList(), todos.Count);
    }

    public async Task<NaturezaJuridicaResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default)
    {
        var t = await _read.NaturezasJuridicas.AsNoTracking().FirstOrDefaultAsync(x => x.IdNaturezaJuridica == id, ct);
        return t == null ? null : ParaDto(t);
    }

    /// <summary>NJ-D2: "{Classificação} - {Descrição}", com busca pela classificação ou pela descrição (como o CNAE).</summary>
    public async Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default)
    {
        var query = _read.NaturezasJuridicas.AsNoTracking().Where(t => t.Ativo);
        int? idExato = null;
        if (!string.IsNullOrWhiteSpace(texto))
        {
            var t = texto.Trim();
            // Só é id o número sem zero à esquerda.
            if (int.TryParse(t, out var id) && id.ToString() == t) idExato = id;
            query = idExato.HasValue
                ? query.Where(x => x.IdNaturezaJuridica == id || (x.Classificacao != null && x.Classificacao.Contains(t)) || x.Descricao.Contains(t))
                : query.Where(x => (x.Classificacao != null && x.Classificacao.Contains(t)) || x.Descricao.Contains(t));
        }
        // O id exato vem primeiro: é como o Lookup resolve a descrição do valor gravado (o limite não pode cortá-lo).
        var lista = (await query.ToListAsync(ct))
            .OrderBy(x => x.IdNaturezaJuridica == idExato ? 0 : 1).ThenBy(x => x.Classificacao).ThenBy(x => x.Descricao);
        return lista.Take(LimiteLookup)
            .Select(x => new CadastroLookupDto(x.IdNaturezaJuridica.ToString(), DescricaoLookup(x))).ToList();
    }

    /// <summary>NJ-D2: "{Classificação} - {Descrição}" (só a descrição quando não há classificação).</summary>
    public static string DescricaoLookup(NaturezaJuridica x) =>
        string.IsNullOrWhiteSpace(x.Classificacao) ? x.Descricao : $"{x.Classificacao} - {x.Descricao}";

    public async Task<Result<NaturezaJuridicaResponseDto>> CriarAsync(SalvarNaturezaJuridicaDto dto, CancellationToken ct = default)
    {
        var erro = await ValidarAsync(dto, ct);
        if (erro != null)
            return Result<NaturezaJuridicaResponseDto>.Fail(erro);

        var agora = DateTime.Now;
        var t = new NaturezaJuridica
        {
            IdNaturezaJuridica = await _sequencial.ProximoAsync(SequencialNome, SequencialTipo.Geral, ct),
            IdUsuarioInclusao = _contexto.IdUsuario,
            DataInclusao = agora.Date,
            HoraInclusao = agora,
        };
        Aplicar(t, dto);
        _context.NaturezasJuridicas.Add(t);
        await _context.SaveChangesAsync(ct);
        return Result<NaturezaJuridicaResponseDto>.Ok(ParaDto(t));
    }

    public async Task<Result<NaturezaJuridicaResponseDto>> AtualizarAsync(int id, SalvarNaturezaJuridicaDto dto, CancellationToken ct = default)
    {
        var t = await _context.NaturezasJuridicas.FirstOrDefaultAsync(x => x.IdNaturezaJuridica == id, ct);
        if (t == null)
            return Result<NaturezaJuridicaResponseDto>.Fail(new ValidationError("IdNaturezaJuridica", $"Natureza jurídica com ID {id} não encontrada."));

        var erro = await ValidarAsync(dto, ct);
        if (erro != null)
            return Result<NaturezaJuridicaResponseDto>.Fail(erro);

        var agora = DateTime.Now;
        Aplicar(t, dto);
        t.IdUsuarioAlteracao = _contexto.IdUsuario;
        t.DataAlteracao = agora.Date;
        t.HoraAlteracao = agora;
        await _context.SaveChangesAsync(ct);
        return Result<NaturezaJuridicaResponseDto>.Ok(ParaDto(t));
    }

    public async Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default)
    {
        var t = await _context.NaturezasJuridicas.FirstOrDefaultAsync(x => x.IdNaturezaJuridica == id, ct);
        if (t == null)
            return Result<bool>.Fail(new ValidationError("IdNaturezaJuridica", $"Natureza jurídica com ID {id} não encontrada."));

        _context.NaturezasJuridicas.Remove(t);
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (_fk.Eh(e))
        {
            _context.ChangeTracker.Clear();
            return Result<bool>.Fail(new ValidationError("IdNaturezaJuridica", CadastroRegras.MsgEmUso));
        }
        return Result<bool>.Ok(true);
    }

    private async Task<ValidationError?> ValidarAsync(SalvarNaturezaJuridicaDto dto, CancellationToken ct)
    {
        var erro = CadastroRegras.Obrigatorio("Descricao", "Descrição", dto.Descricao)                    // VAL-NJ-01
            ?? CadastroRegras.Tamanho("Descricao", "Descrição", dto.Descricao, 100)                        // VAL-CD-01
            ?? CadastroRegras.Tamanho("Classificacao", "Classificação", dto.Classificacao, 5);
        if (erro != null)
            return erro;
        // VAL-NJ-02 (Regra 19): só um código filho de 920 no GLOTIPOENUMERADO.
        if (dto.TipoNaturezaJuridica is not { } tipo || !await EhFilhoAsync(tipo, PaiTipoNatureza, ct))
            return new ValidationError("TipoNaturezaJuridica", CadastroRegras.MsgObrigatorio("Tipo natureza"));
        // VAL-NJ-03 (NJ-D1): o tipo 2046 exige um ente filho de 2041; os outros gravam o ente vazio (Aplicar).
        if (tipo == EntidadeGovernamental
            && (dto.IdTipoEnteGovernamental is not { } ente || !await EhFilhoAsync(ente, PaiTipoEnte, ct)))
            return new ValidationError("IdTipoEnteGovernamental", CadastroRegras.MsgObrigatorio("Tipo ente governamental"));
        return null;
    }

    private Task<bool> EhFilhoAsync(int codigo, int pai, CancellationToken ct) =>
        _read.TiposEnumerados.AsNoTracking().AnyAsync(e => e.IdTipoEnumerado == codigo && e.IdTipoEnumeradoPai == pai, ct);

    private static void Aplicar(NaturezaJuridica t, SalvarNaturezaJuridicaDto dto)
    {
        t.Descricao = dto.Descricao!;
        t.Classificacao = string.IsNullOrWhiteSpace(dto.Classificacao) ? null : dto.Classificacao;
        t.Ativo = dto.Ativo;
        t.TipoNaturezaJuridica = dto.TipoNaturezaJuridica!.Value;
        t.IdTipoEnteGovernamental = t.TipoNaturezaJuridica == EntidadeGovernamental ? dto.IdTipoEnteGovernamental : null; // NJ-D1
    }

    private static NaturezaJuridicaResponseDto ParaDto(NaturezaJuridica t) =>
        new(t.IdNaturezaJuridica, t.Descricao, t.Classificacao, t.Ativo, t.TipoNaturezaJuridica, t.IdTipoEnteGovernamental,
            t.IdUsuarioInclusao, t.DataInclusao, t.HoraInclusao, t.IdUsuarioAlteracao, t.DataAlteracao, t.HoraAlteracao);
}
