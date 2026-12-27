using FluentAssertions;
using Microsoft.EntityFrameworkCore.Storage;
using Moq;
using Versatus.Framework.Context;
using Versatus.GestaoFinanceira.Application.Handlers.Movimentos;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.Bancos;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E5;

// Cobre (E5-T06a): OP-E5-10, OP-E5-11 (ordem dos comandos da gravação do saldo), OP-E5-13 (ordem do recálculo) e
// OP-E5-44 (handler: validação, filtros, uma transação). Os SQL em si são conferidos em BancoReal/SaldoCaixaBancoBancoRealTests.
public sealed class SaldoCaixaBancoPersistenciaTests
{
    private const int Filial = 1;
    private static readonly DateTime Dia = new(2026, 12, 5);

    private readonly Mock<ISaldoCaixaBancoGravacao> _gravacao = new(MockBehavior.Strict);
    private readonly List<string> _chamadas = [];

    private SaldoCaixaBancoPersistencia Servico() => new(_gravacao.Object);

    private static ItemSaldoCaixa Item(SaldoCaixaTipo tipo, int caixa = 1) => new(tipo, Filial, caixa, Dia);

    private void Somar(ItemSaldoCaixa item, params int[] linhas)
    {
        var fila = new Queue<int>(linhas);
        _gravacao.Setup(g => g.SomarNaDataAsync(item, It.IsAny<IReadOnlyDictionary<string, decimal>>(), It.IsAny<CancellationToken>()))
            .Callback<ItemSaldoCaixa, IReadOnlyDictionary<string, decimal>, CancellationToken>((i, v, _) => _chamadas.Add($"data {i.Tipo} {Texto(v)}"))
            .ReturnsAsync(() => fila.Dequeue());
    }

    private void Posteriores()
        => _gravacao.Setup(g => g.SomarNasDatasPosterioresAsync(It.IsAny<ItemSaldoCaixa>(), It.IsAny<IReadOnlyDictionary<string, decimal>>(), It.IsAny<CancellationToken>()))
            .Callback<ItemSaldoCaixa, IReadOnlyDictionary<string, decimal>, CancellationToken>((i, v, _) => _chamadas.Add($"posteriores {i.Tipo} {Texto(v)}"))
            .Returns(Task.CompletedTask);

    private static string Texto(IReadOnlyDictionary<string, decimal> v) => string.Join(",", v.Select(p => $"{p.Key}={p.Value}"));

    // ---- OP-E5-10/11 ------------------------------------------------------------------------------------

    [Fact]
    public async Task Persistir_AplicaCadaItemNaOrdem_DataDepoisDatasPosteriores()
    {
        var caixa = Item(SaldoCaixaTipo.Caixa);
        var saldo = Item(SaldoCaixaTipo.SaldoCaixa);
        var acumulador = new AcumuladorSaldoCaixa();
        acumulador.Adicionar(caixa, new Dictionary<string, decimal> { ["SALDO"] = 100m }, null);
        acumulador.Adicionar(saldo, new Dictionary<string, decimal> { ["TOTALCREDITO"] = 100m },
            new Dictionary<string, decimal> { ["SALDOANTERIOR"] = 100m });
        Somar(caixa, 1);
        Somar(saldo, 1);
        Posteriores();

        await Servico().PersistirAsync(acumulador);

        _chamadas.Should().Equal("data Caixa SALDO=100", "data SaldoCaixa TOTALCREDITO=100", "posteriores SaldoCaixa SALDOANTERIOR=100");
    }

    [Fact]
    public async Task Persistir_SemLinhaNaData_InsereALinhaComOAnteriorERepeteOUpdate()
    {
        var saldo = Item(SaldoCaixaTipo.SaldoCaixa);
        var acumulador = new AcumuladorSaldoCaixa();
        acumulador.Adicionar(saldo, new Dictionary<string, decimal> { ["TOTALDEBITO"] = 30m }, null);
        Somar(saldo, 0, 1);
        var anterior = new SaldoCaixaBanco { IdCaixaBanco = 1, IdFilial = Filial, DataSaldo = Dia.AddDays(-2), SaldoAnterior = 10m, TotalCredito = 5m,
            TotalDebito = 1m, SaldoAnteriorConciliado = 7m, TotalCreditoConciliado = 2m, TotalDebitoConciliado = 0m };
        _gravacao.Setup(g => g.ObterLinhaAnteriorAsync(Filial, 1, Dia, It.IsAny<CancellationToken>()))
            .Callback(() => _chamadas.Add("anterior")).ReturnsAsync(anterior);
        SaldoCaixaBanco? inserida = null;
        _gravacao.Setup(g => g.InserirLinhaAsync(It.IsAny<SaldoCaixaBanco>(), It.IsAny<CancellationToken>()))
            .Callback<SaldoCaixaBanco, CancellationToken>((l, _) => { inserida = l; _chamadas.Add("insert"); }).Returns(Task.CompletedTask);

        await Servico().PersistirAsync(acumulador);

        _chamadas.Should().Equal("data SaldoCaixa TOTALDEBITO=30", "anterior", "insert", "data SaldoCaixa TOTALDEBITO=30");
        inserida.Should().BeEquivalentTo(SaldoCaixaBancoCalculo.NovaLinha(saldo, anterior));
        inserida!.SaldoAnterior.Should().Be(14m);            // 10 + 5 − 1 (CALC-E5-06)
        inserida.SaldoAnteriorConciliado.Should().Be(9m);    // 7 + 2 − 0
    }

