using FluentAssertions;
using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.SharedKernel.Enums;
using static Versatus.GestaoFinanceira.Tests.E4.Parity.GoldenE4;

namespace Versatus.GestaoFinanceira.Tests.E4.Parity;

/// <summary>
/// E4-T06 — paridade dos cálculos do documento com o legado (igualdade exata de decimal, sem tolerância):
/// CALC-E4-01..09. Divergência = bug do código novo, nunca do golden.
/// </summary>
public class DocumentoCalculoParityTests
{
    public static IEnumerable<object[]> G01() => Casos("CALC-E4-01-valor-parcelado.csv");

    [Theory]
    [MemberData(nameof(G01))]
    public void CALC_E4_01_ValorParcelado(string caso, Caso c)
        => CalculoDocumentoFinanceiro.ValorParcelado(Dec(c["valor"]), Lista(c["tributos"]))
            .Should().Be(Dec(c["esperado"]), caso);

    public static IEnumerable<object[]> G02() => Casos("CALC-E4-02-13-valor-pendente.csv");

    [Theory]
    [MemberData(nameof(G02))]
    public void CALC_E4_02_13_ValorPendente(string caso, Caso c)
        => CalculoDocumentoFinanceiro.ValorPendente(Dec(c["valor"]), Dec(c["liquidado"]), Dec(c["cancelado"]), Dec(c["revertido"]))
            .Should().Be(Dec(c["esperado"]), caso);

    public static IEnumerable<object[]> G03() => Casos("CALC-E4-03-16-situacao.csv");

    [Theory]
    [MemberData(nameof(G03))]
    public void CALC_E4_03_16_Situacao(string caso, Caso c)
        => ((int)CalculoDocumentoFinanceiro.Situacao((SituacaoDocumento)int.Parse(c["situacao"]), Dec(c["valorComparado"]),
                Dec(c["liquidado"]), Dec(c["cancelado"]), Dec(c["revertido"])))
            .Should().Be(int.Parse(c["esperado"]), caso);

    public static IEnumerable<object[]> G04() => Casos("CALC-E4-04-tributo.csv");

    [Theory]
    [MemberData(nameof(G04))]
    public void CALC_E4_04_Tributo(string caso, Caso c)
    {
        decimal baseCalculo = Dec(c["base"]);
        decimal informado = Dec(c["informado"]);

        if (c["valor"] == "ERRO:ValorForaFaixa")
        {
            CalculoDocumentoFinanceiro.PercentualTributoNaFaixa(informado).Should().BeFalse(caso);
            return;
        }

        decimal valor, percentual;
        if (c["modo"] == "percentual")
        {
            CalculoDocumentoFinanceiro.PercentualTributoNaFaixa(informado).Should().BeTrue(caso);
            percentual = informado;
            valor = CalculoDocumentoFinanceiro.ValorTributo(baseCalculo, percentual);
        }
        else
        {
            valor = informado;
            percentual = CalculoDocumentoFinanceiro.PercentualTributo(baseCalculo, valor, Dec(c["percentualAnterior"]));
        }

        valor.Should().Be(Dec(c["valor"]), caso);
        percentual.Should().Be(Dec(c["percentual"]), caso);
    }

    public static IEnumerable<object[]> G05() => Casos("CALC-E4-05-percentual-rateio.csv");

    [Theory]
    [MemberData(nameof(G05))]
    public void CALC_E4_05_PercentualRateioParcela(string caso, Caso c)
        => CalculoDocumentoFinanceiro.PercentualRateioParcela(int.Parse(c["quantidade"]), Dec(c["valorParcela"]), Dec(c["valorDocumento"]))
            .Should().Be(Dec(c["esperado"]), caso);

    public static IEnumerable<object[]> G06() => Casos("CALC-E4-06-valor-digitado-rateio.csv");

    [Theory]
    [MemberData(nameof(G06))]
    public void CALC_E4_06_ValorDigitadoRateio(string caso, Caso c)
    {
        var percentuais = Lista(c["percentuais"]);
        var valores = Lista(c["valores"]);
        var devedora = Lista(c["devedora"]);
        var classes = percentuais.Select((p, i) => new CalculoDocumentoFinanceiro.ItemRateioClasse(p, valores[i], devedora[i] == 1));

        CalculoDocumentoFinanceiro.ValorDigitadoRateioClasses(classes, Bool(c["validarValor"]),
                Bool(c["pagar"]) ? PagarReceberTipo.Pagar : PagarReceberTipo.Receber)
            .Should().Be(Dec(c["esperado"]), caso);
    }

    public static IEnumerable<object[]> G07() => Casos("CALC-E4-07-valor-rateio.csv");

    [Theory]
    [MemberData(nameof(G07))]
    public void CALC_E4_07_ValorRateio(string caso, Caso c)
        => CalculoDocumentoFinanceiro.ValorRateio(Bool(c["cancela"]), Dec(c["valorRateioCancelado"]),
                Bool(c["classe"]) ? TipoRateioItem.Classe : TipoRateioItem.CentroCusto, Dec(c["valor"]), Dec(c["valorParcelado"]))
            .Should().Be(Dec(c["esperado"]), caso);

    public static IEnumerable<object[]> G08() => Casos("CALC-E4-08-parcelas-cartao.csv");

    [Theory]
    [MemberData(nameof(G08))]
    public void CALC_E4_08_ParcelasCartao(string caso, Caso c)
    {
        var parcelas = CalculoDocumentoFinanceiro.ParcelasCartao(Dec(c["valor"]), int.Parse(c["parcelas"]),
            Data(c["dataMovimento"]), int.Parse(c["diaLancamento"]), Bool(c["diasUteis"]), DiaUtil);

        string.Join("|", parcelas.Select(p => p.Vencimento.ToString("yyyy-MM-dd"))).Should().Be(c["vencimentos"], caso);
        parcelas.Select(p => p.Valor).Should().Equal(Lista(c["valores"]), caso);
        CalculoDocumentoFinanceiro.TaxaCartao(Dec(c["percentualTaxa"])).Should().Be(Dec(c["taxa"]), caso);
    }

    public static IEnumerable<object[]> G09() => Casos("CALC-E4-09-cancelamento.csv");

    [Theory]
    [MemberData(nameof(G09))]
    public void CALC_E4_09_Cancelamento(string caso, Caso c)
    {
        var marcadas = c["parcelas"].Split('|').Select(p => p.Split(':'))
            .Where(f => f[4] == "1")
            .Select(f => new CalculoDocumentoFinanceiro.ParcelaCancelamento(Dec(f[0]), Dec(f[1]), Dec(f[2]), Dec(f[3])));

        var r = CalculoDocumentoFinanceiro.Cancelamento(marcadas, Dec(c["docCancelado"]));

        r.Parcelas.Select(p => p.ValorCancelado).Should().Equal(Lista(c["canceladoParcelas"]), caso);
        string.Join("|", r.Parcelas.Select(p => (int)p.Situacao)).Should().Be(c["situacaoParcelas"], caso);
        r.TotalCancelado.Should().Be(Dec(c["totalCancelado"]), caso);
        r.ValorCanceladoDocumento.Should().Be(Dec(c["docCanceladoNovo"]), caso);
        ((int)CalculoDocumentoFinanceiro.SituacaoAposCancelamento((SituacaoDocumento)int.Parse(c["docSituacao"]), Dec(c["pendenteTransicao"])))
            .Should().Be(int.Parse(c["docSituacaoNova"]), caso);
    }
}
