using Versatus.GestaoFinanceira.Domain.ItensFinanceiros;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E5;

/// <summary>
/// Ramos da aplicação do item financeiro (E5-T05b) que os golden não exercitam: conversão de índice,
/// inclusão na lista (Q16, valor de cálculo), remoção e a carga a partir do cadastro.
/// </summary>
public class AplicacaoItemFinanceiroCalculoTests
{
    private static readonly DateTime Venc = new(2026, 1, 10);

    private static ItemFinanceiroCalculoCadastro Cadastro(CalculoItemFinanceiro calculo = CalculoItemFinanceiro.Somar,
        int? indice = null, bool comissao = true) =>
        new(7, calculo, ItemFinanceiroAplicacao.ValorCalculado, false, false, NaturezaTipo.Credora, comissao, indice);

    private static AplicacaoItemFinanceiro Novo(ItemFinanceiroCalculoCadastro cadastro, decimal percentual = 2, bool comissao = true) =>
        new(cadastro, ItemFinanceiroAplicar.NaoAplicar, ItemFinanceiroAplicacao.ValorCalculado, 0, percentual, comissao);

    [Fact]
    public void Indice_diferente_do_padrao_usa_o_conversor()
    {
        var ctx = new LiquidacaoItemContexto
        {
            Valor = 1000, DataVencimento = Venc, IdIndiceEconomicoPadrao = 1,
            ConversorIndice = (valor, idIndice, data) => idIndice == 5 && data == Venc ? valor * 2 : null,
        };
        var aif = new AplicacaoItemFinanceiroLista(ctx).Adicionar(Novo(Cadastro(indice: 5)), false);
        aif.ValorBaseCalculoItem = 1000;

        aif.CalcularItemFinanceiro(Venc);

        Assert.Equal(40m, aif.ValorItemCalculo); // 2% de 1000 = 20, convertido ×2
    }

    [Fact]
    public void Indice_sem_cotacao_zera_o_valor()
    {
        var ctx = new LiquidacaoItemContexto
        {
            DataVencimento = Venc, IdIndiceEconomicoPadrao = 1, ConversorIndice = (_, _, _) => null,
        };
        var aif = new AplicacaoItemFinanceiroLista(ctx).Adicionar(Novo(Cadastro(indice: 5)), false);
        aif.ValorBaseCalculoItem = 1000;

        aif.CalcularItemFinanceiro(Venc);

        Assert.Equal(0m, aif.ValorItemCalculo);
    }

    [Theory]
    [InlineData(1)]      // índice padrão: não converte
    [InlineData(null)]   // sem índice
    public void Indice_padrao_ou_ausente_nao_converte(int? indice)
    {
        var ctx = new LiquidacaoItemContexto { DataVencimento = Venc, IdIndiceEconomicoPadrao = 1 };
        var aif = new AplicacaoItemFinanceiroLista(ctx).Adicionar(Novo(Cadastro(indice: indice)), false);
        aif.ValorBaseCalculoItem = 1000;

        aif.CalcularItemFinanceiro(Venc);

        Assert.Equal(20m, aif.ValorItemCalculo);
    }

    [Fact]
    public void Percentual_nao_converte_mesmo_com_indice()
    {
        var ctx = new LiquidacaoItemContexto { DataVencimento = Venc, IdIndiceEconomicoPadrao = 1 };
        var aif = new AplicacaoItemFinanceiroLista(ctx).Adicionar(Novo(Cadastro(CalculoItemFinanceiro.PercentualSomar, indice: 5)), false);
        aif.ValorBaseCalculoItem = 1000;

        aif.CalcularItemFinanceiro(Venc);

        Assert.Equal(20m, aif.ValorItemCalculo);
    }

    [Fact]
    public void Indice_diferente_sem_conversor_e_erro_de_programacao()
    {
        var ctx = new LiquidacaoItemContexto { DataVencimento = Venc, IdIndiceEconomicoPadrao = 1 };
        var aif = new AplicacaoItemFinanceiroLista(ctx).Adicionar(Novo(Cadastro(indice: 5)), false);
        aif.ValorBaseCalculoItem = 1000;

        Assert.Throws<InvalidOperationException>(() => aif.CalcularItemFinanceiro(Venc));
    }

    [Fact]
    public void Q16_documento_a_pagar_desliga_a_comissao()
    {
        var lista = new AplicacaoItemFinanceiroLista(new LiquidacaoItemContexto());

        var pagar = lista.Adicionar(Novo(Cadastro(), comissao: true), documentoPagar: true);
        var receber = lista.Adicionar(Novo(Cadastro(), comissao: true), documentoPagar: false);

        Assert.False(pagar.AplicarComissao);
        Assert.True(receber.AplicarComissao);
    }

    [Fact]
    public void Adicionar_com_valor_de_calculo_vai_para_o_percentual_ou_para_o_valor()
    {
        var lista = new AplicacaoItemFinanceiroLista(new LiquidacaoItemContexto());

        var percentual = lista.Adicionar(Novo(Cadastro()), false, valorCalculo: 5);
        var valor = lista.Adicionar(Novo(Cadastro(CalculoItemFinanceiro.Subtrair)), false, valorCalculo: 12, setValorItem: true);

        Assert.Equal(5m, percentual.Valor);
        Assert.Equal(-12m, valor.ValorItemCalculo);
        Assert.Equal(0m, valor.Valor);
    }

    [Fact]
    public void Remover_recalcula_os_totais()
    {
        var lista = new AplicacaoItemFinanceiroLista(new LiquidacaoItemContexto
        {
            Valor = 1000, DataVencimento = Venc, DataBaseCalculo = Venc,
        });
        var a = lista.Adicionar(Novo(Cadastro()), false);
        lista.Adicionar(Novo(Cadastro(), percentual: 1), false);
        Assert.Equal(30.2m, lista.TotalAcrescimo); // 20 + 1% de (1000 + 20)

        Assert.True(lista.Remover(a));

        Assert.Equal(10m, lista.TotalAcrescimo);
        Assert.Null(a.LiquidacaoDocumento);
    }

    [Fact]
    public void Valor_negativo_e_recusado_como_no_legado()
    {
        var aif = Novo(Cadastro());

        Assert.Throws<ArgumentOutOfRangeException>(() => aif.Valor = -1);
        Assert.Throws<ArgumentOutOfRangeException>(() => aif.Dias = -1);
    }

    [Fact]
    public void Cadastro_a_partir_da_entidade()
    {
        var entidade = new ItemFinanceiro
        {
            IdItemFinanceiro = 9, IdCalculo = CalculoItemFinanceiro.DividirSubtrair, IdAplicacao = ItemFinanceiroAplicacao.ValorParcelado,
            Composto = true, ConsideraDiasCalculo = true, IdNatureza = NaturezaTipo.Devedora, AplicarComissao = null, IdIndiceEconomico = 3,
        };

        var cadastro = ItemFinanceiroCalculoCadastro.De(entidade);

        Assert.Equal(new ItemFinanceiroCalculoCadastro(9, CalculoItemFinanceiro.DividirSubtrair, ItemFinanceiroAplicacao.ValorParcelado,
            true, true, NaturezaTipo.Devedora, false, 3), cadastro);
        Assert.True(cadastro.Desconto);
    }
}
