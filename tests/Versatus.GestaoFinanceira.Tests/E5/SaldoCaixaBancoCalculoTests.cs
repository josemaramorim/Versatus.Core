using Moq;
using Versatus.Framework.Context;
using Versatus.GestaoFinanceira.Domain.Bancos;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E5;

/// <summary>
/// Motor de saldo do caixa/banco (E5-T05a) além do golden: o fluxo de um movimento pela transação
/// (GetGrupos + AdicionarSaldo/SubtrairSaldo), o estado depois de gravar e o saldo conciliado anterior da conciliação.
/// </summary>
public class SaldoCaixaBancoCalculoTests
{
    private static MovimentoFinanceiro Movimento(decimal valor, NaturezaTipo natureza = NaturezaTipo.Credora, bool conciliado = false) => new()
    {
        IdFilial = 1,
        IdCaixaBanco = 2,
        DataMovimento = new DateTime(2026, 3, 10),
        IdNatureza = natureza,
        Valor = valor,
        Conciliado = conciliado,
        DataConciliacao = conciliado ? new DateTime(2026, 3, 12) : null
    };

    [Fact]
    public void Registrar_MovimentoNovoDeBanco_GeraCaixaSaldoDiarioEContaComOsValores()
    {
        var mov = Movimento(150m, NaturezaTipo.Devedora);
        var controle = ControleSaldoMovimento.Novo();
        SaldoCaixaBancoCalculo.ValidarControleSaldo(mov, controle, persistido: false);

        var acc = new AcumuladorSaldoCaixa();
        acc.Registrar(mov, controle, operacaoBanco: true, cheque: true, lancaConciliado: false, index: 1);

        Assert.Equal(new[] { SaldoCaixaTipo.Caixa, SaldoCaixaTipo.SaldoCaixa, SaldoCaixaTipo.ContaBanco }, acc.Itens.Select(i => i.Item.Tipo));
        Assert.Equal(-150m, acc.Itens[0].Valores[SaldoCaixaBancoCalculo.Saldo]);
        Assert.Equal(150m, acc.Itens[1].Valores[SaldoCaixaBancoCalculo.TotalDebito]);
        Assert.Equal(-150m, acc.Itens[1].Saldos[SaldoCaixaBancoCalculo.SaldoAnterior]);
        Assert.Equal(150m, acc.Itens[2].Valores[SaldoCaixaBancoCalculo.DebitoPendente]);
        Assert.Equal(150m, acc.Itens[2].Valores[SaldoCaixaBancoCalculo.ChequePendente]);
        Assert.Empty(acc.Itens[2].Saldos);
        Assert.Equal(("FINCAIXABANCO", false), (acc.Itens[0].Item.Tabela, acc.Itens[0].Item.TemData));
        Assert.Equal(("FINSALDOCAIXABANCO", true), (acc.Itens[1].Item.Tabela, acc.Itens[1].Item.TemData));
        Assert.Equal(("FINCONTABANCARIA", false), (acc.Itens[2].Item.Tabela, acc.Itens[2].Item.TemData));
    }

    [Fact]
    public void Registrar_DoisMovimentosNoMesmoDia_SomamNoMesmoItem()
    {
        var acc = new AcumuladorSaldoCaixa();
        foreach (var valor in new[] { 100.1m, 200.2m })
        {
            var mov = Movimento(valor);
            var controle = ControleSaldoMovimento.Novo();
            SaldoCaixaBancoCalculo.ValidarControleSaldo(mov, controle, persistido: false);
            acc.Registrar(mov, controle, operacaoBanco: false, cheque: false, lancaConciliado: false, index: 1);
        }

        Assert.Equal(2, acc.Itens.Count);
        Assert.Equal(300.3m, acc.Itens[0].Valores[SaldoCaixaBancoCalculo.Saldo]);
        Assert.Equal(300.3m, acc.Itens[1].Valores[SaldoCaixaBancoCalculo.TotalCredito]);
        Assert.Equal("2;1;2;10/03/2026", acc.Itens[1].Item.Id);
    }

