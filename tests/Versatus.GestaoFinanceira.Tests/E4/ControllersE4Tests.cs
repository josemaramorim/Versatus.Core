using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.Framework.Pagination;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Api.Controllers;
using Versatus.GestaoFinanceira.Application.Handlers.Documentos;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.GestaoFinanceira.Infrastructure.Repositories;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E4;

/// <summary>
/// E4-T08a — controllers do documento e da parcela (contracts/documento.md): mapeamento HTTP (200/201/204/400/404)
/// com o serviço de consulta mockado e, nas operações e na edição, DTO → comando → handler/serviço real
/// (InMemory) → DTO de resposta. As regras (VAL/OP) já têm teste próprio nas E4-T05..T07; aqui só se prova que
/// o contrato chega a elas. A filial vem do usuário logado.
/// </summary>
public class ControllersE4Tests : IDisposable
{
    private const int Usuario = 7;

    private readonly CenarioE4 _cenario = new();
    private readonly CadastroDocumentoFalso _cadastro = new();
    private readonly Mock<IParametroRepository> _parametros = new();
    private readonly SequencialFalso _sequencial = new();

    public ControllersE4Tests()
    {
        _cenario.Contexto.SetupGet(c => c.IdEmpresa).Returns(1);
        _cenario.Contexto.SetupGet(c => c.IdUsuario).Returns(Usuario);
        Parametro(DocumentoPersistencia.ParametroVerificarDocumentoExiste, "True");
        Parametro(DocumentoPersistencia.ParametroPortadorPadrao, "1");
        _cadastro.FormasCobranca[6] = FormaCobrancaTipo.Boleto;
    }

    public void Dispose() => _cenario.Dispose();

    // ======================= Consultas (serviço mockado) ===========================================

