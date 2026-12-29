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

public interface IEstadoService
{
    Task<PagedResult<EstadoResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo, CancellationToken ct = default);
    Task<EstadoResponseDto?> ObterPorUfAsync(string uf, CancellationToken ct = default);
    Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default);
    Task<Result<EstadoResponseDto>> CriarAsync(SalvarEstadoDto dto, CancellationToken ct = default);
    Task<Result<EstadoResponseDto>> AtualizarAsync(string uf, SalvarEstadoDto dto, CancellationToken ct = default);
    Task<Result<bool>> ExcluirAsync(string uf, CancellationToken ct = default);
}

// Origem: acesso.global/Estado.cs (Validate:63-75, ValidarUf:101-141, ValidarCodigoIBGE:146-163, SetInfoEstado:168-184,
// setters Uf:192-208, Descricao:262-273, ExigeIdentificacaoTecnico:311-325). Rotina 15 (FEstado, tela fora do snapshot —
// CD-D1). Spec: docs/spec_cadastro_dinamico.md v1.0 — VAL-ES-01..09, OP-ES-01..03.
public class EstadoService : IEstadoService
{
    public const string MsgRegistroSemTecnico =
        "Para marcar 'Exige registro sistema', deve ser marcado a opção 'Exige identificação responsável técnico'.";
    public const string MsgDescricaoMinimo = "Deve ser informado no mínimo 2 caracteres para descrição do estado.";
    public const string MsgUfLetras = "A UF deve conter somente letras.";
    public const string MsgUfTamanho = "A UF ({0}) deve conter 2 caracteres.";
    public const string MsgUfCadastrada = "A UF ({0}) informada já está cadastrada. Verifique.";
    public const string MsgUfAlterada = "NÃO é permitido alterar a UF.";
    public const string MsgIbgeTamanho = "O código do IBGE deve conter 2 caracteres numéricos.";
    public const string MsgIbgeNumerico = "O código do IBGE deve conter somente caracteres numéricos.";
    private const string SequencialNome = "SequencialEstado"; // AutoSequencial("IdSequencialEstado")

    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly IGeradorSequencial _sequencial;
    private readonly IContextoExecucao _contexto;
    private readonly IViolacaoChaveEstrangeira _fk;

    public EstadoService(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read, IGeradorSequencial sequencial,
        IContextoExecucao contexto, IViolacaoChaveEstrangeira fk)
    {
        _context = context;
        _read = read;
        _sequencial = sequencial;
        _contexto = contexto;
        _fk = fk;
    }

