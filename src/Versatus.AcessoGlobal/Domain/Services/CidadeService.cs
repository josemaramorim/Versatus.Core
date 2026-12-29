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

public interface ICidadeService
{
    Task<PagedResult<CidadeResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo, string? uf,
        CancellationToken ct = default);
    Task<CidadeResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default);
    Task<InfoPaisCidadeDto> InfoPaisAsync(int? idPais, CancellationToken ct = default);
    Task<Result<CidadeResponseDto>> CriarAsync(SalvarCidadeDto dto, CancellationToken ct = default);
    Task<Result<CidadeResponseDto>> AtualizarAsync(int id, SalvarCidadeDto dto, CancellationToken ct = default);
    Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default);
}

// Origem: acesso.global/Cidade.cs (Validate:86-91, OnBeforeExecutarPersistir:96-112, ValidarCidade:128-171,
// ValidarCodigoIBGE:176-205, SetInfoPais:210-250, Descricao:376-390, PermiteAlterarCidade:683-695) e FCidade.cs.
// Rotina 12. Spec: docs/spec_cadastro_cidade_bairro.md v1.0 — VAL-CI-01..09, OP-CI-01..05, OP-CD-01.
public class CidadeService : ICidadeService
{
    public const string MsgDescricaoMinimo = "Deve ser informado no mínimo 2 caracteres para descrição da cidade.";
    public const string MsgCepNumerico = "Para o CEP deve ser informado somente caracteres numéricos.";
    public const string MsgCepTamanho = "Para o CEP deve ser informado 8 caracteres.";
    public const string MsgCidadeCadastrada = "Para a cidade '{0}' informada já EXISTE um cadastro com ID: {1}.";
    public const string MsgIbgeNumerico = "O código do IBGE deve conter somente caracteres numéricos.";
    public const string MsgIbgeTamanho = "O código do IBGE deve conter 7 caracteres numéricos.";
    public const string MsgIbgeEstado =
        "O código do IBGE informado na cidade é inválido em relação ao do estado.\r\nNo campo IBGE está '{0}' e no cadastro do Estado '{1}'.";

    /// <summary>SetInfoPais (Cidade.cs:229-230): país estrangeiro.</summary>
    public const string CepExterior = "00000000";
    public const string IbgeExterior = "9999999";
    private const string SequencialNome = "Cidade";
    private const int LimiteLookup = 50;

    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly IGeradorSequencial _sequencial;
    private readonly IContextoExecucao _contexto;
    private readonly IViolacaoChaveEstrangeira _fk;

    public CidadeService(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read, IGeradorSequencial sequencial,
        IContextoExecucao contexto, IViolacaoChaveEstrangeira fk)
    {
        _context = context;
        _read = read;
        _sequencial = sequencial;
        _contexto = contexto;
        _fk = fk;
    }

