using System.Globalization;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;
using static Versatus.GestaoFinanceira.Tests.E5.Parity.GoldenE5;

namespace Versatus.GestaoFinanceira.Tests.E5.Parity;

/// <summary>
/// Paridade da aplicação do item financeiro na liquidação e da contrapartida do rateio
/// (AplicacaoItemFinanceiroCalculo) — CALC-E5-12..18 e CALC-E5-23 — contra os golden gerados executando o
/// legado (GeradorGoldenE5Item.cs). Igualdade exata de decimal; cada caso repete a mesma sequência de
/// chamadas do gerador.
/// </summary>
public class AplicacaoItemFinanceiroParityTests
{
    // Item: "calculo,aplicacaoCadastro,aplicar,aplicacao,dias,percentual,composto,consideraDias,natureza,comissao"
    private static ItemFinanceiroCalculoCadastro Cadastro(string[] f) =>
        new(1, Enum.Parse<CalculoItemFinanceiro>(f[0]), Enum.Parse<ItemFinanceiroAplicacao>(f[1]), Bool(f[6]), Bool(f[7]),
            Enum.Parse<NaturezaTipo>(f[8]), Bool(f[9]), null);

    private static AplicacaoItemFinanceiro Item(string spec)
    {
        var f = spec.Split(',');
        return new AplicacaoItemFinanceiro(Cadastro(f), Enum.Parse<ItemFinanceiroAplicar>(f[2]),
            Enum.Parse<ItemFinanceiroAplicacao>(f[3]), int.Parse(f[4]), Dec(f[5]), Bool(f[9]));
    }

    private static string Lista(IEnumerable<decimal> valores) =>
        string.Join("|", valores.Select(v => v.ToString(CultureInfo.InvariantCulture)));

    private static string Normalizar(string esperado) =>
        string.Join("|", esperado.Split('|', StringSplitOptions.RemoveEmptyEntries).Select(v => Dec(v).ToString(CultureInfo.InvariantCulture)));

    public static IEnumerable<object[]> Casos12 => Casos("CALC-E5-12-valor-base.csv");

    [Theory]
    [MemberData(nameof(Casos12))]
    public void CALC_E5_12_ValorBase(CasoE5 c)
    {
        var lista = new AplicacaoItemFinanceiroLista(new LiquidacaoItemContexto
        {
            Valor = Dec(c["valorParcela"]),
            ValorParceladoOriginalDocumento = Dec(c["valorParceladoOriginal"]),
        });
        var aif = lista.Adicionar(Item(c["calculo"] + "," + c["aplicacaoCadastro"] + ",NaoAplicar,ValorCalculado,0,1,false,false,Credora,false"), false);

        // index 0: SetBaseCalculoItemFinanceiro devolve só o valor base (sem acumular acréscimo/desconto).
        aif.SetBaseCalculoItemFinanceiro(0, Dec(c["valorParcela"]), 0, 0);

        Assert.Equal(Dec(c["esperado"]), aif.ValorBaseCalculoItem);
    }

    public static IEnumerable<object[]> Casos13 => Casos("CALC-E5-13-calculo-item.csv");

    [Theory]
    [MemberData(nameof(Casos13))]
    public void CALC_E5_13_CalculoDoItem(CasoE5 c)
    {
        var lista = new AplicacaoItemFinanceiroLista(new LiquidacaoItemContexto { DataVencimento = Data(c["vencimento"]) });
        var aif = lista.Adicionar(Item(c["item"]), false);
        aif.ValorBaseCalculoItem = Dec(c["base"]);
        if (c["valorDigitado"] != "")
            aif.ValorItem = Dec(c["valorDigitado"]);

        var aplica = aif.AplicarItemFinanceiro(Data(c["vencimento"]), Data(c["dataLiquidacao"]));
        aif.CalcularItemFinanceiro(Data(c["dataLiquidacao"]));
        if (c["base2"] != "")
        {
            aif.ValorBaseCalculoItem = Dec(c["base2"]);
            aif.CalcularItemFinanceiro(Data(c["dataLiquidacao"]));
        }

        Assert.Equal(Bool(c["esperadoAplica"]), aplica);
        Assert.Equal(Dec(c["esperadoValorItemCalculo"]), aif.ValorItemCalculo);
        Assert.Equal(Dec(c["esperadoValorItem"]), aif.ValorItem);
        Assert.Equal(Dec(c["esperadoPercentual"]), aif.Valor);
    }

