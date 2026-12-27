using FluentAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Moq;
using Versatus.Framework.Context;
using Versatus.GestaoFinanceira.Application.Handlers.Movimentos;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.Bancos;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.GestaoFinanceira.Infrastructure;
using Versatus.GestaoFinanceira.Infrastructure.Repositories;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E5.BancoReal;

// Cobre (E5-T06a): os SQL da gravação do saldo (OP-E5-11: UPDATE da data, INSERT da linha nova, UPDATE das datas
// posteriores, nas três tabelas) e do recálculo completo (OP-E5-13/44: GetSaldosPersistidos, ZerarSaldoFinanceiro,
// GetFiltroRecalculoSaldo, UpdateSaldoCaixaBanco com o cheque pendente), no SQL Server de dev.
//
// Tudo numa transação externa sempre desfeita no fim (a do handler vira um savepoint dela): nada fica gravado.
// Os movimentos e as linhas de saldo são semeados por SQL dentro dessa transação. O CI pula esta classe (Categoria=BancoReal).
[Trait("Categoria", "BancoReal")]
public sealed class SaldoCaixaBancoBancoRealTests : IAsyncLifetime
{
    // Cadastros reais do banco de dev (consultados só leitura antes de escrever o teste).
    private const int Filial = 1;
    private const int Caixa = 1;          // FINCAIXABANCO tipo Caixa (175)
    private const int Banco = 2;          // FINCAIXABANCO tipo Banco (176), com linha em FINCONTABANCARIA
    private const int OutroCaixa = 3;     // FINCAIXABANCO tipo Caixa (175)
    private const int Operacao = 3;       // GLOOPERACAO
    private const int PrimeiroMovimento = 900001;

    private static readonly DateTime D02 = new(2026, 12, 2), D03 = new(2026, 12, 3), D04 = new(2026, 12, 4),
        D05 = new(2026, 12, 5), D06 = new(2026, 12, 6), D07 = new(2026, 12, 7);

    private SqlConnection _conexao = null!;
    private GestaoFinanceiraDbContext _escrita = null!;
    private IDbContextTransaction _externa = null!;
    private ISaldoCaixaBancoGravacao _gravacao = null!;
    private int _proximoMovimento = PrimeiroMovimento;

    public async Task InitializeAsync()
    {
        var conexao = Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION");
        if (string.IsNullOrWhiteSpace(conexao))
            throw new InvalidOperationException("Defina VERSATUS_SQL_CONNECTION para rodar os testes BancoReal.");

        _conexao = new SqlConnection(conexao);
        await _conexao.OpenAsync();
        _escrita = new GestaoFinanceiraDbContext(new DbContextOptionsBuilder<GestaoFinanceiraDbContext>().UseSqlServer(_conexao).Options);
        _externa = await _escrita.Database.BeginTransactionAsync();
        _gravacao = new GravacaoComSavepoint(new SaldoCaixaBancoGravacao(_escrita), _externa);

        // Ponto de partida conhecido dentro da transação: sem saldo diário e saldos zerados nas três contas.
        await Sql($"DELETE FROM FINSALDOCAIXABANCO WHERE IDGLOFILIAL = {Filial}");
        await Sql($"UPDATE FINCAIXABANCO SET SALDO = 0 WHERE IDGLOFILIAL = {Filial}");
        await Sql($"UPDATE FINCONTABANCARIA SET CREDITOPENDENTE = 0, DEBITOPENDENTE = 0, CHEQUEPENDENTE = 0 WHERE IDGLOFILIAL = {Filial}");
    }

    public async Task DisposeAsync()
    {
        await _externa.RollbackAsync();
        await _externa.DisposeAsync();
        await _escrita.DisposeAsync();
        await _conexao.DisposeAsync();
    }

    // ---- OP-E5-11: gravação dos itens de uma transação ----------------------------------------------------