    public async Task<PagedResult<CidadeResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo,
        string? uf, CancellationToken ct = default)
    {
        var query = _read.Cidades.AsNoTracking().Include(c => c.Pais).AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(c => c.Descricao.Contains(search));
        if (ativo.HasValue)
            query = query.Where(c => c.Ativo == ativo.Value);
        if (!string.IsNullOrWhiteSpace(uf))
            query = query.Where(c => c.Uf == uf);

        // SQL Server 2008: materializa antes de paginar.
        var todos = await query.OrderBy(c => c.Descricao).ThenBy(c => c.Uf).ToListAsync(ct);
        if (page < 1) page = 1;
        if (limit < 1) limit = 10;
        return new PagedResult<CidadeResponseDto>(todos.Skip((page - 1) * limit).Take(limit).Select(ParaDto).ToList(), todos.Count);
    }

    public async Task<CidadeResponseDto?> ObterPorIdAsync(int id, CancellationToken ct = default)
    {
        var c = await _read.Cidades.AsNoTracking().Include(x => x.Pais).FirstOrDefaultAsync(x => x.IdCidade == id, ct);
        return c == null ? null : ParaDto(c);
    }

    /// <summary>CB-D2: a descrição mostra a UF, porque há muitos nomes repetidos em UFs diferentes.</summary>
    public async Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(string? texto, CancellationToken ct = default)
    {
        var query = _read.Cidades.AsNoTracking().Where(c => c.Ativo);
        if (!string.IsNullOrWhiteSpace(texto))
        {
            var t = texto.Trim();
            query = int.TryParse(t, out var id)
                ? query.Where(c => c.IdCidade == id || c.Descricao.Contains(t))
                : query.Where(c => c.Descricao.Contains(t));
        }
        var lista = await query.OrderBy(c => c.Descricao).ThenBy(c => c.Uf).ToListAsync(ct);
        return lista.Take(LimiteLookup).Select(c => new CadastroLookupDto(c.IdCidade.ToString(), DescricaoLookup(c.Descricao, c.Uf))).ToList();
    }

    public static string DescricaoLookup(string descricao, string uf) => $"{descricao} - {uf}";

    /// <summary>
    /// OP-CI-03 — SetInfoPais (Cidade.cs:210-250). O <c>finally</c> do legado grava os três valores sempre: só o país
    /// estrangeiro (diferente do da filial logada) os preenche; nos outros casos ficam vazios (CB-D3).
    /// </summary>
    public async Task<InfoPaisCidadeDto> InfoPaisAsync(int? idPais, CancellationToken ct = default)
    {
        var vazio = new InfoPaisCidadeDto(null, null, null);
        if (idPais is not > 0 || !await _read.Paises.AnyAsync(p => p.IdPais == idPais, ct))
            return vazio;

        var paisFilial = await PaisDaFilialAsync(ct);
        if (paisFilial == null || paisFilial == idPais)
            return vazio;

        var uf = await _read.Estados.AsNoTracking()
            .Where(e => EF.Functions.Like(e.Uf, "EX"))
            .Select(e => e.Uf)
            .FirstOrDefaultAsync(ct);
        return new InfoPaisCidadeDto(CepExterior, IbgeExterior, uf);
    }

    /// <summary>
    /// GetEntidadePaisFilialLogado (AcessoGlobalFactory.cs:1425-1431): país da cidade do primeiro endereço ativo
    /// Comercial da entidade da filial (GLOFILIAL.IDGLOFILIAL = IDGLOENTIDADE).
    /// </summary>
    private Task<int?> PaisDaFilialAsync(CancellationToken ct) => PaisDaFilialAsync(_read, _contexto.IdFilial, ct);

    internal static async Task<int?> PaisDaFilialAsync(AcessoGlobalReadDbContext read, int idFilial, CancellationToken ct) =>
        await (from ee in read.EntidadeEnderecos.AsNoTracking()
               join c in read.Cidades.AsNoTracking() on ee.IdCidade equals c.IdCidade
               where ee.IdEntidade == idFilial && ee.TipoEndereco == EnderecoTipo.ComercialResidencial && ee.Ativo
               orderby ee.IdEntidadeEndereco
               select (int?)c.IdPais).FirstOrDefaultAsync(ct);

    public async Task<Result<CidadeResponseDto>> CriarAsync(SalvarCidadeDto dto, CancellationToken ct = default)
    {
        var c = new Cidade();
        Aplicar(c, dto);
        var erro = await ValidarAsync(c, dto, ct);
        if (erro != null)
            return Result<CidadeResponseDto>.Fail(erro);

        // Construtor do legado e as cidades criadas pelo usuário no banco: tipo 1795, latitude/longitude 0.
        var agora = DateTime.Now;
        c.IdCidade = await _sequencial.ProximoAsync(SequencialNome, SequencialTipo.Geral, ct);
        c.IdTipoCidade = Cidade.TipoCidadePadrao;
        c.Latitude = 0;
        c.Longitude = 0;
        c.IdUsuarioInclusao = _contexto.IdUsuario;
        c.DataInclusao = agora.Date;
        c.HoraInclusao = agora;
        _context.Cidades.Add(c);
        await _context.SaveChangesAsync(ct);
        return await ObterOuDtoAsync(c, ct);
    }

    public async Task<Result<CidadeResponseDto>> AtualizarAsync(int id, SalvarCidadeDto dto, CancellationToken ct = default)
    {
        var c = await _context.Cidades.FirstOrDefaultAsync(x => x.IdCidade == id, ct);
        if (c == null)
            return Result<CidadeResponseDto>.Fail(new ValidationError("IdCidade", $"Cidade com ID {id} não encontrada."));
        if (!CadastroRegras.PermiteAlterar(c.Sistema, _contexto.IdUsuario))                          // OP-CI-04
            return Result<CidadeResponseDto>.Fail(new ValidationError("Sistema", CadastroRegras.MsgRegistroSistema));

        Aplicar(c, dto);
        var erro = await ValidarAsync(c, dto, ct);
        if (erro != null)
        {
            _context.ChangeTracker.Clear();
            return Result<CidadeResponseDto>.Fail(erro);
        }

        var agora = DateTime.Now;
        c.IdUsuarioAlteracao = _contexto.IdUsuario;
        c.DataAlteracao = agora.Date;
        c.HoraAlteracao = agora;
        await _context.SaveChangesAsync(ct);
        return await ObterOuDtoAsync(c, ct);
    }

    public async Task<Result<bool>> ExcluirAsync(int id, CancellationToken ct = default)
    {
        var c = await _context.Cidades.FirstOrDefaultAsync(x => x.IdCidade == id, ct);
        if (c == null)
            return Result<bool>.Fail(new ValidationError("IdCidade", $"Cidade com ID {id} não encontrada."));
        if (!CadastroRegras.PermiteAlterar(c.Sistema, _contexto.IdUsuario))                          // OP-CI-04
            return Result<bool>.Fail(new ValidationError("Sistema", CadastroRegras.MsgRegistroSistema));

        _context.Cidades.Remove(c);
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (_fk.Eh(e))
        {
            _context.ChangeTracker.Clear();
            return Result<bool>.Fail(new ValidationError("IdCidade", CadastroRegras.MsgEmUso));           // OP-CD-01
        }
        return Result<bool>.Ok(true);
    }

    /// <summary>Setters do legado: Descricao sem espaços nas pontas (OP-CI-01); texto vazio vira NULL.</summary>
    internal static void Aplicar(Cidade c, SalvarCidadeDto dto)
    {
        c.Descricao = (dto.Descricao ?? "").Trim();
        c.Uf = dto.Uf ?? "";
        c.IdPais = dto.IdPais ?? 0;
        c.Cep = CadastroRegras.Opcional(dto.Cep);
        c.CodigoIBGE = CadastroRegras.Opcional(dto.CodigoIBGE);
        c.Ativo = dto.Ativo;
    }

    /// <summary>Base.Validate (obrigatório e tamanho), ValidarCidade e ValidarCodigoIBGE, na ordem; o primeiro erro interrompe.</summary>
    internal async Task<ValidationError?> ValidarAsync(Cidade c, SalvarCidadeDto dto, CancellationToken ct)
    {
        var erro = CadastroRegras.Obrigatorio("Descricao", "Descrição", c.Descricao)                      // VAL-CI-01/02
            ?? CadastroRegras.Tamanho("Descricao", "Descrição", c.Descricao, 50)
            ?? CadastroRegras.Obrigatorio("Uf", "UF", c.Uf)
            ?? CadastroRegras.Tamanho("Uf", "UF", c.Uf, 2)
            ?? (c.IdPais <= 0 ? new ValidationError("IdPais", CadastroRegras.MsgObrigatorio("País")) : null)
            ?? CadastroRegras.Tamanho("Cep", "CEP", c.Cep, 8)
            ?? CadastroRegras.Tamanho("CodigoIBGE", "Cód. IBGE", c.CodigoIBGE, 7);
        if (erro != null)
            return erro;

        if (!await _read.Paises.AnyAsync(p => p.IdPais == c.IdPais, ct))
            return new ValidationError("IdPais", CadastroRegras.MsgNaoCadastrado("País"));
        var estado = await _read.Estados.AsNoTracking().FirstOrDefaultAsync(e => e.Uf == c.Uf, ct);
        if (estado == null)
            return new ValidationError("Uf", CadastroRegras.MsgNaoCadastrado("UF"));

        // ValidarCidade (Cidade.cs:128-171)
        if (TextoLegado.ReplaceClearString(c.Descricao, true, true, true).Length < 2)
            return new ValidationError("Descricao", MsgDescricaoMinimo);                                  // VAL-CI-03
        if (!string.IsNullOrEmpty(c.Cep))
        {
            if (!TextoLegado.ValidarStringNumerica(c.Cep))
                return new ValidationError("Cep", MsgCepNumerico);                                        // VAL-CI-04
            if (c.Cep.Length != 8)
                return new ValidationError("Cep", MsgCepTamanho);                                         // VAL-CI-05
        }

        var repetida = await _read.Cidades.AsNoTracking()
            .Where(x => x.Descricao == c.Descricao && x.IdPais == c.IdPais && x.Uf == c.Uf && x.IdCidade != c.IdCidade)
            .Select(x => (int?)x.IdCidade)
            .FirstOrDefaultAsync(ct);
        if (repetida != null)
            return new ValidationError("Descricao", string.Format(MsgCidadeCadastrada, c.Descricao, repetida)); // VAL-CI-06

        // ValidarCodigoIBGE (Cidade.cs:176-205): sem espaços nas pontas (OP-CI-02)
        if (string.IsNullOrEmpty(c.CodigoIBGE))
            return null;
        c.CodigoIBGE = c.CodigoIBGE.Trim();
        if (!TextoLegado.ValidarStringNumerica(c.CodigoIBGE))
            return new ValidationError("CodigoIBGE", MsgIbgeNumerico);                                    // VAL-CI-07
        if (c.CodigoIBGE.Length != 7)
            return new ValidationError("CodigoIBGE", MsgIbgeTamanho);                                     // VAL-CI-08
        var codigoCidade = c.CodigoIBGE.Substring(0, 2);
        if (!codigoCidade.Equals(estado.CodigoIBGE))
            return new ValidationError("CodigoIBGE", string.Format(MsgIbgeEstado, codigoCidade, estado.CodigoIBGE)); // VAL-CI-09
        return null;
    }

    private async Task<Result<CidadeResponseDto>> ObterOuDtoAsync(Cidade c, CancellationToken ct) =>
        Result<CidadeResponseDto>.Ok(await ObterPorIdAsync(c.IdCidade, ct) ?? ParaDto(c));

    private CidadeResponseDto ParaDto(Cidade c) =>
        new(c.IdCidade, c.Descricao, c.Uf, c.IdPais, c.Pais?.Descricao, c.Cep, c.CodigoIBGE, c.Ativo, c.Sistema,
            CadastroRegras.PermiteAlterar(c.Sistema, _contexto.IdUsuario), c.IdTipoCidade,
            c.IdUsuarioInclusao, c.DataInclusao, c.HoraInclusao, c.IdUsuarioAlteracao, c.DataAlteracao, c.HoraAlteracao);
}