    [Fact]
    public async Task Persistir_ItemSemValores_NaoGravaADataMasGravaAsDatasPosteriores()
    {
        var conciliacao = Item(SaldoCaixaTipo.Conciliacao);
        var acumulador = new AcumuladorSaldoCaixa();
        acumulador.Adicionar(conciliacao, null, new Dictionary<string, decimal> { ["SALDOANTERIORCONCILIADO"] = -5m });
        Posteriores();

        await Servico().PersistirAsync(acumulador);

        _chamadas.Should().Equal("posteriores Conciliacao SALDOANTERIORCONCILIADO=-5");
    }

    [Theory]
    [InlineData(SaldoCaixaTipo.Caixa)]
    [InlineData(SaldoCaixaTipo.ContaBanco)]
    public async Task Persistir_TabelaSemDataSemALinha_ParaComErroDeInfraestrutura(SaldoCaixaTipo tipo)
    {
        var item = Item(tipo, 99);
        var acumulador = new AcumuladorSaldoCaixa();
        acumulador.Adicionar(item, new Dictionary<string, decimal> { ["SALDO"] = 1m }, null);
        Somar(item, 0);

        var acao = () => Servico().PersistirAsync(acumulador);

        await acao.Should().ThrowAsync<InvalidOperationException>().WithMessage($"*{item.Tabela}*");
    }

