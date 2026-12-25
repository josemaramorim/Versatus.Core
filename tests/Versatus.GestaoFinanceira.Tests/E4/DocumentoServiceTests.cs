using FluentAssertions;
using Moq;
using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.SharedKernel.Enums;
using static Versatus.GestaoFinanceira.Tests.E4.CenarioE4;

namespace Versatus.GestaoFinanceira.Tests.E4;

/// <summary>
/// E4-T05a — DocumentoService (consultas, OP-E4-27): paginação materializada, filtros, detalhe
/// completo, parcela por id e por número, movimentos e liquidações da parcela, ParcelaMovto/ParcelaBoleto.
/// </summary>
public class DocumentoServiceTests
{
    private static async Task<CenarioE4> CenarioComDoisDocumentosAsync()
    {
        var c = new CenarioE4();
        var receber = Documento(1, valor: 200m, entidade: 99, numero: "NF-100");
        receber.AdicionarParcela(Parcela(1, 1, 1, 100m, new DateTime(2027, 1, 10), boleto: true));
        receber.AdicionarParcela(Parcela(2, 1, 2, 100m, new DateTime(2027, 2, 10)));
        var pagar = Documento(2, valor: 50m, entidade: 77, pagarReceber: PagarReceberTipo.Pagar, numero: "CP-7",
            situacao: SituacaoDocumento.Liquidado, emissao: new DateTime(2026, 11, 1));
        pagar.AdicionarParcela(Parcela(3, 2, 1, 50m, new DateTime(2026, 12, 1), situacao: SituacaoDocumento.Liquidado));
        var outraFilial = Documento(1, filial: 20, valor: 10m);
        await c.SemearAsync(receber, pagar, outraFilial);
        return c;
    }

    [Fact]
    public async Task OP_E4_27_ListarPaginado_SoDaFilial_PaginadoEmMemoria()
    {
        using var c = await CenarioComDoisDocumentosAsync();

        var pagina = await c.Service().ListarPaginadoAsync(new FiltroDocumentoDto(Page: 2, Limit: 1));

        pagina.Total.Should().Be(2, "o documento da filial 20 não entra");
        pagina.Items.Should().ContainSingle().Which.IdDocumento.Should().Be(2);
    }

    [Fact]
    public async Task OP_E4_27_ListarPaginado_TrazNomeDaEntidadeEDescricaoDaOperacao()
    {
        using var c = await CenarioComDoisDocumentosAsync();
        c.Nomes.Setup(x => x.ObterNomesEntidadesAsync(It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new ItemLookupDto(99, "Cliente 99")]);
        c.Nomes.Setup(x => x.ObterDescricoesOperacoesAsync(It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new ItemLookupDto(4, "Venda")]);

        var pagina = await c.Service().ListarPaginadoAsync(new FiltroDocumentoDto(Page: 1, Limit: 1));

        var linha = pagina.Items.Should().ContainSingle().Subject;
        linha.IdDocumento.Should().Be(1);
        linha.NomeEntidade.Should().Be("Cliente 99");
        linha.DescricaoOperacao.Should().Be("Venda");
        c.Nomes.Verify(x => x.ObterNomesEntidadesAsync(
            It.Is<IReadOnlyCollection<int>>(ids => ids.SequenceEqual(new[] { 99 })), It.IsAny<CancellationToken>()), Times.Once,
            "só os ids da página");
    }