    public static IEnumerable<object[]> Casos14 => Casos("CALC-E5-14-valor-item.csv");

    [Theory]
    [MemberData(nameof(Casos14))]
    public void CALC_E5_14_ValorItemDigitado(CasoE5 c)
    {
        var data = Data("2026-01-10");
        var lista = new AplicacaoItemFinanceiroLista(new LiquidacaoItemContexto { DataVencimento = data, DataOperacao = data });
        var aif = lista.Adicionar(Item(c["item"]), false);
        aif.ValorBaseCalculoItem = Dec(c["base"]);
        _ = aif.ValorItemCalculo; // calcula e guarda o original, como no gerador
        aif.ValorItem = Dec(c["valorSet"]);
        if (c["novoPercentual"] != "")
            aif.Valor = Dec(c["novoPercentual"]);

        Assert.Equal(Dec(c["esperadoValorItemCalculo"]), aif.ValorItemCalculo);
        Assert.Equal(Dec(c["esperadoValorItem"]), aif.ValorItem);
        Assert.Equal(Dec(c["esperadoPercentual"]), aif.Valor);
        Assert.Equal(Dec(c["esperadoOriginal"]), aif.ValorItemCalculoOriginal);
    }

    public static IEnumerable<object[]> Casos15 => Casos("CALC-E5-15-16-totais-lista.csv");

    [Theory]
    [MemberData(nameof(Casos15))]
    public void CALC_E5_15_16_TotaisDaLista(CasoE5 c)
    {
        var lista = new AplicacaoItemFinanceiroLista(new LiquidacaoItemContexto
        {
            Valor = Dec(c["valorParcela"]),
            ValorParceladoOriginalDocumento = Dec(c["valorParceladoOriginal"]),
            DataVencimento = Data(c["vencimento"]),
            DataBaseCalculo = c["dataBase"] == "" ? DateTime.MinValue : Data(c["dataBase"]),
            DataOperacao = c["dataOperacao"] == "" ? null : Data(c["dataOperacao"]),
            DataSistema = Data(c["dataSistema"]),
        });
        if (c["itens"] != "")
            foreach (var spec in c["itens"].Split('|'))
                lista.Adicionar(Item(spec), false);

        Assert.Equal(Dec(c["esperadoTotalAcrescimo"]), lista.TotalAcrescimo);
        Assert.Equal(Dec(c["esperadoTotalDesconto"]), lista.TotalDesconto);
        Assert.Equal(Normalizar(c["esperadoValoresCalculo"]), Lista(lista.Itens.Select(i => i.ValorItemCalculo)));
        Assert.Equal(Dec(c["esperadoTotalItens"]), lista.TotalItensFinanceiros);
    }

    public static IEnumerable<object[]> Casos17 => Casos("CALC-E5-17-aplicar-valor-item.csv");

