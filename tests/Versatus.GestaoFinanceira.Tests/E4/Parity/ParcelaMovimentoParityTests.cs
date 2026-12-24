using FluentAssertions;
using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.SharedKernel.Enums;
using static Versatus.GestaoFinanceira.Tests.E4.Parity.GoldenE4;

namespace Versatus.GestaoFinanceira.Tests.E4.Parity;

/// <summary>
/// E4-T06 — paridade dos cálculos da parcela e do movimento com o legado (igualdade exata de decimal):
/// CALC-E4-14, 15, 17, 18, 19, 21, 23, 24, 25 (13 e 16 usam os golden das 02 e 03). CALC-E4-20 está em
/// CondicaoPagamentoParityTests (E4-T07a0), junto com a geração das parcelas pela condição.
/// </summary>
public class ParcelaMovimentoParityTests
{
    public static IEnumerable<object[]> G14() => Casos("CALC-E4-14-valor-original.csv");

    [Theory]
    [MemberData(nameof(G14))]
    public void CALC_E4_14_ValorOriginal(string caso, Caso c)
        => CalculoDocumentoFinanceiro.ValorOriginalParcela(Dec(c["valor"]), Bool(c["semDocumento"]),
                Dec(c["documentoValor"]), Dec(c["documentoParcelado"]))
            .Should().Be(Dec(c["esperado"]), caso);

    public static IEnumerable<object[]> G15() => Casos("CALC-E4-15-valor-convertido.csv");

    [Theory]
    [MemberData(nameof(G15))]
    public void CALC_E4_15_ValorConvertido(string caso, Caso c)
        => CalculoDocumentoFinanceiro.ValorConvertidoParcela(Dec(c["valor"]), Bool(c["semDocumento"]),
                Dec(c["documentoParcelado"]), Dec(c["documentoConvertido"]))
            .Should().Be(Dec(c["esperado"]), caso);

    public static IEnumerable<object[]> G17() => Casos("CALC-E4-17-arredondar-parcelas.csv");

    [Theory]
    [MemberData(nameof(G17))]
    public void CALC_E4_17_ArredondarParcela(string caso, Caso c)
    {
        var valores = Lista(c["parcelas"]);
        bool ok = CalculoDocumentoFinanceiro.ArredondarParcela(!Bool(c["cpNula"]),
            Bool(c["ultima"]) ? ParcelamentoArredondamento.Ultima : ParcelamentoArredondamento.Primeira,
            Dec(c["valorParcelado"]), valores);

        if (c["esperado"] == "ERRO:ValorNegativo")
        {
            ok.Should().BeFalse(caso);
            return;
        }

        ok.Should().BeTrue(caso);
        valores.Should().Equal(Lista(c["esperado"]), caso);
    }

    public static IEnumerable<object[]> G18() => Casos("CALC-E4-18-parcela-nova.csv");

    [Theory]
    [MemberData(nameof(G18))]
    public void CALC_E4_18_ValorParcelaNova(string caso, Caso c)
        => CalculoDocumentoFinanceiro.ValorParcelaNova(Dec(c["valorParcelado"]), Lista(c["parcelas"]))
            .Should().Be(Dec(c["esperado"]), caso);

    public static IEnumerable<object[]> G19() => Casos("CALC-E4-19-recalcular-parcelas.csv");

    [Theory]
    [MemberData(nameof(G19))]
    public void CALC_E4_19_Recalcular(string caso, Caso c)
    {
        var condicao = Bool(c["cpNula"])
            ? null
            : new CalculoDocumentoFinanceiro.CondicaoRecalculo(Bool(c["alteraParcelas"]),
                Bool(c["parcelada"]) ? CondicaoPagtoTipo.Parcelada : CondicaoPagtoTipo.FaixaDias,
                Bool(c["divisaoPercentual"]), int.Parse(c["quantidadeParcela"]), Lista(c["percentuaisDivisao"]),
                Bool(c["ultima"]) ? ParcelamentoArredondamento.Ultima : ParcelamentoArredondamento.Primeira);
        var valores = Lista(c["parcelas"]);

        var r = CalculoDocumentoFinanceiro.RecalcularValorParcela(condicao, Dec(c["valorParcelado"]), valores);

        if (c["recalculou"] == "erro")
        {
            r.ValorNegativo.Should().BeTrue(caso);
            return;
        }

        r.ValorNegativo.Should().BeFalse(caso);
        r.Recalculou.Should().Be(Bool(c["recalculou"]), caso);
        valores.Should().Equal(Lista(c["esperado"]), caso);
    }

