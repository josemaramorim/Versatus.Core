using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Location;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Domain.Services;

// RV-38a2 — cadastro rápido de cidade/bairro a partir do endereço. Spec: docs/spec_cadastro_bairro_cidade.md v1.0.
// Origem: aplicativo.acesso.global/FCadastroBairroCidade.cs (SetInfoDefaultBairro:147-194, MostrarMensagem:196-210,
// ValidateBaseProcesso:271-298, PersistirCadastro:114-145), User control/EnderecoEditor.cs (CadastrarCidadeBairro:148-192),
// ObjetoNegocio/GlobalUtil.cs (GetMensagemUFExterior:64-78), acesso.global/Cidade.cs (SetBairroPaisDefault:674-678) e
// Entidade.cs (RetornarEnderecoComercial:2198 → RetornarEnderecoNotaFiscalE).
public class CadastroCidadeBairroService
{
    public const string MsgBairroSemCidade =
        "Para cadastrar um novo bairro, deve ser informado a cidade.\r\nCaso cidade e bairro forem novos, então usar o botão para cadastro da nova cidade.";
    public const string MsgBairroObrigatorio = "Deve ser informado o bairro.";
    public const string MsgUfExterior = "O estado ({0}) informado NÃO está coerente com o país informado.";
    public const string BairroExterior = "EXTERIOR";
    private const string UfExterior = "EX";

    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly IGeradorSequencial _sequencial;
    private readonly IContextoExecucao _contexto;
    private readonly CidadeService _cidades;
    private readonly BairroService _bairros;

    public CadastroCidadeBairroService(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read, IGeradorSequencial sequencial,
        IContextoExecucao contexto, CidadeService cidades, BairroService bairros)
    {
        _context = context;
        _read = read;
        _sequencial = sequencial;
        _contexto = contexto;
        _cidades = cidades;
        _bairros = bairros;
    }

    /// <summary>
    /// OP-CR-02, 03, 12 e 13 — valores ao abrir a janela. <paramref name="idCidade"/>: a cidade do endereço.
    /// </summary>
    public async Task<Result<CadastroRapidoDto>> PadroesAsync(bool cadastroCidade, int? idCidade, CancellationToken ct = default)
    {
        var cidade = idCidade is > 0
            ? await _read.Cidades.AsNoTracking().FirstOrDefaultAsync(c => c.IdCidade == idCidade, ct)
            : null;

        if (!cadastroCidade)
        {
            if (cidade == null)                                                                       // OP-CR-02
                return Result<CadastroRapidoDto>.Fail(new ValidationError("IdCidade", MsgBairroSemCidade));
            // Modo Bairro: os campos vêm da cidade escolhida (OP-CR-11); país da filial não limpa nada.
            var bairro = await PaisDaFilialAsync(ct) is { } pf && pf != cidade.IdPais && EhExterior(cidade.Uf)
                ? BairroExterior
                : null;
            return Result<CadastroRapidoDto>.Ok(new CadastroRapidoDto(cidade.IdCidade, cidade.Descricao, cidade.Uf, cidade.IdPais,
                cidade.Cep, cidade.CodigoIBGE, bairro));
        }

        // OP-CR-03: sem cidade no endereço, a cidade do endereço comercial da filial logada.
        cidade ??= await CidadeComercialDaFilialAsync(ct);
        if (cidade == null)
            return Result<CadastroRapidoDto>.Ok(new CadastroRapidoDto(null, null, null, null, null, null, null));

        // OP-CR-12 (SetBairroPaisDefault): só o país e a UF; a descrição da cidade fica vazia.
        var paisFilial = await PaisDaFilialAsync(ct);
        var exterior = paisFilial != null && paisFilial != cidade.IdPais && EhExterior(cidade.Uf);   // OP-CR-13
        return Result<CadastroRapidoDto>.Ok(new CadastroRapidoDto(null, null, cidade.Uf, cidade.IdPais, null, null,
            exterior ? BairroExterior : null));
    }

    /// <summary>OP-CR-14 (setter IdPais → SetInfoPais, OP-CI-03) e, com a UF resultante, OP-CR-13 (SetInfoDefaultBairro).</summary>
    public async Task<TrocaPaisRapidoDto> TrocaPaisAsync(int? idPais, CancellationToken ct = default)
    {
        var info = await _cidades.InfoPaisAsync(idPais, ct);
        if (idPais is not > 0)
            return new TrocaPaisRapidoDto(info.Cep, info.CodigoIBGE, info.Uf, false, null);

        var paisFilial = await PaisDaFilialAsync(ct);
        if (paisFilial == null)
            return new TrocaPaisRapidoDto(info.Cep, info.CodigoIBGE, info.Uf, false, null);
        if (paisFilial == idPais)
            return new TrocaPaisRapidoDto(info.Cep, info.CodigoIBGE, info.Uf, true, null);
        return new TrocaPaisRapidoDto(info.Cep, info.CodigoIBGE, info.Uf, false, EhExterior(info.Uf) ? BairroExterior : null);
    }

