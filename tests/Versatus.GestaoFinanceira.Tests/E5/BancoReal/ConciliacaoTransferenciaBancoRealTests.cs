using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.Framework.Sequences;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Handlers.Movimentos;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.GestaoFinanceira.Infrastructure.Repositories;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E5.BancoReal;

// Cobre (E5-T06c): a conciliação em lote (OP-E5-41: o UPDATE só das colunas da conciliação, um comando por movimento,
// e o saldo conciliado) e a transferência (OP-E5-39: os dois movimentos e o saldo dos dois caixas) no SQL Server de
// dev, com o rollback: uma falha num movimento da lista desfaz os anteriores, e uma falha no destino desfaz a origem.
// Mesma transação externa sempre desfeita da classe (partial): nada fica gravado.
public sealed partial class MovimentoHandlersBancoRealTests
{
    private const int Banco = 2;          // FINCAIXABANCO tipo Banco (176), FINCONTABANCARIA conta corrente
    private const int Caixa2 = 3;         // FINCAIXABANCO tipo Caixa (175), caixa Normal
    private static readonly DateTime D10 = new(2026, 12, 10);

    private async Task<OperacaoMovimentoInfo> OperacaoBanco()
    {
        var cadastro = Cadastro();
        var candidatas = await _leitura.Database.SqlQuery<int>(
            $"SELECT IDGLOOPERACAO AS Value FROM GLOOPERACAO WHERE IDGLOTIPOOPERACAO = {(int)OperacaoTipo.Banco} ORDER BY IDGLOOPERACAO").ToListAsync();
        foreach (var id in candidatas)
        {
            if (await cadastro.ObterOperacaoAsync(id) is { LancaMovtoEntidade: false, TemRegraRateio: false, LancaConciliado: false,
                    Cheque: false, ContaInvestimento: false } info)
                return info;
        }
        throw new InvalidOperationException("o banco de dev precisa de uma operação de banco sem movimento de entidade, rateio, cheque ou investimento");
    }

    private async Task<int> IncluirNoBanco(OperacaoMovimentoInfo operacao, decimal valor)
    {
        var r = await Incluir(new MovimentoFinanceiro
        {
            IdCaixaBanco = Banco,
            IdOperacao = operacao.IdOperacao,
            DataMovimento = D05,
            IdNatureza = operacao.IdNatureza ?? NaturezaTipo.Credora,
            Valor = valor,
            Historico = "T06C CONCILIACAO",
        });
        r.IsSuccess.Should().BeTrue(Erros(r));
        return r.Value!.IdMovimentoFinanceiro;
    }

    private ConciliarMovimentoHandler Conciliacao()
    {
        var servico = Servico();
        return new ConciliarMovimentoHandler(new ConciliacaoBancariaService(Repositorio(), Mock.Of<IDataBloqueioPorta>(), _contexto.Object),
            Persistencia(servico), Saldo(), Repositorio(), _contexto.Object);
    }

    private TransferirHandler Transferencia(IGeradorSequencial? gerador = null)
    {
        var servico = Servico();
        var validador = new TransferenciaContasService(new CaixaBancoRepository(_escrita, _leitura), new ContaBancariaRepository(_escrita, _leitura),
            _caixaService.Object, Cadastro(), _periodos.Object, _contexto.Object);
        return new TransferirHandler(validador, servico, Persistencia(servico, gerador), Saldo(), Repositorio());
    }

    private async Task<Result<IReadOnlyList<MovimentoFinanceiro>>> ConciliarLote(params MovimentoConciliacao[] movimentos)
    {
        try { return await Conciliacao().ExecutarLoteAsync(new ConciliarMovimentosCommand(Banco, D10, movimentos)); }
        finally { _escrita.ChangeTracker.Clear(); }
    }

    private sealed record ConciliacaoLinha(int Id, bool Conciliado, DateTime? DataConciliacao, int? IdUsuarioEfetivacaoConciliacao, string? Historico);