    [Fact]
    public async Task OP_E4_27_ListarPaginado_PaginaVazia_NaoConsultaNomes()
    {
        using var c = await CenarioComDoisDocumentosAsync();

        var pagina = await c.Service().ListarPaginadoAsync(new FiltroDocumentoDto(Page: 5, Limit: 10));

        pagina.Items.Should().BeEmpty();
        pagina.Total.Should().Be(2);
        c.Nomes.Verify(x => x.ObterNomesEntidadesAsync(It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task OP_E4_27_ListarPaginado_Filtros()
    {
        using var c = await CenarioComDoisDocumentosAsync();
        var service = c.Service();

        (await service.ListarPaginadoAsync(new FiltroDocumentoDto(PagarReceber: PagarReceberTipo.Pagar))).Items.Single().IdDocumento.Should().Be(2);
        (await service.ListarPaginadoAsync(new FiltroDocumentoDto(NumeroDocumento: "NF"))).Items.Single().IdDocumento.Should().Be(1);
        (await service.ListarPaginadoAsync(new FiltroDocumentoDto(IdSituacao: SituacaoDocumento.Liquidado))).Items.Single().IdDocumento.Should().Be(2);
        (await service.ListarPaginadoAsync(new FiltroDocumentoDto(EmissaoAte: new DateTime(2026, 11, 30)))).Items.Single().IdDocumento.Should().Be(2);
        (await service.ListarPaginadoAsync(new FiltroDocumentoDto(VencimentoDe: new DateTime(2027, 2, 1), VencimentoAte: new DateTime(2027, 2, 28))))
            .Items.Single().IdDocumento.Should().Be(1, "vencimento filtra pelas parcelas");
    }

    [Fact]
    public async Task OP_E4_27_ObterCompleto_TrazAgregadoComMovimentos()
    {
        using var c = await CenarioComDoisDocumentosAsync();
        await c.SemearAsync(Movimento(1, 1, ProcessoOrigem.Liquidacao, 500));

        var completo = await c.Service().ObterCompletoAsync(1, Filial);

        completo!.Documento.NumeroDocumento.Should().Be("NF-100");
        completo.Parcelas.Select(p => p.NumeroParcela).Should().Equal(1, 2);
        completo.Parcelas[0].Movimentos.Should().ContainSingle().Which.IdOrigem.Should().Be(500);
        completo.Parcelas[0].Boleto.Boleto.Should().BeTrue();
        completo.Cartao.Should().BeNull();
    }

    [Fact]
    public async Task OP_E4_27_ObterPorId_Inexistente_DevolveNulo()
    {
        using var c = await CenarioComDoisDocumentosAsync();

        (await c.Service().ObterPorIdAsync(1, 20)).Should().NotBeNull("mesma chave em outra filial");
        (await c.Service().ObterPorIdAsync(9, Filial)).Should().BeNull();
        (await c.Service().ObterCompletoAsync(9, Filial)).Should().BeNull();
    }

    [Fact]
    public async Task OP_E4_27_ListarParcelas_ComDadosDoDocumento_EFiltros()
    {
        using var c = await CenarioComDoisDocumentosAsync();
        var service = c.Service();

        var todas = await service.ListarParcelasPaginadoAsync(new FiltroParcelaDto(Limit: 50));
        todas.Total.Should().Be(3);
        todas.Items.Select(p => p.IdDocumentoParcela).Should().Equal([3, 1, 2], "ordem por vencimento");
        todas.Items.Single(p => p.IdDocumentoParcela == 3).NumeroDocumento.Should().Be("CP-7");

        (await service.ListarParcelasPaginadoAsync(new FiltroParcelaDto(IdEntidade: 99))).Total.Should().Be(2);
        (await service.ListarParcelasPaginadoAsync(new FiltroParcelaDto(Boleto: true))).Items.Single().IdDocumentoParcela.Should().Be(1);
        (await service.ListarParcelasPaginadoAsync(new FiltroParcelaDto(IdSituacao: SituacaoDocumento.Aberto))).Total.Should().Be(2);
    }

    [Fact]
    public async Task E4_T09b_ListarParcelas_FiltrosDaPesquisa_AcaoEmissaoENumero()
    {
        using var c = await CenarioComDoisDocumentosAsync();
        var service = c.Service();

        (await service.ListarParcelasPaginadoAsync(new FiltroParcelaDto(PagarReceber: PagarReceberTipo.Pagar)))
            .Items.Single().IdDocumentoParcela.Should().Be(3);
        (await service.ListarParcelasPaginadoAsync(new FiltroParcelaDto(EmissaoDe: new DateTime(2026, 11, 1), EmissaoAte: new DateTime(2026, 11, 1))))
            .Items.Single().IdDocumentoParcela.Should().Be(3, "emissão inclusiva nos dois extremos");
        (await service.ListarParcelasPaginadoAsync(new FiltroParcelaDto(NumeroDocumento: " NF ", Limit: 50)))
            .Items.Select(p => p.IdDocumentoParcela).Should().Equal(1, 2);
    }

    [Fact]
    public async Task E4_T09b_ListarParcelas_TrazComplementoPendenteSiglaENome()
    {
        using var c = new CenarioE4();
        var doc = Documento(1, valor: 100m, entidade: 99, numero: "NF-1");
        var parcela = Parcela(1, 1, 1, 100m, new DateTime(2027, 1, 10));
        parcela.Complemento = "Obs";
        parcela.ValorLiquidado = 30m;
        parcela.ValorCancelado = 10.005m;
        doc.AdicionarParcela(parcela);
        await c.SemearAsync(doc);
        c.Nomes.Setup(x => x.ObterSiglasTiposDocumentoAsync(It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new ItemLookupDto(3, "DUP")]);
        c.Nomes.Setup(x => x.ObterNomesEntidadesAsync(It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new ItemLookupDto(99, "Cliente 99")]);

        var linha = (await c.Service().ListarParcelasPaginadoAsync(new FiltroParcelaDto())).Items.Single();

        linha.Complemento.Should().Be("Obs");
        linha.ValorPendente.Should().Be(CalculoDocumentoFinanceiro.ValorPendente(100m, 30m, 10.005m, 0m), "CALC-E4-13 no servidor");
        linha.SiglaTipoDocumento.Should().Be("DUP");
        linha.NomeEntidade.Should().Be("Cliente 99");
        c.Nomes.Verify(x => x.ObterSiglasTiposDocumentoAsync(
            It.Is<IReadOnlyCollection<int>>(ids => ids.SequenceEqual(new[] { 3 })), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task E4_T09b_ListarParcelas_PaginaVazia_NaoConsultaNomes()
    {
        using var c = await CenarioComDoisDocumentosAsync();

        var pagina = await c.Service().ListarParcelasPaginadoAsync(new FiltroParcelaDto(IdEntidade: 12345));

        pagina.Items.Should().BeEmpty();
        c.Nomes.Verify(x => x.ObterSiglasTiposDocumentoAsync(It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<CancellationToken>()), Times.Never);
        c.Nomes.Verify(x => x.ObterNomesEntidadesAsync(It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task OP_E4_27_ObterParcela_PorIdEPorNumero()
    {
        using var c = await CenarioComDoisDocumentosAsync();
        var service = c.Service();

        (await service.ObterParcelaAsync(Filial, 2))!.NumeroParcela.Should().Be(2);
        (await service.ObterParcelaPorNumeroAsync(1, 2, Filial))!.IdDocumentoParcela.Should().Be(2);
        (await service.ObterParcelaPorNumeroAsync(1, 9, Filial)).Should().BeNull();
    }

    [Fact]
    public async Task OP_E4_27_Liquidacoes_SoOrigemLiquidacao_SemRepetir()
    {
        using var c = await CenarioComDoisDocumentosAsync();
        await c.SemearAsync(
            Movimento(1, 1, ProcessoOrigem.Liquidacao, 500),
            Movimento(2, 1, ProcessoOrigem.Liquidacao, 500),
            Movimento(3, 1, ProcessoOrigem.Estorno, 600),
            Movimento(4, 1, ProcessoOrigem.Liquidacao, 501));
        var service = c.Service();

        (await service.ListarMovimentosDaParcelaAsync(Filial, 1)).Should().HaveCount(4);
        (await service.ListarLiquidacoesDaParcelaAsync(Filial, 1)).Should().Equal(500, 501);
    }

    [Fact]
    public async Task OP_E4_27_ParcelaMovtoEParcelaBoleto()
    {
        using var c = await CenarioComDoisDocumentosAsync();
        await c.SemearAsync(Movimento(1, 2, ProcessoOrigem.Liquidacao, 500));
        var service = c.Service();

        (await service.PossuiMovimentoAsync(1, Filial)).Should().BeTrue();
        (await service.PossuiMovimentoAsync(2, Filial)).Should().BeFalse();
        (await service.PossuiBoletoAsync(1, Filial)).Should().BeTrue();
        (await service.PossuiBoletoAsync(2, Filial)).Should().BeFalse();
    }
}