    [Fact]
    public async Task Persistir_SomaNasTresTabelas_InsereALinhaDaDataEAtualizaAsPosteriores()
    {
        await LinhaSaldo(Caixa, D04, saldoAnterior: 10m, credito: 5m, debito: 0m);
        await LinhaSaldo(Caixa, D07, saldoAnterior: 15m, credito: 0m, debito: 0m);

        var acumulador = new AcumuladorSaldoCaixa();
        acumulador.Adicionar(new ItemSaldoCaixa(SaldoCaixaTipo.Caixa, Filial, Caixa, D05),
            new Dictionary<string, decimal> { [SaldoCaixaBancoCalculo.Saldo] = 100.00001m }, null);   // DÚVIDA-E5-4: o 1E-05 chega inteiro
        acumulador.Adicionar(new ItemSaldoCaixa(SaldoCaixaTipo.SaldoCaixa, Filial, Caixa, D05),
            new Dictionary<string, decimal> { [SaldoCaixaBancoCalculo.TotalCredito] = 100m },
            new Dictionary<string, decimal> { [SaldoCaixaBancoCalculo.SaldoAnterior] = 100m });
        acumulador.Adicionar(new ItemSaldoCaixa(SaldoCaixaTipo.ContaBanco, Filial, Banco, D05),
            new Dictionary<string, decimal> { [SaldoCaixaBancoCalculo.CreditoPendente] = 40m, [SaldoCaixaBancoCalculo.ChequePendente] = 40m }, null);

        await new SaldoCaixaBancoPersistencia(_gravacao).PersistirAsync(acumulador);

        (await SaldoCaixa(Caixa)).Should().Be(100.00001m);
        var linhas = await LinhasSaldo(Caixa);
        linhas.Select(l => l.DataSaldo).Should().Equal(D04, D05, D07);
        linhas[0].SaldoAnterior.Should().Be(10m);                                   // data anterior intocada
        linhas[1].SaldoAnterior.Should().Be(15m);                                   // linha nova: 10 + 5 − 0 (CALC-E5-06)
        linhas[1].TotalCredito.Should().Be(100m);
        linhas[1].Conferido.Should().BeFalse();
        linhas[2].SaldoAnterior.Should().Be(115m);                                  // datas posteriores somam o saldo
        (await Pendentes(Banco)).Should().Be((40m, 0m, 40m));
    }

    [Fact]
    public async Task Persistir_ValorNegativo_Subtrai()
    {
        await LinhaSaldo(Caixa, D05, saldoAnterior: 0m, credito: 0m, debito: 10m);
        var acumulador = new AcumuladorSaldoCaixa();
        acumulador.Adicionar(new ItemSaldoCaixa(SaldoCaixaTipo.SaldoCaixa, Filial, Caixa, D05),
            new Dictionary<string, decimal> { [SaldoCaixaBancoCalculo.TotalDebito] = -4m }, null);

        await new SaldoCaixaBancoPersistencia(_gravacao).PersistirAsync(acumulador);

        (await LinhasSaldo(Caixa)).Single().TotalDebito.Should().Be(6m);
    }

    // ---- OP-E5-13/44: recálculo ---------------------------------------------------------------------------