    public async Task<PagedResult<EstadoResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo,
        CancellationToken ct = default)
    {
        var query = _read.Estados.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(e => e.Descricao.Contains(search) || e.Uf == search);
        if (ativo.HasValue)
            query = query.Where(e => e.Ativo == ativo.Value);

        // SQL Server 2008: materializa antes de paginar.
        var todos = await query.OrderBy(e => e.Descricao).ToListAsync(ct);
        if (page < 1) page = 1;
        if (limit < 1) limit = 10;
        return new PagedResult<EstadoResponseDto>(todos.Skip((page - 1) * limit).Take(limit).Select(ParaDto).ToList(), todos.Count);
    }

    public async Task<EstadoResponseDto?> ObterPorUfAsync(string uf, CancellationToken ct = default)
    {
        var e = await _read.Estados.AsNoTracking().FirstOrDefaultAsync(x => x.Uf == uf, ct);
        return e == null ? null : ParaDto(e);
    }

    public async Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default)
    {
        var query = _read.Estados.AsNoTracking().Where(e => e.Ativo);
        if (!string.IsNullOrWhiteSpace(texto))
        {
            var t = texto.Trim();
            query = query.Where(e => e.Uf == t || e.Descricao.Contains(t));
        }
        var lista = await query.OrderBy(e => e.Descricao).ToListAsync(ct);
        return lista.Select(e => new CadastroLookupDto(e.Uf, e.Descricao)).ToList();
    }

    public async Task<Result<EstadoResponseDto>> CriarAsync(SalvarEstadoDto dto, CancellationToken ct = default)
    {
        var e = new Estado();
        Aplicar(e, dto, inclusao: true);

        var erro = await ValidarAsync(e, inclusao: true, ct);
        if (erro != null)
            return Result<EstadoResponseDto>.Fail(erro);

        var agora = DateTime.Now;
        e.IdSequencialEstado = await _sequencial.ProximoAsync(SequencialNome, SequencialTipo.Geral, ct);
        e.IdUsuarioInclusao = _contexto.IdUsuario;
        e.DataInclusao = agora.Date;
        e.HoraInclusao = agora;
        _context.Estados.Add(e);
        await _context.SaveChangesAsync(ct);
        return Result<EstadoResponseDto>.Ok(ParaDto(e));
    }

    public async Task<Result<EstadoResponseDto>> AtualizarAsync(string uf, SalvarEstadoDto dto, CancellationToken ct = default)
    {
        var e = await _context.Estados.FirstOrDefaultAsync(x => x.Uf == uf, ct);
        if (e == null)
            return Result<EstadoResponseDto>.Fail(new ValidationError("Uf", $"Estado com UF {uf} não encontrado."));

        // VAL-ES-06: setter Uf com IsPersisted
        if (dto.Uf != null && !string.Equals(dto.Uf.ToUpper(), e.Uf, StringComparison.Ordinal))
            return Result<EstadoResponseDto>.Fail(new ValidationError("Uf", MsgUfAlterada));

        Aplicar(e, dto, inclusao: false);
        var erro = await ValidarAsync(e, inclusao: false, ct);
        if (erro != null)
        {
            _context.ChangeTracker.Clear();
            return Result<EstadoResponseDto>.Fail(erro);
        }

        var agora = DateTime.Now;
        e.IdUsuarioAlteracao = _contexto.IdUsuario;
        e.DataAlteracao = agora.Date;
        e.HoraAlteracao = agora;
        await _context.SaveChangesAsync(ct);
        return Result<EstadoResponseDto>.Ok(ParaDto(e));
    }

    public async Task<Result<bool>> ExcluirAsync(string uf, CancellationToken ct = default)
    {
        var e = await _context.Estados.FirstOrDefaultAsync(x => x.Uf == uf, ct);
        if (e == null)
            return Result<bool>.Fail(new ValidationError("Uf", $"Estado com UF {uf} não encontrado."));

        _context.Estados.Remove(e);
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException x) when (_fk.Eh(x))
        {
            _context.ChangeTracker.Clear();
            return Result<bool>.Fail(new ValidationError("Uf", CadastroRegras.MsgEmUso));
        }
        return Result<bool>.Ok(true);
    }

    /// <summary>
    /// Aplica o DTO pelos setters do legado. Ordem: UF (maiúsculas, OP-ES-01) e IBGE, depois a descrição, porque o setter
    /// dela (SetInfoEstado, OP-ES-03) troca UF e IBGE na inclusão de "EXTERIOR"; e "Exige identificação" antes de "Exige
    /// registro", porque desmarcar o primeiro desmarca o segundo (OP-ES-02).
    /// </summary>
    internal static void Aplicar(Estado e, SalvarEstadoDto dto, bool inclusao)
    {
        if (inclusao)
            e.Uf = (dto.Uf ?? "").ToUpper();
        e.CodigoIBGE = dto.CodigoIBGE ?? "";

        e.Descricao = dto.Descricao ?? "";
        if (inclusao && string.Equals(e.Descricao.ToUpper(), "EXTERIOR", StringComparison.Ordinal))
        {
            e.Descricao = "EXTERIOR";
            e.Uf = "EX";
            e.CodigoIBGE = "99";
        }

        e.ExigeIdentificacaoTecnico = dto.ExigeIdentificacaoTecnico;
        if (!dto.ExigeIdentificacaoTecnico)
            e.ExigeRegistroSistema = false;
        e.ExigeRegistroSistema = dto.ExigeRegistroSistema;
        e.Ativo = dto.Ativo;
    }

    /// <summary>Base.Validate (obrigatório e tamanho) e Validate do legado, na ordem; o primeiro erro interrompe.</summary>
    internal async Task<ValidationError?> ValidarAsync(Estado e, bool inclusao, CancellationToken ct)
    {
        var erro = CadastroRegras.Obrigatorio("Descricao", "Descrição", e.Descricao)
            ?? CadastroRegras.Tamanho("Descricao", "Descrição", e.Descricao, 30)
            ?? CadastroRegras.Obrigatorio("CodigoIBGE", "Cód. IBGE", e.CodigoIBGE)                      // VAL-ES-09
            ?? (inclusao ? CadastroRegras.Obrigatorio("Uf", "UF", e.Uf) : null);
        if (erro != null)
            return erro;

        if (e.ExigeRegistroSistema && !e.ExigeIdentificacaoTecnico)
            return new ValidationError("ExigeRegistroSistema", MsgRegistroSemTecnico);                    // VAL-ES-01

        if (TextoLegado.ReplaceClearString(e.Descricao, true, true, true).Length < 2)
            return new ValidationError("Descricao", MsgDescricaoMinimo);                                  // VAL-ES-02

        if (inclusao)
        {
            var s = e.Uf.Trim();
            if (!TextoLegado.ValidarStringLetra(s))
                return new ValidationError("Uf", MsgUfLetras);                                            // VAL-ES-03
            if (s.Length != 2)
                return new ValidationError("Uf", string.Format(MsgUfTamanho, e.Uf));                      // VAL-ES-04
            if (await _read.Estados.AsNoTracking().AnyAsync(x => x.Uf == e.Uf, ct))
                return new ValidationError("Uf", string.Format(MsgUfCadastrada, e.Uf));                   // VAL-ES-05
        }

        if (!string.IsNullOrEmpty(e.CodigoIBGE))
        {
            if (e.CodigoIBGE.Length != 2)
                return new ValidationError("CodigoIBGE", MsgIbgeTamanho);                                 // VAL-ES-07
            if (!TextoLegado.ValidarStringNumerica(e.CodigoIBGE))
                return new ValidationError("CodigoIBGE", MsgIbgeNumerico);                                // VAL-ES-08
        }
        return null;
    }

    private static EstadoResponseDto ParaDto(Estado e) =>
        new(e.Uf, e.IdSequencialEstado, e.Descricao, e.CodigoIBGE, e.ExigeIdentificacaoTecnico, e.ExigeRegistroSistema, e.Ativo,
            e.IdUsuarioInclusao, e.DataInclusao, e.HoraInclusao, e.IdUsuarioAlteracao, e.DataAlteracao, e.HoraAlteracao);
}