    [Fact]
    public async Task Documento_Paginado_RepassaOFiltro()
    {
        var service = new Mock<IDocumentoService>();
        var filtro = new FiltroDocumentoDto(IdEntidade: 99);
        service.Setup(s => s.ListarPaginadoAsync(filtro, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PagedResult<DocumentoListaDto>([], 0));

        var r = await Controller(service.Object).ListarPaginado(filtro, default);

        r.Should().BeOfType<OkObjectResult>();
        service.VerifyAll();
    }

    [Fact]
    public async Task Documento_Get_UsaAFilialDoUsuario()
    {
        var service = new Mock<IDocumentoService>();
        service.Setup(s => s.ObterPorIdAsync(50, CenarioE4.Filial, It.IsAny<CancellationToken>()))
            .ReturnsAsync(DocumentoDtoMapper.ParaDto(CenarioE4.Documento(50)));

        var r = await Controller(service.Object).ObterPorId(50, default);

        Corpo<DocumentoDto>(r).IdDocumento.Should().Be(50);
    }

    [Fact]
    public async Task Documento_Get_Inexistente_Retorna404()
        => (await Controller(Mock.Of<IDocumentoService>()).ObterPorId(9, default)).Should().BeOfType<NotFoundResult>();

    [Fact]
    public async Task Documento_Completo_Inexistente_Retorna404()
        => (await Controller(Mock.Of<IDocumentoService>()).ObterCompleto(9, default)).Should().BeOfType<NotFoundResult>();

    [Fact]
    public async Task Documento_ParcelaPorNumero_Inexistente_Retorna404()
        => (await Controller(Mock.Of<IDocumentoService>()).ObterParcelaPorNumero(9, 1, default)).Should().BeOfType<NotFoundResult>();

    [Fact]
    public async Task Documento_PossuiMovimentoEBoleto_Retorna200()
    {
        var service = new Mock<IDocumentoService>();
        service.Setup(s => s.PossuiMovimentoAsync(50, CenarioE4.Filial, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        Corpo<bool>(await Controller(service.Object).PossuiMovimento(50, default)).Should().BeTrue();
        Corpo<bool>(await Controller(service.Object).PossuiBoleto(50, default)).Should().BeFalse();
    }

    [Fact]
    public async Task Parcela_Get_Inexistente_Retorna404()
        => (await new ParcelaController(Mock.Of<IDocumentoService>(), _cenario.Contexto.Object).ObterPorId(9, default))
            .Should().BeOfType<NotFoundResult>();

    [Fact]
    public async Task Parcela_Paginado_MovimentosELiquidacoes_Retornam200()
    {
        var service = new Mock<IDocumentoService>();
        var filtro = new FiltroParcelaDto(Boleto: true);
        service.Setup(s => s.ListarParcelasPaginadoAsync(filtro, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PagedResult<DocumentoParcelaListaDto>([], 0));
        service.Setup(s => s.ListarMovimentosDaParcelaAsync(CenarioE4.Filial, 60, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        service.Setup(s => s.ListarLiquidacoesDaParcelaAsync(CenarioE4.Filial, 60, It.IsAny<CancellationToken>())).ReturnsAsync([5]);
        var c = new ParcelaController(service.Object, _cenario.Contexto.Object);

        (await c.ListarPaginado(filtro, default)).Should().BeOfType<OkObjectResult>();
        (await c.ListarMovimentos(60, default)).Should().BeOfType<OkObjectResult>();
        Corpo<IReadOnlyList<int>>(await c.ListarLiquidacoes(60, default)).Should().Equal(5);
        service.VerifyAll();
    }

    // ======================= Operações (handlers reais, InMemory) ===================================

    [Fact]
    public async Task Incluir_Retorna201ComODocumentoCompleto()
    {
        var r = await Controller().Incluir(new GravarDocumentoDto(Novo()), IncluirHandler(), default);

        var criado = r.Should().BeOfType<CreatedAtActionResult>().Subject;
        criado.ActionName.Should().Be(nameof(DocumentoController.ObterCompleto));
        var dto = (DocumentoCompletoDto)criado.Value!;
        dto.Documento.IdDocumento.Should().Be(1000);
        dto.Documento.IdFilial.Should().Be(CenarioE4.Filial);
        dto.Parcelas.Should().ContainSingle().Which.Valor.Should().Be(300m);
    }

    [Fact]
    public async Task Incluir_Invalido_Retorna400ComAMensagem()
    {
        var r = await Controller().Incluir(new GravarDocumentoDto(Novo() with { IdOperacao = 999 }), IncluirHandler(), default);

        Mensagem(r).Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Incluir_GerarPelaCondicao_RepassaOAjuste()
    {
        CondicaoDuasParcelas();

        var r = await Controller().Incluir(new GravarDocumentoDto(Novo() with { Parcelas = [] }, AjusteParcelasDto.GerarPelaCondicao),
            IncluirHandler(), default);

        ((DocumentoCompletoDto)r.Should().BeOfType<CreatedAtActionResult>().Subject.Value!).Parcelas.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Alterar_Retorna200()
    {
        await _cenario.SemearAsync(Gravado(50));
        var dto = DocumentoEdicaoMapper.ParaDto(Gravado(50)) with { Historico = "Alterado" };

        var r = await Controller().Alterar(50, new GravarDocumentoDto(dto), AlterarHandler(), default);

        Corpo<DocumentoCompletoDto>(r).Documento.Historico.Should().Be("Alterado");
    }

    [Fact]
    public async Task Alterar_IdDaRotaDiferenteDoCorpo_Retorna400()
    {
        var r = await Controller().Alterar(51, new GravarDocumentoDto(DocumentoEdicaoMapper.ParaDto(Gravado(50))), AlterarHandler(), default);

        Mensagem(r).Should().Be("O documento do corpo (50) não é o da rota (51).");
    }

    [Fact]
    public async Task Alterar_Inexistente_Retorna404()
    {
        var r = await Controller().Alterar(50, new GravarDocumentoDto(DocumentoEdicaoMapper.ParaDto(Gravado(50))), AlterarHandler(), default);

        r.Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task Excluir_Retorna204_EInexistente404()
    {
        await _cenario.SemearAsync(Gravado(50));

        (await Controller().Excluir(50, ExcluirHandler(), default)).Should().BeOfType<NoContentResult>();
        (await Controller().Excluir(50, ExcluirHandler(), default)).Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task Excluir_Recusado_Retorna400()
    {
        await _cenario.SemearAsync(Gravado(50, SituacaoDocumento.Liquidado));

        Mensagem(await Controller().Excluir(50, ExcluirHandler(), default)).Should().Contain("Liquidado");
    }

    [Fact]
    public async Task Cancelar_Retorna200ComOCancelamento()
    {
        await _cenario.SemearAsync(Gravado(50));

        var r = await Controller().Cancelar(50, new CancelarDocumentoDto([60], "Motivo", CenarioE4.Emissao), CancelarHandler(), default);

        var dto = Corpo<DoctoCanceladoDto>(r);
        (dto.IdDocumento, dto.Motivo).Should().Be((50, "Motivo"));
        dto.Parcelas.Should().Equal(60);
    }

    [Fact]
    public async Task Cancelar_SemParcelas_Retorna400_EInexistente404()
    {
        await _cenario.SemearAsync(Gravado(50));

        Mensagem(await Controller().Cancelar(50, new CancelarDocumentoDto([], "M", CenarioE4.Emissao), CancelarHandler(), default))
            .Should().Be(DocumentoPersistencia.MsgCancelamentoSemParcelas);
        (await Controller().Cancelar(9, new CancelarDocumentoDto([60], "M", CenarioE4.Emissao), CancelarHandler(), default))
            .Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task Manutencao_Retorna200_MapeandoParcelasEItens()
    {
        await _cenario.SemearAsync(Gravado(50));
        var dto = new ManutencaoDocumentoDto("DOC-50", "CED", "Hist",
            [new ParcelaManutencaoDto(60, false, false, 9, 6, Favorecido: "Fav")],
            [new ItemFinanceiroEdicaoDto(0, 7, ItemFinanceiroAplicar.DepoisVencimento, ItemFinanceiroAplicacao.ValorParcelado,
                CalculoItemFinanceiro.Somar, 2m)]);

        var r = await Controller().Manutencao(50, dto, ManutencaoHandler(), default);

        var completo = Corpo<DocumentoCompletoDto>(r);
        completo.Documento.NumeroCedente.Should().Be("CED");
        completo.Parcelas.Single(p => p.IdDocumentoParcela == 60).Should().Match<DocumentoParcelaDto>(p => p.IdPortador == 9 && p.Favorecido == "Fav");
        completo.ItensFinanceiros.Should().ContainSingle(i => i.IdItemFinanceiro == 7 && i.Valor == 2m);
    }

    [Fact]
    public async Task Manutencao_Recusada_Retorna400_EInexistente404()
    {
        await _cenario.SemearAsync(Gravado(50, SituacaoDocumento.Liquidado));

        Mensagem(await Controller().Manutencao(50, new ManutencaoDocumentoDto("DOC-50", "", ""), ManutencaoHandler(), default))
            .Should().Be(DocumentoManutencaoService.MsgSituacaoDocumento);
        (await Controller().Manutencao(9, new ManutencaoDocumentoDto("X", "", ""), ManutencaoHandler(), default))
            .Should().BeOfType<NotFoundResult>();
    }

    // ======================= Edição (DocumentoPersistencia real, sem gravar) =========================

    [Fact]
    public async Task Edicao_Valor_DevolveODocumentoEditado_SemGravar()
    {
        var r = await Controller().Valor(new EdicaoValorDto(Novo(), 450m), Persistencia(), default);

        Corpo<DocumentoEdicaoDto>(r).Valor.Should().Be(450m);
        _cenario.ReadContext.Documentos.Should().BeEmpty();
    }

    [Fact]
    public async Task Edicao_PagarReceber_RepassaOTipo()
    {
        var r = await Controller().PagarReceber(new EdicaoPagarReceberDto(Novo(), PagarReceberTipo.Pagar), Persistencia(), default);

        Corpo<DocumentoEdicaoDto>(r).PagarReceber.Should().Be(PagarReceberTipo.Pagar);
    }

    [Fact]
    public async Task Edicao_Operacao_Invalida_Retorna400()
    {
        var r = await Controller().Operacao(new EdicaoIdDto(Novo(), 999), Persistencia(), default);

        r.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task Edicao_Tributo_Ausente_Retorna400()
    {
        Mensagem(await Controller().RemoverTributo(new EdicaoIdDto(Novo(), 3), Persistencia(), default))
            .Should().Be("O tributo 3 não está no documento.");
        Mensagem(await Controller().PercentualTributo(new EdicaoTributoDto(Novo(), 3, 1m), Persistencia(), default))
            .Should().Be("O tributo 3 não está no documento.");
        Mensagem(await Controller().ValorTributo(new EdicaoTributoDto(Novo(), 3, 1m), Persistencia(), default))
            .Should().Be("O tributo 3 não está no documento.");
    }

    [Fact]
    public async Task Edicao_TaxaCartao_ItemAusente_Retorna400()
        => Mensagem(await Controller().TaxaCartao(new EdicaoIdDto(Novo(), 7), Persistencia(), default))
            .Should().Be("O item financeiro 7 não está no documento.");

    [Fact]
    public async Task TipoDocumentoSequencial_DevolveOIndicador_OuNotFound()
    {
        _cadastro.TiposDocumento[31] = new(31, "Sequencial", true, DisponibilidadeTipoDocumento.Ambos);

        ((OkObjectResult)await Controller().TipoDocumentoSequencial(31, _cadastro, default)).Value.Should().Be(true);
        (await Controller().TipoDocumentoSequencial(404, _cadastro, default)).Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task Edicao_ItemFinanceiro_RemoverAusente_Retorna400()
        => Mensagem(await Controller().RemoverItemFinanceiro(new EdicaoIdDto(Novo(), 7), Persistencia(), default))
            .Should().Be("O item financeiro 7 não está no documento.");

    [Fact]
    public async Task Edicao_ItemFinanceiro_AdicionarInexistente_Retorna400()
        => Mensagem(await Controller().AdicionarItemFinanceiro(new EdicaoIdDto(Novo(), 404), Persistencia(), default))
            .Should().Be("O item financeiro 404 não existe.");

    [Fact]
    public async Task Edicao_ValorConvertido_Retorna200()
        => Corpo<ValorConvertidoDto>(await Controller().ValorConvertido(Novo(), Persistencia(), default)).ValorConvertido.Should().Be(300m);

    // ======================= Mapeamento DTO ↔ entidade ===============================================

    [Fact]
    public void Mapper_IdaEVolta_PreservaOsCamposEditaveis()
    {
        var dto = Novo() with
        {
            Historico = "Hist",
            NumeroCedente = "CED",
            Tributos = [new DocumentoTributoDto(3, 4, 300m, 1.5m, 4.5m)],
            ItensFinanceiros = [new ItemFinanceiroEdicaoDto(5, 7, ItemFinanceiroAplicar.DepoisVencimento, ItemFinanceiroAplicacao.ValorParcelado,
                CalculoItemFinanceiro.Subtrair, 2m, 10, true, 1)],
            Comissionados = [new DocumentoComissionadoDto(8, 2m)],
            Cartao = new DocumentoCartaoDto(2, "AUT", TipoCartao.Credito, 3m),
        };

        var volta = DocumentoEdicaoMapper.ParaDto(DocumentoEdicaoMapper.ParaEntidade(dto, CenarioE4.Filial));

        volta.Should().BeEquivalentTo(dto);
    }

    [Fact]
    public void Mapper_TextoNulo_ViraVazio_ComoAEntidade()
    {
        var d = DocumentoEdicaoMapper.ParaEntidade(Novo() with { NumeroDocumento = null }, CenarioE4.Filial);

        (d.NumeroDocumento, d.Historico, d.NumeroCedente).Should().Be(("", "", ""));
    }

    [Fact]
    public void Mapper_ParaEntidade_UsaAFilialDoUsuario()
    {
        var d = DocumentoEdicaoMapper.ParaEntidade(Novo(), CenarioE4.Filial);

        d.IdFilial.Should().Be(CenarioE4.Filial);
        d.Parcelas.Should().OnlyContain(p => p.IdFilial == CenarioE4.Filial);
    }

    // ---- Apoio --------------------------------------------------------------------------------------

    private DocumentoController Controller(IDocumentoService? service = null)
        => new(service ?? Mock.Of<IDocumentoService>(), _cenario.Contexto.Object);

    private static DocumentoEdicaoDto Novo() => new(0, 3, "DOC-0", 4, 5, 1, 1, 0, 6, 99, PagarReceberTipo.Receber, CenarioE4.Emissao,
        300m, null, null, null, null, null, null, SituacaoDocumento.Aberto,
        [new ParcelaEdicaoDto(0, 1, CenarioE4.Emissao.AddDays(30), 300m, 2, 6)]);

    private static Documento Gravado(int id, SituacaoDocumento situacao = SituacaoDocumento.Aberto)
    {
        var documento = CenarioE4.Documento(id, situacao: situacao);
        documento.AdicionarParcela(CenarioE4.Parcela(60, id, 1, 150m, CenarioE4.Emissao.AddDays(30)));
        documento.AdicionarParcela(CenarioE4.Parcela(61, id, 2, 150m, CenarioE4.Emissao.AddDays(60)));
        return documento;
    }

    private void CondicaoDuasParcelas()
    {
        _cadastro.Condicoes[5] = new CondicaoPagamentoInfo(5, Disponibilidade.Ambas, 8);
        _cadastro.CondicoesParcelamento[5] = new CondicaoParcelamento(5, CondicaoPagtoTipo.Parcelada, false, true, false,
            ParcelamentoArredondamento.Ultima, [new RegraParcelada(1, 0, 50m, 0m), new RegraParcelada(2, 0, 50m, 0m)]);
        _cadastro.CondicoesGeracao[5] = new CondicaoGeracao(5, CondicaoPagtoTipo.Parcelada, VencimentoTipo.Normal, ParcelamentoTipo.DiasEntreParcela,
            DivisaoParcelamentoTipo.Percentual, 30, 2, 0, false, ParcelamentoArredondamento.Ultima, null,
            [new RegraGeracao(30, 50m), new RegraGeracao(60, 50m)], []);
    }

    private void Parametro(string nome, string valor)
        => _parametros.Setup(p => p.GetParametroValorAsync(nome, It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(valor);

    private DocumentoRepository Repositorio() => new(_cenario.Context, _cenario.ReadContext);

    private IncluirDocumentoHandler IncluirHandler() => new(Persistencia(), Repositorio());

    private AlterarDocumentoHandler AlterarHandler() => new(Persistencia(), Repositorio());

    private ExcluirDocumentoHandler ExcluirHandler() => new(Persistencia(), Repositorio());

    private CancelarDocumentoHandler CancelarHandler() => new(Persistencia(), Repositorio());

    private ManutencaoDocumentoHandler ManutencaoHandler()
        => new(new DocumentoManutencaoService(Repositorio(), _cadastro, Persistencia(), new PortaGravacaoFalsa(), new ImagemNula(),
            _sequencial, _cenario.Contexto.Object), Repositorio());

    private DocumentoPersistencia Persistencia() => new(
        _cadastro,
        new SemBloqueio(),
        new RateioTributoOk(),
        new ComissaoDocumentoPendente(),
        Repositorio(),
        _parametros.Object,
        _cenario.Contexto.Object,
        new ConversorFalso(),
        new DocumentoGeracaoParcelasService(_cadastro, new CalendarioFalso(), _parametros.Object, _cenario.Contexto.Object),
        _sequencial,
        new PortaGravacaoFalsa(),
        new PortaGravacaoFalsa());

    private static string Mensagem(IActionResult r)
    {
        var corpo = r.Should().BeOfType<BadRequestObjectResult>().Subject.Value!;
        return (string)corpo.GetType().GetProperty("message")!.GetValue(corpo)!;
    }

    private static T Corpo<T>(IActionResult r) => (T)r.Should().BeOfType<OkObjectResult>().Subject.Value!;

    private sealed class ImagemNula : IImagemBoletoParcelaPorta
    {
        public Task ExcluirAsync(int idDocumentoParcela, int idFilial, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class SemBloqueio : IDataBloqueioPorta
    {
        public Task<string?> ValidarAsync(string rotulo, DateTime data, CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
    }

    private sealed class RateioTributoOk : IRateioTributoPorta
    {
        public Task<ValidationResult> ValidarClassesAsync(Documento documento, CancellationToken cancellationToken = default)
            => Task.FromResult(ValidationResult.Ok());
    }
}
