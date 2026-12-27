using Versatus.GestaoFinanceira.Domain.Movimentos.Formas;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;
using static Versatus.GestaoFinanceira.Tests.E5.Parity.GoldenE5;

namespace Versatus.GestaoFinanceira.Tests.E5.Parity;

/// <summary>
/// Paridade dos cálculos das formas implementados na E5-T04c (FormaPagamentoMovCalculo) — CALC-E5-09..11 — contra
/// os golden gerados executando o legado (GeradorGoldenE5.cs). Igualdade exata de decimal.
/// </summary>
public class FormaPagamentoParityTests
{
    public static IEnumerable<object[]> Casos09 => Casos("CALC-E5-09-valor-troco.csv");

    [Theory]
    [MemberData(nameof(Casos09))]
    public void CALC_E5_09_ValorDoTroco(CasoE5 c)
    {
        decimal? totalFormas = Bool(c["controladorLiquidacao"]) ? Dec(c["totalFormas"]) : null;

        Assert.Equal(Dec(c["esperado"]),
            FormaPagamentoMovCalculo.CalcularValorTroco(totalFormas, Dec(c["totalLiquidacao"]), Dec(c["totalTroco"])));
    }

    public static IEnumerable<object[]> Casos10 => Casos("CALC-E5-10-disponivel-abatimento.csv");

    [Theory]
    [MemberData(nameof(Casos10))]
    public void CALC_E5_10_DisponivelDoAbatimento(CasoE5 c)
    {
        // Sem documento o serviço define 0 antes da fórmula (FormaPagamentoMovService.DefinirDocumentoAbatimentoAsync).
        var obtido = Bool(c["temDocumento"])
            ? FormaPagamentoMovCalculo.DisponivelAbatimento(Dec(c["valor"]), Dec(c["liquidado"]), Dec(c["cancelado"]))
            : 0m;

        Assert.Equal(Dec(c["esperado"]), obtido);
    }

    public static IEnumerable<object[]> Casos11 => Casos("CALC-E5-11-limite-disponivel.csv");

    [Theory]
    [MemberData(nameof(Casos11))]
    public void CALC_E5_11_LimiteAoDisponivel(CasoE5 c)
    {
        FormaMovInfo info = Bool(c["credito"])
            ? new FormaMovInfoCredito { TipoEntrada = Enum.Parse<ModoEntrada>(c["tipoEntrada"]) }
            : new FormaMovInfoDinheiro();
        info.ValorDisponivel = Dec(c["disponivel"]);
        info.LimitarValorDisponivel = Bool(c["limitar"]);

        Assert.Equal(Dec(c["esperado"]), FormaPagamentoMovCalculo.DefinirValor(info, Dec(c["valor"])));
    }
}
