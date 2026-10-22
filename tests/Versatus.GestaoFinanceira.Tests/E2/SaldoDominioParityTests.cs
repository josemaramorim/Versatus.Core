using FluentAssertions;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;
using static Versatus.GestaoFinanceira.Tests.E2.GoldenE2;

namespace Versatus.GestaoFinanceira.Tests.E2;

/// <summary>
/// E2-T08 — paridade do saldo do domínio com o legado (igualdade exata de decimal):
/// CALC-E2-05 (lançamento do período), CALC-E2-06 (forma de pagamento do período), CALC-E2-07 (recálculo).
/// </summary>
public class SaldoDominioParityTests
{
    // Coluna do legado (propriedade de FINDOMINIO) → enum do código novo.
    private static string Coluna(SaldoDominioColuna? coluna) => coluna switch
    {
        SaldoDominioColuna.Dinheiro => "SaldoDinheiro",
        SaldoDominioColuna.ChequeRecebido => "SaldoChequeRecebido",
        SaldoDominioColuna.Cartao => "SaldoCartao",
        _ => "",
    };

    // "idPeriodo:idDominio:idPeriodoAtual(- = null):padrao(0/1)" ou "-".
    private static PeriodoSaldoInfo? Periodo(string texto)
    {
        if (texto == "-")
            return null;
        var p = texto.Split(':');
        return new PeriodoSaldoInfo(int.Parse(p[0]), int.Parse(p[1]), p[2] == "-" ? null : int.Parse(p[2]), p[3] == "1");
    }

    public static IEnumerable<object[]> GoldenLancto() =>
        Ler("CALC-E2-05-saldo-lancto.csv").Select(c => new object[]
            { c["caso"], c["tipoLancto"], c["forma"], Dec(c["valor"]), c["status"], c["origem"], c["destino"], c["somar"] == "1", c["ajustes"] });

    [Theory]
    [MemberData(nameof(GoldenLancto))]
    public void CALC_E2_05_SaldoLancto(string caso, string tipoLancto, string forma, decimal valor, string status, string origem, string destino,
        bool somar, string ajustes)
    {
        var resultado = SaldoDominioCalculadora.CalcularLancto((LanctoDominioPeriodoTipo)int.Parse(tipoLancto), Forma(forma), valor,
            (StatusDominioFinanceiro)int.Parse(status), Periodo(origem), Periodo(destino), somar);

        var esperado = Lista(ajustes).Select(a => (int.Parse(a[0]), Dec(a[1]), a[2]));
        resultado.Select(a => (a.IdDominio, a.Valor, Coluna(a.Coluna))).Should().Equal(esperado, caso);
    }

    public static IEnumerable<object[]> GoldenForma() =>
        Ler("CALC-E2-06-saldo-forma.csv").Select(c => new object[]
        {
            c["caso"], c["forma"], Dec(c["credito"]), Dec(c["debito"]), c["periodoAtual"] == "1", c["padrao"] == "1", c["somar"] == "1",
            Dec(c["valor"]), c["coluna"],
        });

    [Theory]
    [MemberData(nameof(GoldenForma))]
    public void CALC_E2_06_SaldoForma(string caso, string forma, decimal credito, decimal debito, bool periodoAtual, bool padrao, bool somar,
        decimal valor, string coluna)
    {
        var periodo = new PeriodoSaldoInfo(1, 1, periodoAtual ? 1 : 2, padrao);

        var ajuste = SaldoDominioCalculadora.CalcularFormaPagto(Forma(forma), credito, debito, periodo, somar);

        (ajuste.Valor, Coluna(ajuste.Coluna)).Should().Be((valor, coluna), caso);
    }

    public static IEnumerable<object[]> GoldenRecalculo() =>
        Ler("CALC-E2-07-recalculo.csv").Select(c => new object[] { c["caso"], int.Parse(c["padrao"]), c["linhas"], c["saldos"] });

    [Theory]
    [MemberData(nameof(GoldenRecalculo))]
    public void CALC_E2_07_Recalculo(string caso, int padrao, string linhas, string saldos)
    {
        var resultado = SaldoDominioCalculadora.Recalcular(
            Lista(linhas).Select(l => new LinhaRecalculoSaldo(int.Parse(l[0]), Forma(l[1]), Dec(l[2]))), padrao);

        var esperado = Lista(saldos).Select(s => (int.Parse(s[0]), Dec(s[1]), Dec(s[2]), Dec(s[3]), Dec(s[4])));
        resultado.OrderBy(kv => kv.Key)
            .Select(kv => (kv.Key, kv.Value.Saldo, kv.Value.SaldoDinheiro, kv.Value.SaldoChequeRecebido, kv.Value.SaldoCartao))
            .Should().Equal(esperado, caso);
    }
}
