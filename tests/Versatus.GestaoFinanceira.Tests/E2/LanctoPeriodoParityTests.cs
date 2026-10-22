using FluentAssertions;
using Versatus.GestaoFinanceira.Domain.Dominio;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;
using static Versatus.GestaoFinanceira.Tests.E2.GoldenE2;

namespace Versatus.GestaoFinanceira.Tests.E2;

/// <summary>
/// E2-T08 — paridade dos valores dos lançamentos do período com o legado (CALC-E2-08 —
/// DominioPeriodo.CarregarListaLancamentos + DominioPeriodoLacto.Assimilar). Os handlers do E2-T05 usam a mesma
/// <see cref="LanctoPeriodoCalculadora"/>.
/// </summary>
public class LanctoPeriodoParityTests
{
    public static IEnumerable<object[]> GoldenLancamentos() =>
        Ler("CALC-E2-08-lancamentos.csv").Select(c => new object[]
            { c["caso"], c["status"], Dec(c["valor"]), Dec(c["saldoDinheiroOrigem"]), c["formas"], c["lancamentos"] });

    [Theory]
    [MemberData(nameof(GoldenLancamentos))]
    public void CALC_E2_08_Lancamentos(string caso, string status, decimal valor, decimal saldoDinheiro, string formas, string lancamentos)
    {
        var formasFechamento = Lista(formas).Select(f => new FormaFechamentoPeriodo
        {
            TipoFormaPagto = Forma(f[0]),
            ValorCalculado = Dec(f[1]),
            ValorConferencia = Dec(f[2]),
        }).ToList();

        var resultado = LanctoPeriodoCalculadora.Calcular((StatusDominioFinanceiro)int.Parse(status), valor, saldoDinheiro, formasFechamento);

        var esperado = Lista(lancamentos).Select(l => (Forma(l[0]), Dec(l[1]), Dec(l[2]), l[3]));
        resultado.Select(r => (r.Forma, r.Valor, r.ValorInformado, r.Caixa switch
        {
            CaixaLanctoPeriodo.Origem => "origem",
            CaixaLanctoPeriodo.Destino => "destino",
            _ => "-",
        })).Should().Equal(esperado, caso);
    }
}