    [Fact]
    public void Registrar_InclusaoEExclusaoNaMesmaTransacao_SomaZero()
    {
        var acc = new AcumuladorSaldoCaixa();
        var mov = Movimento(80m);
        var controle = ControleSaldoMovimento.Novo();
        SaldoCaixaBancoCalculo.ValidarControleSaldo(mov, controle, persistido: false);
        acc.Registrar(mov, controle, operacaoBanco: false, cheque: false, lancaConciliado: false, index: 1);
        SaldoCaixaBancoCalculo.ConcluirGravacao(mov, controle);

        SaldoCaixaBancoCalculo.ExecutarExcluirSaldo(mov, controle);
        acc.Registrar(mov, controle, operacaoBanco: false, cheque: false, lancaConciliado: false, index: -1);

        Assert.All(acc.Itens, i => Assert.All(i.Valores.Values, v => Assert.Equal(0m, v)));
        Assert.Equal(0m, acc.Itens[1].Saldos[SaldoCaixaBancoCalculo.SaldoAnterior]);
    }

    [Fact]
    public void Registrar_ReducaoDeValor_NaoGeraItem_DuvidaE5_3()
    {
        var mov = Movimento(80m);
        var controle = new ControleSaldoMovimento { ValorCarregado = 100m };
        SaldoCaixaBancoCalculo.ValidarControleSaldo(mov, controle, persistido: true);

        var acc = new AcumuladorSaldoCaixa();
        acc.Registrar(mov, controle, operacaoBanco: false, cheque: false, lancaConciliado: false, index: 1);

        Assert.Empty(acc.Itens);
    }

    [Fact]
    public void ConcluirGravacao_PassaOEstadoACarregadoELimpaAsMarcas()
    {
        var mov = Movimento(120m, conciliado: true);
        var controle = ControleSaldoMovimento.Novo();
        SaldoCaixaBancoCalculo.ValidarControleSaldo(mov, controle, persistido: false);

        SaldoCaixaBancoCalculo.ConcluirGravacao(mov, controle);

        Assert.Equal((120m, true, false, false),
            (controle.ValorCarregado, controle.ConciliadoCarregado, controle.ExecutarSaldoFinanceiro, controle.ExecutarSaldoConciliado));
    }

    [Fact]
    public void Carregado_GuardaValorEConciliadoDoMovimento()
    {
        var controle = ControleSaldoMovimento.Carregado(Movimento(55.5m, conciliado: true));

        Assert.Equal((55.5m, true), (controle.ValorCarregado, controle.ConciliadoCarregado));
    }

    [Fact]
    public async Task SaldoConciliadoAnterior_UsaODiaAnteriorAConciliacao()
    {
        var repo = new Mock<ISaldoCaixaBancoRepository>();
        repo.Setup(r => r.ObterUltimoAsync(7, 2, new DateTime(2026, 3, 14), false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SaldoCaixaBanco { SaldoAnteriorConciliado = 1000m, TotalCreditoConciliado = 50.255m, TotalDebitoConciliado = 0m });
        var contexto = new Mock<IContextoExecucao>();
        contexto.SetupGet(c => c.IdFilial).Returns(7);

        var saldo = await new SaldoCalculadora(repo.Object, contexto.Object).RetornarSaldoConciliadoAnteriorAsync(2, new DateTime(2026, 3, 15));

        Assert.Equal(1050.26m, saldo);
    }

    [Fact]
    public async Task SaldoConciliadoAnterior_SemLinha_Zero()
    {
        var contexto = new Mock<IContextoExecucao>();
        contexto.SetupGet(c => c.IdFilial).Returns(7);

        var saldo = await new SaldoCalculadora(Mock.Of<ISaldoCaixaBancoRepository>(), contexto.Object)
            .RetornarSaldoConciliadoAnteriorAsync(2, new DateTime(2026, 3, 15));

        Assert.Equal(0m, saldo);
    }
}