    public static IEnumerable<object[]> G21() => Casos("CALC-E4-21-atualizacao-titulo.csv");

    [Theory]
    [MemberData(nameof(G21))]
    public void CALC_E4_21_AtualizacaoTitulo(string caso, Caso c)
    {
        var r = CalculoDocumentoFinanceiro.AtualizarTitulo(Dec(c["valor"]), Dec(c["valorCarregado"]),
            Bool(c["estorno"]) ? TipoDocumentoMovimento.Estorno : TipoDocumentoMovimento.Liquidacao,
            ItensMovimento(c["itens"]), Dec(c["parcelaLiquidado"]), Dec(c["parcelaItemFinanceiro"]),
            Dec(c["parcelaItemFinanceiroConvertido"]), Dec(c["documentoLiquidado"]));

        r.ParcelaValorLiquidado.Should().Be(Dec(c["novoParcelaLiquidado"]), caso);
        r.ParcelaItemFinanceiro.Should().Be(Dec(c["novoItemFinanceiro"]), caso);
        r.ParcelaItemFinanceiroConvertido.Should().Be(Dec(c["novoItemFinanceiroConvertido"]), caso);
        r.DocumentoValorLiquidado.Should().Be(Dec(c["novoDocumentoLiquidado"]), caso);
    }

    public static IEnumerable<object[]> G23() => Casos("CALC-E4-23-conversao-movto.csv");

    [Theory]
    [MemberData(nameof(G23))]
    public void CALC_E4_23_ConversaoMovimento(string caso, Caso c)
    {
        var r = Bool(c["devolucao"])
            ? CalculoDocumentoFinanceiro.ConverterDevolucao(Bool(c["mesmoIndice"]), Dec(c["valor"]),
                Dec(c["valorConvertidoIndice"]), Dec(c["parcelaValor"]), Dec(c["parcelaConvertido"]))
            : CalculoDocumentoFinanceiro.ConverterLiquidacao(Bool(c["mesmoIndice"]), Dec(c["valor"]), Dec(c["total"]),
                Dec(c["valorConvertidoIndice"]), Dec(c["totalConvertidoIndice"]), Dec(c["parcelaValor"]), Dec(c["parcelaConvertido"]));

        r.Valor.Should().Be(Dec(c["novoValor"]), caso);
        r.ValorMovimento.Should().Be(Dec(c["valorMovimento"]), caso);
        r.ValorConvertido.Should().Be(Dec(c["valorConvertido"]), caso);
        r.ValorMovimentoConvertido.Should().Be(Dec(c["valorMovimentoConvertido"]), caso);
        r.VariacaoCambial.Should().Be(Dec(c["variacaoCambial"]), caso);
    }

    public static IEnumerable<object[]> G24() => Casos("CALC-E4-24-contrapartida.csv");

    [Theory]
    [MemberData(nameof(G24))]
    public void CALC_E4_24_ContraPartida(string caso, Caso c)
        => CalculoDocumentoFinanceiro.ValorContraPartidaRateio(Dec(c["valorParcelado"]), Dec(c["contraPartida"]), Dec(c["totalLiquidacao"]))
            .Should().Be(Dec(c["esperado"]), caso);

    public static IEnumerable<object[]> G25() => Casos("CALC-E4-25-dias-atraso.csv");

    [Theory]
    [MemberData(nameof(G25))]
    public void CALC_E4_25_DiasAtraso(string caso, Caso c)
        => CalculoDocumentoFinanceiro.DiasAtraso(Data(c["dataMovimento"]), Data(c["vencimento"]))
            .Should().Be(int.Parse(c["esperado"]), caso);
}
