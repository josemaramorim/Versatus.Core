using FluentAssertions;
using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.SharedKernel.Enums;
using static Versatus.GestaoFinanceira.Tests.E4.Parity.GoldenE4;

namespace Versatus.GestaoFinanceira.Tests.E4.Parity;

/// <summary>
/// E4-T06 — paridade dos cálculos de item financeiro do documento com o legado (igualdade exata de
/// decimal): CALC-E4-10 (base do item), CALC-E4-11 (total da parcela), CALC-E4-22 (totais do movimento).
/// </summary>
public class ItemFinanceiroParityTests
{
    public static IEnumerable<object[]> G10() => Casos("CALC-E4-10-base-item.csv");

    [Theory]
    [MemberData(nameof(G10))]
    public void CALC_E4_10_ValorBaseItem(string caso, Caso c)
    {
        var aplicacao = Bool(c["aplicacaoValorParcelado"]) ? ItemFinanceiroAplicacao.ValorParcelado : ItemFinanceiroAplicacao.ValorCalculado;
        var calculo = Bool(c["somarOuSubtrair"]) ? CalculoItemFinanceiro.Somar : CalculoItemFinanceiro.PercentualSomar;
        Func<decimal> calcular = () => CalculadoraItemFinanceiro.ValorBaseItemFinanceiro(Dec(c["valorBase"]), Dec(c["pendente"]),
            Dec(c["valorParcela"]), aplicacao, calculo);

        if (c["esperado"] == "ERRO:Overflow")
        {
            // Legado: Infinity → Convert.ToDecimal estoura; aqui a divisão decimal por zero lança.
            calcular.Should().Throw<ArithmeticException>(caso);
            return;
        }

        calcular().Should().Be(Dec(c["esperado"]), caso);
    }

    public static IEnumerable<object[]> G11() => Casos("CALC-E4-11-total-itens-parcela.csv");

    [Theory]
    [MemberData(nameof(G11))]
    public void CALC_E4_11_TotalItensParcela(string caso, Caso c)
    {
        var itens = c["itens"] == ""
            ? new List<CalculadoraItemFinanceiro.ItemParcela>()
            : c["itens"].Split('|').Select(i => i.Split(':'))
                .Select(f => new CalculadoraItemFinanceiro.ItemParcela(f[1] == "1", (_, _, _, _) => Dec(f[0])))
                .ToList();

        var (total, dias) = CalculadoraItemFinanceiro.TotalItemFinanceiroParcela(itens, Data(c["vencimento"]), Data(c["dataBase"]));

        total.Should().Be(Dec(c["esperado"]), caso);
        if (c["dias"] != "")
            dias.Should().Be(int.Parse(c["dias"]), caso);
    }

    [Fact]
    public void CALC_E4_11_PassaAcumuladosAoItem()
    {
        // O legado chama SetBaseCalculoItemFinanceiro(index, base, |acréscimo|, |desconto|) antes de cada
        // item: o 2º item enxerga o acréscimo já arredondado do 1º, e o índice só conta itens aplicados.
        var chamadas = new List<(int Index, int Dias, decimal Acrescimo, decimal Desconto)>();
        var itens = new List<CalculadoraItemFinanceiro.ItemParcela>
        {
            new(true, (i, d, a, s) => { chamadas.Add((i, d, a, s)); return 10.555m; }),
            new(false, (i, d, a, s) => { chamadas.Add((i, d, a, s)); return 99m; }),
            new(true, (i, d, a, s) => { chamadas.Add((i, d, a, s)); return -2.004m; }),
        };

        var (total, _) = CalculadoraItemFinanceiro.TotalItemFinanceiroParcela(itens, new DateTime(2026, 9, 10), new DateTime(2026, 9, 1));

        chamadas.Should().Equal((0, 9, 0m, 0m), (1, 9, 10.56m, 0m));
        total.Should().Be(8.56m);
    }

    public static IEnumerable<object[]> G22() => Casos("CALC-E4-22-totais-itens-movto.csv");

    [Theory]
    [MemberData(nameof(G22))]
    public void CALC_E4_22_TotaisItensMovimento(string caso, Caso c)
    {
        var itens = ItensMovimento(c["itens"]);

        CalculadoraItemFinanceiro.TotalItemFinanceiroMovimento(itens, false).Should().Be(Dec(c["totalSemConversao"]), caso);
        CalculadoraItemFinanceiro.TotalItemFinanceiroMovimento(itens, true).Should().Be(Dec(c["totalConvertido"]), caso);
        CalculadoraItemFinanceiro.TotalListaMovimento(itens).Should().Be(Dec(c["listaTotal"]), caso);
        CalculadoraItemFinanceiro.TotalItensFinanceirosComissao(itens).Should().Be(Dec(c["totalComissao"]), caso);
    }
}