    [Theory]
    [MemberData(nameof(Casos17))]
    public void CALC_E5_17_DistribuicaoDoNovoTotal(CasoE5 c)
    {
        var cadastro = Cadastro((c["calculo"] + ",ValorCalculado,NaoAplicar,ValorCalculado,0,1,false,false,Credora,false").Split(','));
        var geral = new AplicacaoItemFinanceiroGeral(cadastro);
        foreach (var parcela in c["parcelas"].Split('|'))
        {
            var pv = parcela.Split(':');
            var lista = new AplicacaoItemFinanceiroLista(new LiquidacaoItemContexto
            {
                Valor = Dec(pv[0]),
                ValorTotalBruto = Dec(c["valorTotalBruto"]),
                DataVencimento = Data("2026-01-10"),
            });
            var aif = lista.Adicionar(new AplicacaoItemFinanceiro(cadastro, ItemFinanceiroAplicar.NaoAplicar,
                ItemFinanceiroAplicacao.ValorCalculado, 0, 1, false), false);
            aif.ValorItem = Dec(pv[1]);
            geral.AdicionarItemFinanceiro(aif);
        }

        geral.Valor = Dec(c["novoValor"]);

        Assert.Equal(Normalizar(c["esperadoValores"]), Lista(geral.Itens.Select(i => i.ValorItem)));
        Assert.Equal(Normalizar(c["esperadoValoresCalculo"]), Lista(geral.Itens.Select(i => i.ValorItemCalculo)));
        Assert.Equal(Dec(c["esperadoTotal"]), geral.Valor);
    }

    public static IEnumerable<object[]> Casos18 => Casos("CALC-E5-18-total-comissao.csv");

    [Theory]
    [MemberData(nameof(Casos18))]
    public void CALC_E5_18_TotalDosItensComComissao(CasoE5 c)
    {
        var gerais = new List<AplicacaoItemFinanceiroGeral>();
        foreach (var it in c["itens"].Split('|'))
        {
            var f = it.Split(':');
            var cadastro = Cadastro((f[1] + ",ValorCalculado,NaoAplicar,ValorCalculado,0,1,false,false,Credora," + f[0]).Split(','));
            var geral = new AplicacaoItemFinanceiroGeral(cadastro);
            foreach (var v in f[2].Split('+'))
            {
                var lista = new AplicacaoItemFinanceiroLista(new LiquidacaoItemContexto());
                var aif = lista.Adicionar(new AplicacaoItemFinanceiro(cadastro, ItemFinanceiroAplicar.NaoAplicar,
                    ItemFinanceiroAplicacao.ValorCalculado, 0, 1, Bool(f[0])), false);
                aif.ValorItem = Dec(v);
                geral.AdicionarItemFinanceiro(aif);
            }
            gerais.Add(geral);
        }

        Assert.Equal(Dec(c["esperado"]), AplicacaoItemFinanceiroCalculo.TotalItensFinanceirosComissao(gerais));
    }

    public static IEnumerable<object[]> Casos23 => Casos("CALC-E5-23-contrapartida-rateio.csv");

    [Theory]
    [MemberData(nameof(Casos23))]
    public void CALC_E5_23_ContraPartidaDoRateio(CasoE5 c)
    {
        var valorForma = Dec(c["valorForma"]);
        var percentual = AplicacaoItemFinanceiroCalculo.PercentualFormaPagamento(valorForma, Dec(c["valorTotal"]));

        Assert.Equal(double.Parse(c["esperadoPercentual"], CultureInfo.InvariantCulture), percentual);
        Assert.Equal(Dec(c["esperadoPercentualItem"]), AplicacaoItemFinanceiroCalculo.PercentualItemRateio(percentual));
        Assert.Equal(Normalizar(c["esperadoValores"]),
            Lista(c["parcelas"].Split('|').Select(p => AplicacaoItemFinanceiroCalculo.ValorContraPartidaParcela(Dec(p), valorForma, percentual))));
        Assert.Equal(Enum.Parse<NaturezaTipo>(c["esperadoNatureza"]),
            AplicacaoItemFinanceiroCalculo.NaturezaContraPartida(Enum.Parse<PagarReceberTipo>(c["pagarReceber"])));
        Assert.Equal(c["esperadoHistorico"], AplicacaoItemFinanceiroCalculo.HistoricoContraPartida(int.Parse(c["idLiquidacao"])));
    }
}