    private Task<List<ConciliacaoLinha>> Conciliacoes() => _escrita.Database.SqlQuery<ConciliacaoLinha>($"""
        SELECT IDFINMOVIMENTO AS Id, CAST(CONCILIADO AS BIT) AS Conciliado, DATACONCILIACAO AS DataConciliacao,
            IDGLOUSUARIOEFETIVACAOCONCILIACAO AS IdUsuarioEfetivacaoConciliacao, HISTORICO AS Historico
        FROM FINMOVIMENTO WHERE IDGLOFILIAL = {Filial} AND IDFINMOVIMENTO >= {PrimeiroMovimento} AND IDFINMOVIMENTO < {PrimeiroMovimento + 100}
        ORDER BY IDFINMOVIMENTO
        """).ToListAsync();

    private async Task<decimal> TotalConciliadoEm(DateTime data)
        => (await _escrita.Database.SqlQuery<decimal?>($"""
            SELECT CAST(ISNULL(TOTALCREDITOCONCILIADO, 0) + ISNULL(TOTALDEBITOCONCILIADO, 0) AS DECIMAL(17,2)) AS Value
            FROM FINSALDOCAIXABANCO WHERE IDGLOFILIAL = {Filial} AND IDFINCAIXABANCO = {Banco} AND DATASALDO = {data}
            """).ToListAsync()).SingleOrDefault() ?? 0m;

    private async Task<decimal?> SaldoDe(int idCaixaBanco)
        => (await _escrita.Database.SqlQuery<decimal?>(
            $"SELECT SALDO AS Value FROM FINCAIXABANCO WHERE IDGLOFILIAL = {Filial} AND IDFINCAIXABANCO = {idCaixaBanco}").ToListAsync()).Single();

    // ---- OP-E5-41 ---------------------------------------------------------------------------------------

    [Fact]
    public async Task Conciliar_lote_grava_so_as_colunas_da_conciliacao_e_o_saldo_conciliado()
    {
        await Sql($"DELETE FROM FINSALDOCAIXABANCO WHERE IDGLOFILIAL = {Filial} AND IDFINCAIXABANCO = {Banco}");
        var operacao = await OperacaoBanco();
        var a = await IncluirNoBanco(operacao, 15m);
        var b = await IncluirNoBanco(operacao, 25m);

        var r = await ConciliarLote(new MovimentoConciliacao(a, true), new MovimentoConciliacao(b, true));

        r.IsSuccess.Should().BeTrue(Erros(r));
        (await Conciliacoes()).Should().BeEquivalentTo([
            new ConciliacaoLinha(a, true, D10, Usuario, "T06C CONCILIACAO"),
            new ConciliacaoLinha(b, true, D10, Usuario, "T06C CONCILIACAO")]);
        (await TotalConciliadoEm(D10)).Should().Be(40m);
    }

    [Fact]
    public async Task Desconciliar_lote_limpa_a_data_e_estorna_o_saldo_conciliado_da_data_anterior()
    {
        await Sql($"DELETE FROM FINSALDOCAIXABANCO WHERE IDGLOFILIAL = {Filial} AND IDFINCAIXABANCO = {Banco}");
        var operacao = await OperacaoBanco();
        var a = await IncluirNoBanco(operacao, 15m);
        (await ConciliarLote(new MovimentoConciliacao(a, true))).IsSuccess.Should().BeTrue();

        var r = await ConciliarLote(new MovimentoConciliacao(a, false));

        r.IsSuccess.Should().BeTrue(Erros(r));
        var linha = (await Conciliacoes()).Single();
        linha.Conciliado.Should().BeFalse();
        linha.DataConciliacao.Should().BeNull();
        (await TotalConciliadoEm(D10)).Should().Be(0m);
    }

