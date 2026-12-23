using FluentAssertions;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.Dominio;
using static Versatus.GestaoFinanceira.Tests.E2.GoldenE2;

namespace Versatus.GestaoFinanceira.Tests.E2;

/// <summary>
/// E2-T08 — paridade do fechamento com o legado (igualdade exata de decimal, sem tolerância):
/// CALC-E2-01 (total sem arredondamento — Q1), CALC-E2-02 (resumo da forma), CALC-E2-03 (diferença e
/// situação), CALC-E2-04 (contagem do detalhe). Divergência = bug do código novo, nunca do golden.
/// </summary>
public class FechamentoParityTests
{
    public static IEnumerable<object[]> GoldenTotal() =>
        Ler("CALC-E2-01-total-formas.csv").Select(c => new object[] { c["caso"], c["formas"], Dec(c["totalCalculado"]), Dec(c["totalConferencia"]) });

    [Theory]
    [MemberData(nameof(GoldenTotal))]
    public void CALC_E2_01_TotalFormas(string caso, string formas, decimal totalCalculado, decimal totalConferencia)
    {
        var linhas = Lista(formas).Select(f => new FormaFechamentoPeriodo
        {
            TipoFormaPagto = Forma(f[0]),
            ValorCalculado = Dec(f[1]),
            ValorConferencia = Dec(f[2]),
        });

        FechamentoPeriodoService.CalcularTotal(linhas).Should().Be((totalCalculado, totalConferencia), caso);
    }

    public static IEnumerable<object[]> GoldenResumo() =>
        Ler("CALC-E2-02-resumo-forma.csv").Select(c => new object[]
        {
            c["caso"], c["tipo"], Dec(c["credito"]), Dec(c["debito"]), int.Parse(c["folhasTalao"]), int.Parse(c["quantidade"]),
            Dec(c["valorInformado"]), Dec(c["saldo"]), Dec(c["valorCalculado"]), Dec(c["valorConferencia"]),
        });

    [Theory]
    [MemberData(nameof(GoldenResumo))]
    public void CALC_E2_02_ResumoForma(string caso, string tipo, decimal credito, decimal debito, int folhas, int quantidade, decimal informado,
        decimal saldo, decimal valorCalculado, decimal valorConferencia)
    {
        var forma = FechamentoPeriodoService.CalcularForma(new ResumoFormaPagto(1, "", Forma(tipo), credito, debito), folhas, quantidade, informado);

        (forma.Saldo, forma.ValorCalculado, forma.ValorConferencia).Should().Be((saldo, valorCalculado, valorConferencia), caso);
    }

    public static IEnumerable<object[]> GoldenDiferenca() =>
        Ler("CALC-E2-03-diferenca.csv").Select(c => new object[]
            { c["caso"], Dec(c["valorConferencia"]), Dec(c["valorCalculado"]), Dec(c["diferenca"]), int.Parse(c["situacao"]) });

    [Theory]
    [MemberData(nameof(GoldenDiferenca))]
    public void CALC_E2_03_Diferenca(string caso, decimal conferencia, decimal calculado, decimal diferenca, int situacao)
    {
        var forma = new FormaFechamentoPeriodo { ValorConferencia = conferencia, ValorCalculado = calculado };

        FechamentoPeriodoService.AplicarDiferenca(forma);

        (forma.Diferenca, forma.Situacao).Should().Be((diferenca, situacao), caso);
    }

    public static IEnumerable<object[]> GoldenDetalhe() =>
        Ler("CALC-E2-04-detalhe.csv").Select(c => new object[]
            { c["caso"], int.Parse(c["qtdeInicial"]), Dec(c["valorInicial"]), c["linhas"], int.Parse(c["totalQtde"]), Dec(c["totalValor"]) });

    [Theory]
    [MemberData(nameof(GoldenDetalhe))]
    public void CALC_E2_04_Detalhe(string caso, int qtdeInicial, decimal valorInicial, string linhas, int totalQtde, decimal totalValor)
    {
        var detalhe = Lista(linhas).Select(l => new DetalheFechamento(Forma(l[0]), Dec(l[1]), Dec(l[2])));

        FechamentoPeriodoService.CalcularTotalDetalhe(qtdeInicial, valorInicial, detalhe).Should().Be((totalQtde, totalValor), caso);
    }
}