    [Fact]
    public async Task Persistir_LinhaInseridaQueOUpdateNaoEncontra_ParaComErroDeInfraestrutura()
    {
        var saldo = Item(SaldoCaixaTipo.SaldoCaixa);
        var acumulador = new AcumuladorSaldoCaixa();
        acumulador.Adicionar(saldo, new Dictionary<string, decimal> { ["TOTALCREDITO"] = 1m }, null);
        Somar(saldo, 0, 0);
        _gravacao.Setup(g => g.ObterLinhaAnteriorAsync(Filial, 1, Dia, It.IsAny<CancellationToken>())).ReturnsAsync((SaldoCaixaBanco?)null);
        _gravacao.Setup(g => g.InserirLinhaAsync(It.IsAny<SaldoCaixaBanco>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var acao = () => Servico().PersistirAsync(acumulador);

        await acao.Should().ThrowAsync<InvalidOperationException>();
    }

    // ---- OP-E5-13 ---------------------------------------------------------------------------------------

    [Fact]
    public async Task Recalcular_LePersistidosZeraLeMovimentosEGravaOsPassosNaOrdem()
    {
        var filtro = new FiltroRecalculoSaldo(Dia, null, true, true);
        var persistidos = new[] { new SaldoPersistidoRecalculo(3, ContaTipo.Caixa, 50m, 0m, 0m, 0m) };
        var linhas = new[]
        {
            new LinhaMovimentoRecalculo(1, Dia, NaturezaTipo.Credora, false, ContaTipo.Caixa, 100m),
            new LinhaMovimentoRecalculo(2, Dia, NaturezaTipo.Devedora, false, ContaTipo.Banco, 40m)
        };
        _gravacao.Setup(g => g.ListarSaldosPersistidosAsync(Filial, filtro, It.IsAny<CancellationToken>()))
            .Callback(() => _chamadas.Add("persistidos")).ReturnsAsync(persistidos);
        _gravacao.Setup(g => g.ZerarSaldoFinanceiroAsync(Filial, filtro, It.IsAny<CancellationToken>()))
            .Callback(() => _chamadas.Add("zerar")).Returns(Task.CompletedTask);
        _gravacao.Setup(g => g.ListarMovimentosRecalculoAsync(Filial, filtro, It.IsAny<CancellationToken>()))
            .Callback(() => _chamadas.Add("movimentos")).ReturnsAsync(linhas);
        _gravacao.Setup(g => g.InserirLinhaAsync(It.IsAny<SaldoCaixaBanco>(), It.IsAny<CancellationToken>()))
            .Callback<SaldoCaixaBanco, CancellationToken>((l, _) => _chamadas.Add($"insert {l.IdCaixaBanco}")).Returns(Task.CompletedTask);
        _gravacao.Setup(g => g.AtualizarCaixaBancoAsync(Filial, It.IsAny<AtualizarCaixaBanco>(), It.IsAny<CancellationToken>()))
            .Callback<int, AtualizarCaixaBanco, CancellationToken>((_, p, _) => _chamadas.Add($"caixa {p.IdCaixaBanco} {p.Saldo}")).Returns(Task.CompletedTask);

        await Servico().RecalcularAsync(Filial, filtro);

        var esperado = RecalculoSaldoFinanceiroCalculo.Calcular(linhas, persistidos, Filial)
            .Select(p => p switch
            {
                InserirSaldoCaixaBanco i => $"insert {i.Linha.IdCaixaBanco}",
                AtualizarCaixaBanco a => $"caixa {a.IdCaixaBanco} {a.Saldo}",
                _ => "?"
            });
        _chamadas.Should().Equal(new[] { "persistidos", "zerar", "movimentos" }.Concat(esperado));
        _chamadas.Should().Contain("caixa 3 50");   // caixa só com saldo persistido: volta ao saldo da última linha
    }

    // ---- OP-E5-44 (handler) -----------------------------------------------------------------------------

    private readonly Mock<IDbContextTransaction> _transacao = new();
    private readonly Mock<IContextoExecucao> _contexto = new();

    private RecalcularSaldoCaixaBancoHandler Handler()
    {
        _contexto.SetupGet(c => c.IdFilial).Returns(Filial);
        _gravacao.Setup(g => g.IniciarTransacaoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(_transacao.Object);
        return new RecalcularSaldoCaixaBancoHandler(Servico(), _gravacao.Object, _contexto.Object);
    }

    [Fact]
    public async Task Handler_ValidacaoFalha_NaoAbreTransacao()
    {
        var r = await Handler().ExecutarAsync(new RecalcularSaldoCaixaBancoCommand(null, null, false, false));   // VAL-E5-99

        r.IsSuccess.Should().BeFalse();
        r.Errors.Should().ContainSingle(e => e.Mensagem == RecalculoSaldoFinanceiroValidador.MsgNenhumaConta);
        _gravacao.Verify(g => g.IniciarTransacaoAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handler_DataFutura_Recusa()
    {
        var r = await Handler().ExecutarAsync(new RecalcularSaldoCaixaBancoCommand(DateTime.Today.AddDays(1), null, true, false));   // VAL-E5-98

        r.IsSuccess.Should().BeFalse();
        _gravacao.Verify(g => g.IniciarTransacaoAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handler_Sucesso_RecalculaNumaTransacaoEConfirma()
    {
        var handler = Handler();
        FiltroRecalculoSaldo? filtro = null;
        _gravacao.Setup(g => g.ListarSaldosPersistidosAsync(Filial, It.IsAny<FiltroRecalculoSaldo>(), It.IsAny<CancellationToken>()))
            .Callback<int, FiltroRecalculoSaldo, CancellationToken>((_, f, _) => filtro = f).ReturnsAsync([]);
        FiltroCapturadoSemPersistidos();

        var r = await handler.ExecutarAsync(new RecalcularSaldoCaixaBancoCommand(Dia, 0, true, true));

        r.IsSuccess.Should().BeTrue();
        r.Value.Should().Be(RecalcularSaldoCaixaBancoHandler.MsgConcluido);
        filtro.Should().Be(new FiltroRecalculoSaldo(Dia, null, true, true));   // caixa 0 = nenhum
        _transacao.Verify(t => t.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handler_SemData_FiltroSemData()
    {
        var handler = Handler();
        FiltroRecalculoSaldo? filtro = null;
        _gravacao.Setup(g => g.ListarSaldosPersistidosAsync(Filial, It.IsAny<FiltroRecalculoSaldo>(), It.IsAny<CancellationToken>()))
            .Callback<int, FiltroRecalculoSaldo, CancellationToken>((_, f, _) => filtro = f).ReturnsAsync([]);
        FiltroCapturadoSemPersistidos();

        var r = await handler.ExecutarAsync(new RecalcularSaldoCaixaBancoCommand(DateTime.MinValue, 2, false, false));

        r.IsSuccess.Should().BeTrue();
        filtro.Should().Be(new FiltroRecalculoSaldo(null, 2, false, false));
    }

    [Fact]
    public async Task Handler_FalhaNoMeio_NaoConfirma()
    {
        var handler = Handler();
        _gravacao.Setup(g => g.ListarSaldosPersistidosAsync(Filial, It.IsAny<FiltroRecalculoSaldo>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _gravacao.Setup(g => g.ZerarSaldoFinanceiroAsync(Filial, It.IsAny<FiltroRecalculoSaldo>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("falha"));

        var acao = () => handler.ExecutarAsync(new RecalcularSaldoCaixaBancoCommand(Dia, null, true, false));

        await acao.Should().ThrowAsync<InvalidOperationException>();
        _transacao.Verify(t => t.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
        _transacao.Verify(t => t.DisposeAsync(), Times.Once);   // sem commit, o Dispose desfaz
    }

    private void FiltroCapturadoSemPersistidos()
    {
        _gravacao.Setup(g => g.ZerarSaldoFinanceiroAsync(Filial, It.IsAny<FiltroRecalculoSaldo>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _gravacao.Setup(g => g.ListarMovimentosRecalculoAsync(Filial, It.IsAny<FiltroRecalculoSaldo>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
    }
}
