using FluentAssertions;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.SharedKernel.Enums;
using static Versatus.GestaoFinanceira.Tests.E4.Parity.GoldenE4;

namespace Versatus.GestaoFinanceira.Tests.E4.Parity;

/// <summary>
/// E4-T07a0 — paridade da geração das parcelas pela condição de pagamento com o legado (igualdade exata de
/// decimal e de data): CALC-E4-26 (CondicaoPagamento.GerarParcela) e CALC-E4-20 (ParcelaBaseLista.RetornarDataVecto).
/// Golden gerados por golden/legado/GeradorGoldenE4Condicao.cs.
/// </summary>
public class CondicaoPagamentoParityTests
{
    public static IEnumerable<object[]> G26() => Casos("CALC-E4-26-gerar-parcela.csv");

    [Theory]
    [MemberData(nameof(G26))]
    public void CALC_E4_26_GerarParcela(string caso, Caso c)
    {
        var acao = () => CondicaoPagamentoCalculo.GerarParcela(Condicao(c), Dec(c["valorBase"]), Data(c["dataBase"]), Feriado);

        var esperado = c["vencimentos"];
        if (esperado.StartsWith("ERRO:", StringComparison.Ordinal))
        {
            acao.Should().Throw<Exception>(caso).Which.GetType().Name.Should().Be(esperado["ERRO:".Length..], caso);
            return;
        }

        var parcelas = acao();
        if (esperado == "NULO")
        {
            parcelas.Should().BeNull(caso);
            return;
        }

        parcelas!.Select(p => p.Vencimento).Should().Equal(Datas(esperado), caso);
        parcelas!.Select(p => p.Valor).Should().Equal(Lista(c["valores"]), caso);
    }

    public static IEnumerable<object[]> G20() => Casos("CALC-E4-20-vencimento-padrao.csv");

    [Theory]
    [MemberData(nameof(G20))]
    public void CALC_E4_20_VencimentoPadrao(string caso, Caso c)
    {
        var condicao = Bool(c["condicaoNula"]) ? null : Condicao(c);
        var dataVecto = c["dataVecto"] == "MIN" ? DateTime.MinValue : Data(c["dataVecto"]);
        var anteriores = c["vencimentosAnteriores"] == "" ? [] : Datas(c["vencimentosAnteriores"]);

        var vencimento = CondicaoPagamentoCalculo.RetornarDataVecto(condicao, int.Parse(c["index"]), dataVecto,
            Data(c["emissao"]), anteriores, Feriado);

        var esperado = c["esperado"] == "MIN" ? DateTime.MinValue : Data(c["esperado"]);
        vencimento.Should().Be(esperado, caso);
    }

    [Fact]
    public void Semanal_sem_dia_da_semana_lanca_em_vez_de_travar()
    {
        // DÚVIDA-E4-12: no legado o laço de RetornarVencimentoSemanal nunca termina.
        var condicao = new CondicaoGeracao(1, CondicaoPagtoTipo.Semanal, VencimentoTipo.Normal, null, null, 0, 0, 0, false, null, null, [], []);

        var acao = () => CondicaoPagamentoCalculo.GerarParcela(condicao, 10m, new DateTime(2026, 9, 1), Feriado);

        acao.Should().Throw<InvalidOperationException>().WithMessage(CondicaoPagamentoCalculo.MsgSemanalSemDia);
    }

    [Fact]
    public void RetornarDataValida_dia_zero_lanca_como_o_legado()
    {
        // Funcoes.RetornarDataValida só corrige dia negativo; dia 0 chega ao new DateTime.
        var acao = () => CondicaoPagamentoCalculo.RetornarDataValida(0, 9, 2026, true, false);

        acao.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ---- Apoio -------------------------------------------------------------------------------------------

    private static CondicaoGeracao Condicao(Caso c)
    {
        var parceladas = c["parceladas"] == "" ? new List<RegraGeracao>()
            : c["parceladas"].Split('|').Select(p => p.Split(':')).Select(x => new RegraGeracao(int.Parse(x[0]), Dec(x[1]))).ToList();
        var faixas = c["faixas"] == "" ? new List<RegraFaixa>()
            : c["faixas"].Split('|').Select(p => p.Split(':')).Select(x => new RegraFaixa(int.Parse(x[0]), int.Parse(x[1]), int.Parse(x[2]))).ToList();

        return new CondicaoGeracao(1, Enumerado<CondicaoPagtoTipo>(c["tipo"]), Enumerado<VencimentoTipo>(c["tipoVencimento"]),
            Enumerado<ParcelamentoTipo>(c["tipoParcelamento"]), Enumerado<DivisaoParcelamentoTipo>(c["divisao"]),
            int.Parse(c["diasParcelamento"]), int.Parse(c["quantidade"]), int.Parse(c["diasMinimo"]), Bool(c["mesComercial"]),
            Enumerado<ParcelamentoArredondamento>(c["arredondamento"]), Enumerado<DiaSemana>(c["diaSemana"]), parceladas, faixas);
    }

    /// <summary>0 no golden = coluna nula no banco (enumerado nulo).</summary>
    private static T? Enumerado<T>(string texto) where T : struct, Enum
        => int.Parse(texto) == 0 ? null : (T)Enum.ToObject(typeof(T), int.Parse(texto));

    private static List<DateTime> Datas(string texto) => [.. texto.Split('|').Select(Data)];
}