    [Fact]
    public async Task Falha_num_movimento_da_lista_desfaz_os_anteriores()
    {
        var operacao = await OperacaoBanco();
        var a = await IncluirNoBanco(operacao, 15m);
        var b = await IncluirNoBanco(operacao, 25m);
        // b conciliado sem DATACONCILIACAO: desconciliá-lo é a recusa da Q27
        await Sql($"UPDATE FINMOVIMENTO SET CONCILIADO = 1, DATACONCILIACAO = NULL WHERE IDGLOFILIAL = {Filial} AND IDFINMOVIMENTO = {b}");
        var conciliadoAntes = await TotalConciliadoEm(D10);

        var r = await ConciliarLote(new MovimentoConciliacao(a, true), new MovimentoConciliacao(b, false));

        r.IsSuccess.Should().BeFalse();
        r.Errors.Single().Mensagem.Should().Be(MovimentoFinanceiroPersistencia.MsgDesconciliarSemDataAnterior);
        (await Conciliacoes()).Single(l => l.Id == a).Conciliado.Should().BeFalse();       // o UPDATE de a foi desfeito
        (await TotalConciliadoEm(D10)).Should().Be(conciliadoAntes);
    }

    // ---- OP-E5-39 ---------------------------------------------------------------------------------------

    [Fact]
    public async Task Transferencia_entre_caixas_grava_os_dois_movimentos_e_o_saldo_dos_dois_caixas()
    {
        await Sql($"UPDATE FINCAIXABANCO SET SALDO = 0 WHERE IDGLOFILIAL = {Filial} AND IDFINCAIXABANCO = {Caixa2}");
        await Sql($"DELETE FROM FINSALDOCAIXABANCO WHERE IDGLOFILIAL = {Filial} AND IDFINCAIXABANCO = {Caixa2}");
        var pedido = new PedidoTransferencia(AcaoTransferencia.Caixas, D05, 30m, Caixa, _operacao.IdOperacao, Caixa2, _operacao.IdOperacao,
            "T06C TRANSFERENCIA");

        Result<TransferenciaRealizada> r;
        try { r = await Transferencia().ExecutarAsync(new TransferirCommand(pedido)); }
        finally { _escrita.ChangeTracker.Clear(); }

        r.IsSuccess.Should().BeTrue(Erros(r));
        var movimentos = await Movimentos();
        movimentos.Should().HaveCount(2);
        movimentos[0].Should().Be(new MovimentoLinha(PrimeiroMovimento, Caixa, _operacao.IdOperacao, D05, (int)NaturezaTipo.Devedora, 30m,
            (int)ProcessoOrigem.CaixaBanco, PrimeiroMovimento, Usuario));
        movimentos[1].Should().Be(new MovimentoLinha(PrimeiroMovimento + 1, Caixa2, _operacao.IdOperacao, D05, (int)NaturezaTipo.Credora, 30m,
            (int)ProcessoOrigem.CaixaBanco, PrimeiroMovimento + 1, Usuario));
        (await Historico(PrimeiroMovimento + 1)).Should().Be("T06C TRANSFERENCIA");
        (await SaldoDe(Caixa)).Should().Be(-30m);
        (await SaldoDe(Caixa2)).Should().Be(30m);
    }

    [Fact]
    public async Task Falha_no_destino_da_transferencia_desfaz_a_origem()
    {
        var pedido = new PedidoTransferencia(AcaoTransferencia.Caixas, D05, 30m, Caixa, _operacao.IdOperacao, Caixa2, _operacao.IdOperacao,
            "T06C TRANSFERENCIA");
        // O sequencial do destino falha: a origem já foi gravada no savepoint do handler
        var gerador = new Mock<IGeradorSequencial>();
        gerador.SetupSequence(x => x.ProximoAsync(It.IsAny<string>(), SequencialTipo.Filial, It.IsAny<CancellationToken>()))
            .ReturnsAsync(PrimeiroMovimento)
            .ThrowsAsync(new InvalidOperationException("falha simulada no destino"));
        var saldoAntes = await SaldoDe(Caixa);

        var acao = async () =>
        {
            try { await Transferencia(gerador.Object).ExecutarAsync(new TransferirCommand(pedido)); }
            finally { _escrita.ChangeTracker.Clear(); }
        };

        await acao.Should().ThrowAsync<InvalidOperationException>().WithMessage("falha simulada no destino");
        (await Movimentos()).Should().BeEmpty();
        (await SaldoDe(Caixa)).Should().Be(saldoAntes);
    }
}