    /// <summary>VAL-CR-01 — GetMensagemUFExterior: UF EX com o país da filial informa, sem bloquear.</summary>
    public async Task<AvisoUfRapidoDto> AvisoUfAsync(int? idPais, string? uf, CancellationToken ct = default)
    {
        if (!EhExterior(uf))
            return new AvisoUfRapidoDto(null);
        var paisFilial = await PaisDaFilialAsync(ct);
        return paisFilial != null && paisFilial == idPais
            ? new AvisoUfRapidoDto(string.Format(MsgUfExterior, uf))
            : new AvisoUfRapidoDto(null);
    }

    /// <summary>
    /// OP-CR-15 no modo Cidade, com CR-D1: VAL-CR-02, as regras da cidade (VAL-CI-01..09) e as do bairro (VAL-BA-01..04), e só
    /// então grava os dois juntos. Bairro recusado não deixa a cidade gravada.
    /// </summary>
    public async Task<Result<CidadeComBairroResponseDto>> CriarCidadeComBairroAsync(SalvarCidadeComBairroDto dto,
        CancellationToken ct = default)
    {
        var descricaoBairro = (dto.Bairro ?? "").Trim();
        if (descricaoBairro.Length == 0)                                                             // VAL-CR-02
            return Result<CidadeComBairroResponseDto>.Fail(new ValidationError("Bairro", MsgBairroObrigatorio));

        var cidade = new Cidade();
        var salvarCidade = new SalvarCidadeDto(dto.Descricao, dto.Uf, dto.IdPais, dto.Cep, dto.CodigoIBGE, true);
        CidadeService.Aplicar(cidade, salvarCidade);
        var erro = await _cidades.ValidarAsync(cidade, salvarCidade, ct);
        if (erro != null)
            return Result<CidadeComBairroResponseDto>.Fail(erro);

        var bairro = new Bairro();
        BairroService.Aplicar(bairro, new SalvarBairroDto(descricaoBairro, null, true));
        erro = await _bairros.ValidarAsync(bairro, ct, cidade);
        if (erro != null)
            return Result<CidadeComBairroResponseDto>.Fail(erro);

        // Os mesmos valores de CidadeService.CriarAsync e BairroService.CriarAsync.
        var agora = DateTime.Now;
        cidade.IdCidade = await _sequencial.ProximoAsync("Cidade", SequencialTipo.Geral, ct);
        cidade.IdTipoCidade = Cidade.TipoCidadePadrao;
        cidade.Latitude = 0;
        cidade.Longitude = 0;
        cidade.IdUsuarioInclusao = _contexto.IdUsuario;
        cidade.DataInclusao = agora.Date;
        cidade.HoraInclusao = agora;

        bairro.IdBairro = await _sequencial.ProximoAsync("Bairro", SequencialTipo.Geral, ct);
        bairro.IdCidade = cidade.IdCidade;
        bairro.IdUsuarioInclusao = _contexto.IdUsuario;
        bairro.DataInclusao = agora.Date;
        bairro.HoraInclusao = agora;

        _context.Cidades.Add(cidade);
        _context.Bairros.Add(bairro);
        await _context.SaveChangesAsync(ct);                                                          // uma transação (CR-D1)

        var cidadeDto = await _cidades.ObterPorIdAsync(cidade.IdCidade, ct);
        var bairroDto = await _bairros.ObterPorIdAsync(bairro.IdBairro, ct);
        return Result<CidadeComBairroResponseDto>.Ok(new CidadeComBairroResponseDto(cidadeDto!, bairroDto!));
    }

    internal static bool EhExterior(string? uf) => string.Equals(uf, UfExterior, StringComparison.OrdinalIgnoreCase);

    private Task<int?> PaisDaFilialAsync(CancellationToken ct) => CidadeService.PaisDaFilialAsync(_read, _contexto.IdFilial, ct);

    /// <summary>RetornarEnderecoComercial: o primeiro endereço Comercial da entidade da filial, ativo ou não.</summary>
    private async Task<Cidade?> CidadeComercialDaFilialAsync(CancellationToken ct) =>
        await (from ee in _read.EntidadeEnderecos.AsNoTracking()
               join c in _read.Cidades.AsNoTracking() on ee.IdCidade equals c.IdCidade
               where ee.IdEntidade == _contexto.IdFilial && ee.TipoEndereco == EnderecoTipo.ComercialResidencial
               orderby ee.IdEntidadeEndereco
               select c).FirstOrDefaultAsync(ct);
}