    [Fact]
    public async Task Recalcular_SemData_RefazOSaldoAPartirDosMovimentos()
    {
        await Movimento(Caixa, D04, NaturezaTipo.Credora, 100m);
        await Movimento(Caixa, D05, NaturezaTipo.Devedora, 30m);
        await Movimento(Banco, D04, NaturezaTipo.Credora, 200m, dataConciliacao: D06);
        await Movimento(Banco, D05, NaturezaTipo.Devedora, 50m, processoOrigem: 500);   // cheque emitido não conciliado
        await Movimento(Banco, D05, NaturezaTipo.Devedora, 7m, situacao: SituacaoMovimento.Cancelado);   // fora do recálculo
        await LinhaSaldo(Caixa, new DateTime(2026, 11, 1), saldoAnterior: 999m, credito: 0m, debito: 0m);   // resto antigo
        await Sql($"UPDATE FINCAIXABANCO SET SALDO = 999 WHERE IDGLOFILIAL = {Filial}");
        await Sql($"UPDATE FINCONTABANCARIA SET CREDITOPENDENTE = 777, DEBITOPENDENTE = 777, CHEQUEPENDENTE = 777 WHERE IDGLOFILIAL = {Filial}");

        var filtro = new FiltroRecalculoSaldo(null, null, true, true);
        var movimentos = await _gravacao.ListarMovimentosRecalculoAsync(Filial, filtro);

        // GetFiltroRecalculoSaldo: normais pela data do movimento como não conciliados + conciliados pela data de conciliação
        movimentos.Should().Equal(
            new LinhaMovimentoRecalculo(Caixa, D04, NaturezaTipo.Credora, false, ContaTipo.Caixa, 100m),
            new LinhaMovimentoRecalculo(Caixa, D05, NaturezaTipo.Devedora, false, ContaTipo.Caixa, 30m),
            new LinhaMovimentoRecalculo(Banco, D04, NaturezaTipo.Credora, false, ContaTipo.Banco, 200m),
            new LinhaMovimentoRecalculo(Banco, D05, NaturezaTipo.Devedora, false, ContaTipo.Banco, 50m),
            new LinhaMovimentoRecalculo(Banco, D06, NaturezaTipo.Credora, true, ContaTipo.Banco, 200m));

        var r = await Handler().ExecutarAsync(new RecalcularSaldoCaixaBancoCommand(null, null, true, true));

        r.IsSuccess.Should().BeTrue();
        var esperado = RecalculoSaldoFinanceiroCalculo.Calcular(movimentos, [], Filial);
        await ConferirPassos(esperado);
        (await SaldoCaixa(Caixa)).Should().Be(70m);                 // 100 − 30
        (await SaldoCaixa(OutroCaixa)).Should().Be(0m);             // sem movimento: só zerado
        (await LinhasSaldo(Caixa)).Select(l => l.DataSaldo).Should().Equal(D04, D05);   // o resto antigo saiu
        (await Pendentes(Banco)).CHEQUEPENDENTE.Should().Be(50m);   // GetValorChequePendenteContaBancaria
    }

    [Fact]
    public async Task Recalcular_ComData_PartedaUltimaLinhaAnteriorEPreservaAsAnteriores()
    {
        await Movimento(Caixa, D02, NaturezaTipo.Credora, 50m);                         // antes da data: não entra
        await Movimento(Caixa, D05, NaturezaTipo.Devedora, 30m);
        await LinhaSaldo(Caixa, D02, saldoAnterior: 0m, credito: 50m, debito: 0m);
        await LinhaSaldo(Caixa, D05, saldoAnterior: 999m, credito: 999m, debito: 999m);  // será refeita

        var filtro = new FiltroRecalculoSaldo(D04, null, true, false);
        var persistidos = await _gravacao.ListarSaldosPersistidosAsync(Filial, filtro);

        persistidos.Should().ContainSingle().Which.Should().Be(new SaldoPersistidoRecalculo(Caixa, ContaTipo.Caixa, 50m, 0m, 50m, 0m));

        var movimentos = await _gravacao.ListarMovimentosRecalculoAsync(Filial, filtro);
        var r = await Handler().ExecutarAsync(new RecalcularSaldoCaixaBancoCommand(D04, null, true, false));

        r.IsSuccess.Should().BeTrue();
        await ConferirPassos(RecalculoSaldoFinanceiroCalculo.Calcular(movimentos, persistidos, Filial));
        var linhas = await LinhasSaldo(Caixa);
        linhas.Select(l => l.DataSaldo).Should().Equal(D02, D05);
        linhas[0].TotalCredito.Should().Be(50m);                    // a linha antes da data não é apagada
        linhas[1].SaldoAnterior.Should().Be(50m);
        linhas[1].TotalDebito.Should().Be(30m);
        (await SaldoCaixa(Caixa)).Should().Be(20m);                 // 50 da última linha − 30
    }

    [Fact]
    public async Task Recalcular_UmCaixaEspecifico_NaoMexeNosOutros()
    {
        await Movimento(Caixa, D04, NaturezaTipo.Credora, 100m);
        await Movimento(OutroCaixa, D04, NaturezaTipo.Credora, 40m);
        await Sql($"UPDATE FINCAIXABANCO SET SALDO = 123 WHERE IDGLOFILIAL = {Filial} AND IDFINCAIXABANCO = {OutroCaixa}");
        await LinhaSaldo(OutroCaixa, D03, saldoAnterior: 1m, credito: 0m, debito: 0m);

        var r = await Handler().ExecutarAsync(new RecalcularSaldoCaixaBancoCommand(null, Caixa, false, false));

        r.IsSuccess.Should().BeTrue();
        (await SaldoCaixa(Caixa)).Should().Be(100m);
        (await SaldoCaixa(OutroCaixa)).Should().Be(123m);
        (await LinhasSaldo(OutroCaixa)).Should().ContainSingle();
    }

