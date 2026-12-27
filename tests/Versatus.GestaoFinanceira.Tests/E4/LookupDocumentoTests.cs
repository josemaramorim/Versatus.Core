using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Versatus.Framework.Context;
using Versatus.GestaoFinanceira.Api.Controllers;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E4;

// Cobre (E4-T09a0): os filtros que os lookups do FDocumento.cs aplicam — lookupOperacao_GetExtraFilter,
// GetFiltroTipoDocumento e a filial do ambiente nas tabelas por filial. O SQL roda em LookupDocumentoBancoRealTests.
public class LookupDocumentoTests
{
    private const int Filial = 10;

    private readonly Mock<ILookupFinanceiroConsulta> _consulta = new();
    private readonly Mock<IContextoExecucao> _contexto = new();
    private readonly LookupFinanceiroService _service;

    public LookupDocumentoTests()
    {
        _contexto.SetupGet(c => c.IdFilial).Returns(Filial);
        _service = new LookupFinanceiroService(_consulta.Object, _contexto.Object);
    }

    [Theory]
    [InlineData(PagarReceberTipo.Receber, OperacaoTipo.Receber)]
    [InlineData(PagarReceberTipo.Pagar, OperacaoTipo.Pagar)]
    [InlineData(PagarReceberTipo.MovimentoCartao, OperacaoTipo.MovimentoCartao)]
    [InlineData((PagarReceberTipo)0, OperacaoTipo.Receber)]   // sem ação: o legado usa Receber
    public async Task Operacoes_FiltramPeloTipoDaAcao(PagarReceberTipo acao, OperacaoTipo esperado)
    {
        await _service.ListarOperacoesAsync(acao, "x");

        _consulta.Verify(c => c.ListarOperacoesAsync((int)esperado, "x", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(PagarReceberTipo.Receber, DisponibilidadeTipoDocumento.Receber)]
    [InlineData(PagarReceberTipo.Pagar, DisponibilidadeTipoDocumento.Pagar)]
    [InlineData(PagarReceberTipo.MovimentoCartao, DisponibilidadeTipoDocumento.Receber)]   // legado: só Pagar troca
    public async Task TiposDocumento_FiltramAmbosMaisADisponibilidadeDaAcao(PagarReceberTipo acao, DisponibilidadeTipoDocumento esperado)
    {
        IReadOnlyCollection<int>? recebidas = null;
        _consulta.Setup(c => c.ListarTiposDocumentoAsync(It.IsAny<IReadOnlyCollection<int>>(), null, It.IsAny<CancellationToken>()))
            .Callback<IReadOnlyCollection<int>, string?, CancellationToken>((ids, _, _) => recebidas = ids)
            .ReturnsAsync([]);

        await _service.ListarTiposDocumentoAsync(acao, null);

        recebidas.Should().BeEquivalentTo([(int)DisponibilidadeTipoDocumento.Ambos, (int)esperado]);
    }

    [Fact]
    public async Task TabelasPorFilial_UsamAFilialDoAmbiente()
    {
        await _service.ListarPortadoresAsync("p");
        await _service.ListarComissionadosAsync("c");

        _consulta.Verify(c => c.ListarPortadoresAsync(Filial, "p", It.IsAny<CancellationToken>()), Times.Once);
        _consulta.Verify(c => c.ListarComissionadosAsync(Filial, "c", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TabelasGlobais_RepassamOTexto()
    {
        await _service.ListarIndicesEconomicosAsync("i");
        await _service.ListarItensFinanceirosAsync("f");
        await _service.ListarTributosAsync("t");
        await _service.ListarBandeirasCartaoAsync("b");

        _consulta.Verify(c => c.ListarIndicesEconomicosAsync("i", It.IsAny<CancellationToken>()), Times.Once);
        _consulta.Verify(c => c.ListarItensFinanceirosAsync("f", It.IsAny<CancellationToken>()), Times.Once);
        _consulta.Verify(c => c.ListarTributosAsync("t", It.IsAny<CancellationToken>()), Times.Once);
        _consulta.Verify(c => c.ListarBandeirasCartaoAsync("b", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Controller_DevolveALista()
    {
        _consulta.Setup(c => c.ListarOperacoesAsync((int)OperacaoTipo.Pagar, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new ItemLookupDto(3, "Provisão a pagar")]);
        var controller = new LookupFinanceiroController(_service);

        var r = await controller.Operacoes(PagarReceberTipo.Pagar, null, CancellationToken.None);

        r.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeEquivalentTo(new[] { new ItemLookupDto(3, "Provisão a pagar") });
    }

    // E5-T09a (FM-B2) — FMovimentoCaixaBanco.lookupOperacao_GetExtraFilter (1597-1604): o tipo da conta (Caixa/Banco).
    [Theory]
    [InlineData(OperacaoTipo.Caixa)]
    [InlineData(OperacaoTipo.Banco)]
    public async Task Controller_ComTipoOperacao_FiltraPeloTipo(OperacaoTipo tipo)
    {
        _consulta.Setup(c => c.ListarOperacoesAsync((int)tipo, "s", It.IsAny<CancellationToken>()))
            .ReturnsAsync([new ItemLookupDto(7, "Suprimento")]);
        var controller = new LookupFinanceiroController(_service);

        var r = await controller.Operacoes(default, "s", CancellationToken.None, tipo);

        r.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeEquivalentTo(new[] { new ItemLookupDto(7, "Suprimento") });
        _consulta.Verify(c => c.ListarOperacoesAsync((int)OperacaoTipo.Receber, It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