    // ---- auxiliares ---------------------------------------------------------------------------------------

    private RecalcularSaldoCaixaBancoHandler Handler()
    {
        var contexto = new Mock<IContextoExecucao>();
        contexto.SetupGet(c => c.IdFilial).Returns(Filial);
        return new RecalcularSaldoCaixaBancoHandler(new SaldoCaixaBancoPersistencia(_gravacao), _gravacao, contexto.Object);
    }

    private async Task ConferirPassos(IReadOnlyList<PassoRecalculoSaldo> passos)
    {
        foreach (var passo in passos)
        {
            switch (passo)
            {
                case InserirSaldoCaixaBanco i:
                    var linha = (await LinhasSaldo(i.Linha.IdCaixaBanco)).Single(l => l.DataSaldo == i.Linha.DataSaldo);
                    linha.Should().BeEquivalentTo(i.Linha);
                    break;
                case AtualizarCaixaBanco a:
                    (await SaldoCaixa(a.IdCaixaBanco)).Should().Be(a.Saldo);
                    if (a.TipoConta != ContaTipo.Caixa)
                    {
                        var p = await Pendentes(a.IdCaixaBanco);
                        p.CREDITOPENDENTE.Should().Be(a.CreditoPendente);
                        p.DEBITOPENDENTE.Should().Be(a.DebitoPendente);
                    }
                    break;
            }
        }
    }

    private Task Sql(FormattableString sql) => _escrita.Database.ExecuteSqlInterpolatedAsync(sql);

    private Task LinhaSaldo(int caixa, DateTime data, decimal saldoAnterior, decimal credito, decimal debito) => Sql($"""
        INSERT INTO FINSALDOCAIXABANCO (IDFINCAIXABANCO, IDGLOFILIAL, DATASALDO, SALDOANTERIOR, TOTALDEBITO, TOTALCREDITO, CONFERIDO, SALDOANTERIORCONCILIADO, TOTALDEBITOCONCILIADO, TOTALCREDITOCONCILIADO)
        VALUES ({caixa}, {Filial}, {data}, {saldoAnterior}, {debito}, {credito}, 1, 0, 0, 0)
        """);

    private Task Movimento(int caixa, DateTime data, NaturezaTipo natureza, decimal valor, DateTime? dataConciliacao = null,
        int? processoOrigem = null, SituacaoMovimento situacao = SituacaoMovimento.Normal)
    {
        var id = _proximoMovimento++;
        var conciliado = dataConciliacao is null ? 0 : 1;
        return Sql($"""
            INSERT INTO FINMOVIMENTO (IDFINMOVIMENTO, IDGLOFILIAL, IDFINCAIXABANCO, IDGLOOPERACAO, DATAMOVIMENTO, IDNATUREZA, VALOR, CONCILIADO,
                DATACONCILIACAO, EXTRATOAUTOMATICO, IDSITUACAO, LANCAMOVTOENTIDADE, IDPROCESSOORIGEM)
            VALUES ({id}, {Filial}, {caixa}, {Operacao}, {data}, {(int)natureza}, {valor}, {conciliado}, {dataConciliacao}, 0, {(int)situacao}, 0, {processoOrigem})
            """);
    }

    private async Task<decimal?> SaldoCaixa(int caixa)
        => (await _escrita.Database.SqlQuery<decimal?>(
            $"SELECT SALDO AS Value FROM FINCAIXABANCO WHERE IDGLOFILIAL = {Filial} AND IDFINCAIXABANCO = {caixa}").ToListAsync()).Single();

    private async Task<(decimal? CREDITOPENDENTE, decimal? DEBITOPENDENTE, decimal? CHEQUEPENDENTE)> Pendentes(int caixa)
    {
        var p = (await _escrita.Database.SqlQuery<PendentesLinha>(
            $"SELECT CREDITOPENDENTE, DEBITOPENDENTE, CHEQUEPENDENTE FROM FINCONTABANCARIA WHERE IDGLOFILIAL = {Filial} AND IDFINCAIXABANCO = {caixa}")
            .ToListAsync()).Single();
        return (p.CREDITOPENDENTE, p.DEBITOPENDENTE, p.CHEQUEPENDENTE);
    }

    private Task<List<SaldoCaixaBanco>> LinhasSaldo(int caixa)
        => _escrita.SaldosCaixaBanco.AsNoTracking().Where(x => x.IdFilial == Filial && x.IdCaixaBanco == caixa)
            .OrderBy(x => x.DataSaldo).ToListAsync();

    private sealed record PendentesLinha(decimal? CREDITOPENDENTE, decimal? DEBITOPENDENTE, decimal? CHEQUEPENDENTE);

    /// <summary>A gravação real com uma troca: a transação do handler vira um savepoint da transação externa do teste.</summary>
    private sealed class GravacaoComSavepoint(ISaldoCaixaBancoGravacao alvo, IDbContextTransaction externa) : ISaldoCaixaBancoGravacao
    {
        public async Task<IDbContextTransaction> IniciarTransacaoAsync(CancellationToken cancellationToken = default)
        {
            var nome = "T06A_" + Guid.NewGuid().ToString("N")[..8];
            await externa.CreateSavepointAsync(nome, cancellationToken);
            return new TransacaoSavepoint(externa, nome);
        }

        public Task<int> SomarNaDataAsync(ItemSaldoCaixa item, IReadOnlyDictionary<string, decimal> valores, CancellationToken cancellationToken = default)
            => alvo.SomarNaDataAsync(item, valores, cancellationToken);

        public Task SomarNasDatasPosterioresAsync(ItemSaldoCaixa item, IReadOnlyDictionary<string, decimal> saldos, CancellationToken cancellationToken = default)
            => alvo.SomarNasDatasPosterioresAsync(item, saldos, cancellationToken);

        public Task<SaldoCaixaBanco?> ObterLinhaAnteriorAsync(int idFilial, int idCaixaBanco, DateTime data, CancellationToken cancellationToken = default)
            => alvo.ObterLinhaAnteriorAsync(idFilial, idCaixaBanco, data, cancellationToken);

        public Task InserirLinhaAsync(SaldoCaixaBanco linha, CancellationToken cancellationToken = default)
            => alvo.InserirLinhaAsync(linha, cancellationToken);

        public Task<IReadOnlyList<SaldoPersistidoRecalculo>> ListarSaldosPersistidosAsync(int idFilial, FiltroRecalculoSaldo filtro,
            CancellationToken cancellationToken = default) => alvo.ListarSaldosPersistidosAsync(idFilial, filtro, cancellationToken);

        public Task ZerarSaldoFinanceiroAsync(int idFilial, FiltroRecalculoSaldo filtro, CancellationToken cancellationToken = default)
            => alvo.ZerarSaldoFinanceiroAsync(idFilial, filtro, cancellationToken);

        public Task<IReadOnlyList<LinhaMovimentoRecalculo>> ListarMovimentosRecalculoAsync(int idFilial, FiltroRecalculoSaldo filtro,
            CancellationToken cancellationToken = default) => alvo.ListarMovimentosRecalculoAsync(idFilial, filtro, cancellationToken);

        public Task AtualizarCaixaBancoAsync(int idFilial, AtualizarCaixaBanco passo, CancellationToken cancellationToken = default)
            => alvo.AtualizarCaixaBancoAsync(idFilial, passo, cancellationToken);
    }

    private sealed class TransacaoSavepoint(IDbContextTransaction externa, string nome) : IDbContextTransaction
    {
        private bool _concluida;

        public Guid TransactionId => externa.TransactionId;

        public void Commit() => _concluida = true;

        public Task CommitAsync(CancellationToken cancellationToken = default)
        {
            _concluida = true;
            return Task.CompletedTask;
        }

        public void Rollback()
        {
            _concluida = true;
            externa.RollbackToSavepoint(nome);
        }

        public Task RollbackAsync(CancellationToken cancellationToken = default)
        {
            _concluida = true;
            return externa.RollbackToSavepointAsync(nome, cancellationToken);
        }

        public void Dispose()
        {
            if (!_concluida) Rollback();
        }

        public async ValueTask DisposeAsync()
        {
            if (!_concluida) await RollbackAsync();
        }
    }
}
