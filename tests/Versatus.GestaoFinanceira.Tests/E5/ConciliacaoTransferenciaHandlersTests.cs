using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Handlers.Movimentos;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.Bancos;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.GestaoFinanceira.Infrastructure.Repositories;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E5;

/// <summary>
/// E5-T06c — conciliação e transferência (matriz-rot.md#E5): OP-E5-04 (um movimento), OP-E5-41 (a lista da tela,
/// VAL-E5-86..88, 90), a recusa da Q27 (desconciliar sem a data anterior), OP-E5-07 (o destino copia a origem) e
/// OP-E5-39 (os dois movimentos da transferência, VAL-E5-63..83 e VAL-E5-26). O rollback da lista e do segundo
/// movimento da transferência fica no teste BancoReal (o InMemory não tem transação).
/// </summary>
public sealed partial class MovimentoHandlersTests
{
    private const int Caixa2 = 3;
    private const int Cofre = 4;
    private static readonly DateTime DataConciliacao = new(2026, 12, 22);
    private static readonly DateTime DataAnterior = new(2026, 12, 21);

    private ConciliarMovimentoHandler Conciliar()
    {
        var servico = Servico();
        return new ConciliarMovimentoHandler(new ConciliacaoBancariaService(_repositorio, _bloqueio.Object, _contexto.Object),
            Persistencia(servico), Saldo(), _repositorio, _contexto.Object);
    }

    private TransferirHandler Transferir()
    {
        var servico = Servico();
        var transferencia = new TransferenciaContasService(new CaixaBancoRepository(_context, _readContext),
            new ContaBancariaRepository(_context, _readContext), _caixaService.Object, _cadastro.Object, _periodos.Object, _contexto.Object);
        return new TransferirHandler(transferencia, servico, Persistencia(servico), Saldo(), _repositorio);
    }

    private async Task<MovimentoFinanceiro> GravadoNoBanco(int id, bool conciliado = false, DateTime? dataConciliacao = null, decimal valor = 40m)
    {
        var m = await Gravado(id, Banco, valor, operacao: OpBanco);
        if (conciliado || dataConciliacao is not null)
        {
            var linha = await _context.MovimentosFinanceiros.SingleAsync(x => x.IdMovimentoFinanceiro == id);
            linha.Conciliado = conciliado;
            linha.DataConciliacao = dataConciliacao;
            await _context.SaveChangesAsync();
            _context.ChangeTracker.Clear();
        }
        return m;
    }

    private async Task Caixas()
    {
        _context.CaixasBanco.AddRange(
            new CaixaBanco { IdCaixaBanco = Caixa2, IdFilial = Filial, Descricao = "CAIXA 2", TipoConta = ContaTipo.Caixa, Ativo = true, TipoContaCaixa = TipoContaCaixa.Normal },
            new CaixaBanco { IdCaixaBanco = Cofre, IdFilial = Filial, Descricao = "COFRE", TipoConta = ContaTipo.Caixa, Ativo = true, TipoContaCaixa = TipoContaCaixa.Cofre });
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
    }

    private static PedidoTransferencia Pedido(AcaoTransferencia acao = AcaoTransferencia.Caixas, decimal valor = 50m, int origem = Caixa,
        int destino = Caixa2, string? historico = "TRANSFERENCIA") => new(acao, Data, valor, origem, OpCaixa, destino, OpCaixa, historico);

    private IEnumerable<(ItemSaldoCaixa Item, IReadOnlyDictionary<string, decimal> Valores)> SaldosDo(SaldoCaixaTipo tipo)
        => _saldos.Where(s => s.Item.Tipo == tipo);

    // ---- OP-E5-04: um movimento ---------------------------------------------------------------------------

    [Fact]
    public async Task OP_E5_04_conciliar_grava_as_colunas_da_conciliacao_e_o_saldo_conciliado_na_data()
    {
        await GravadoNoBanco(60);

        var r = await Conciliar().ExecutarAsync(new ConciliarMovimentoCommand(60, Marcado: true, DataConciliacao));

        r.IsSuccess.Should().BeTrue();
        var gravado = await Ler(60);
        gravado!.Conciliado.Should().BeTrue();
        gravado.DataConciliacao.Should().Be(DataConciliacao);
        gravado.DataEfetivacaoConciliacao.Should().Be(DateTime.Today);
        gravado.HoraEfetivacaoConciliacao.Should().NotBeNull();
        gravado.IdUsuarioEfetivacaoConciliacao.Should().Be(Usuario);
        gravado.DataDesconciliacao.Should().BeNull();
        gravado.Historico.Should().Be("LANCAMENTO");                                       // só as colunas da conciliação

        // ExecutarPersistirSaldo: só o saldo conciliado (o valor não mudou) e os pendentes da conta (operação Banco sem LancaConciliado)
        SaldosDo(SaldoCaixaTipo.Conciliacao).Should().ContainSingle().Which.Item.Data.Should().Be(DataConciliacao);
        SaldosDo(SaldoCaixaTipo.ContaBanco).Should().ContainSingle().Which.Item.Data.Should().Be(Data);
        SaldosDo(SaldoCaixaTipo.Caixa).Should().BeEmpty();
        SaldosDo(SaldoCaixaTipo.SaldoCaixa).Should().BeEmpty();
    }

    [Fact]
    public async Task OP_E5_04_desconciliar_limpa_a_data_grava_a_desconciliacao_e_estorna_na_data_anterior()
    {
        await GravadoNoBanco(61, conciliado: true, dataConciliacao: DataAnterior);

        var r = await Conciliar().ExecutarAsync(new ConciliarMovimentoCommand(61, Marcado: false, DataConciliacao));

        r.IsSuccess.Should().BeTrue();
        var gravado = await Ler(61);
        gravado!.Conciliado.Should().BeFalse();
        gravado.DataConciliacao.Should().BeNull();                                       // DATACONCILIACAO = NULL
        gravado.DataDesconciliacao.Should().Be(DateTime.Today);
        gravado.HoraDesconciliacao.Should().NotBeNull();
        gravado.IdUsuarioDesconciliacao.Should().Be(Usuario);

        // DataConciliacaoAnterior = DataConciliacao gravada (2039): o item de conciliação é o da data anterior
        SaldosDo(SaldoCaixaTipo.Conciliacao).Should().ContainSingle().Which.Item.Data.Should().Be(DataAnterior);
    }

    [Fact]
    public async Task Q27_desconciliar_sem_a_data_da_conciliacao_anterior_e_recusado_sem_gravar()
    {
        await GravadoNoBanco(62, conciliado: true, dataConciliacao: null);

        var r = await Conciliar().ExecutarAsync(new ConciliarMovimentoCommand(62, Marcado: false, DataConciliacao));

        Mensagem(r).Should().Be(MovimentoFinanceiroPersistencia.MsgDesconciliarSemDataAnterior);
        (await Ler(62))!.Conciliado.Should().BeTrue();
        _saldos.Should().BeEmpty();
    }

    [Fact]
    public async Task Q27_a_gravacao_do_movimento_tambem_recusa_o_desconciliado_sem_data_anterior()
    {
        await GravadoNoBanco(63, conciliado: true, dataConciliacao: DataAnterior);
        var gravado = (await _repositorio.ObterParaEdicaoAsync(63, Filial))!;
        var controle = ControleSaldoMovimento.Carregado(gravado);          // sem DataConciliacaoAnterior: só a conciliação a preenche
        gravado.Conciliado = false;

        var r = await Persistencia(Servico()).GravarAsync(gravado, controle, persistido: true, new AcumuladorSaldoCaixa());

        r.IsValid.Should().BeFalse();
        r.Errors.Single().Mensagem.Should().Be(MovimentoFinanceiroPersistencia.MsgDesconciliarSemDataAnterior);
        (await Ler(63))!.Conciliado.Should().BeTrue();
    }

    [Fact]
    public async Task OP_E5_04_estado_igual_ao_gravado_nao_grava_nem_mexe_no_saldo()
    {
        await GravadoNoBanco(64, conciliado: true, dataConciliacao: DataAnterior);

        var r = await Conciliar().ExecutarAsync(new ConciliarMovimentoCommand(64, Marcado: true, DataConciliacao));

        r.IsSuccess.Should().BeTrue();
        (await Ler(64))!.DataConciliacao.Should().Be(DataAnterior);       // conciliadoCarregado == conciliado: return
        _saldos.Should().BeEmpty();
    }

    [Fact]
    public async Task OP_E5_04_movimento_inexistente_e_recusado()
    {
        var r = await Conciliar().ExecutarAsync(new ConciliarMovimentoCommand(999, Marcado: true, DataConciliacao));

        Mensagem(r).Should().Be(MovimentoFinanceiroService.MsgNaoEncontrado);
    }

    // ---- OP-E5-41: a lista da tela ----------------------------------------------------------------------

    [Fact]
    public async Task OP_E5_41_lista_concilia_os_marcados_e_desconcilia_os_desmarcados_numa_transacao()
    {
        await GravadoNoBanco(70);
        await GravadoNoBanco(71, conciliado: true, dataConciliacao: DataAnterior);

        var r = await Conciliar().ExecutarLoteAsync(new ConciliarMovimentosCommand(Banco, DataConciliacao,
            [new MovimentoConciliacao(70, true), new MovimentoConciliacao(71, false)]));

        r.IsSuccess.Should().BeTrue();
        r.Value.Should().HaveCount(2);
        (await Ler(70))!.Conciliado.Should().BeTrue();
        (await Ler(71))!.Conciliado.Should().BeFalse();
        SaldosDo(SaldoCaixaTipo.Conciliacao).Select(s => s.Item.Data).Should().BeEquivalentTo([DataConciliacao, DataAnterior]);
    }

    [Fact]
    public async Task VAL_E5_86_lista_sem_conta_e_recusada()
    {
        var r = await Conciliar().ExecutarLoteAsync(new ConciliarMovimentosCommand(null, DataConciliacao, [new MovimentoConciliacao(70, true)]));

        Mensagem(r).Should().Be(ConciliacaoBancariaService.MsgContaObrigatoria);
    }

    [Fact]
    public async Task VAL_E5_87_lista_sem_data_e_recusada()
    {
        var r = await Conciliar().ExecutarLoteAsync(new ConciliarMovimentosCommand(Banco, null, [new MovimentoConciliacao(70, true)]));

        Mensagem(r).Should().Be(ConciliacaoBancariaService.MsgDataObrigatoria);
    }

    [Fact]
    public async Task VAL_E5_88_data_bloqueada_e_recusada()
    {
        _bloqueio.Setup(x => x.ValidarAsync(ConciliacaoBancariaService.RotuloDataBloqueio, DataConciliacao, It.IsAny<CancellationToken>()))
            .ReturnsAsync("DATA BLOQUEADA");

        var r = await Conciliar().ExecutarLoteAsync(new ConciliarMovimentosCommand(Banco, DataConciliacao, [new MovimentoConciliacao(70, true)]));

        Mensagem(r).Should().Be("DATA BLOQUEADA");
    }

    [Fact]
    public async Task VAL_E5_90_lista_vazia_e_recusada()
    {
        var r = await Conciliar().ExecutarLoteAsync(new ConciliarMovimentosCommand(Banco, DataConciliacao, []));

        Mensagem(r).Should().Be(ConciliacaoBancariaService.MsgListaVazia);
    }

    [Fact]
    public async Task OP_E5_41_movimento_de_outra_conta_e_recusado()
    {
        await Gravado(72, Caixa);

        var r = await Conciliar().ExecutarLoteAsync(new ConciliarMovimentosCommand(Banco, DataConciliacao, [new MovimentoConciliacao(72, true)]));

        Mensagem(r).Should().Be(MovimentoFinanceiroService.MsgNaoEncontrado);
        (await Ler(72))!.Conciliado.Should().BeFalse();
    }

    // ---- OP-E5-39 / OP-E5-07: transferência ---------------------------------------------------------------

    [Fact]
    public async Task OP_E5_39_transferencia_grava_a_origem_devedora_e_o_destino_credor_com_o_saldo_dos_dois()
    {
        await Caixas();

        var r = await Transferir().ExecutarAsync(new TransferirCommand(Pedido(), Documento: "DOC-T"));

        r.IsSuccess.Should().BeTrue(string.Join(" | ", r.Errors.Select(e => e.Mensagem)));
        var origem = await Ler(PrimeiroSequencial);
        var destino = await Ler(PrimeiroSequencial + 1);                   // a origem grava primeiro (Q19)
        origem!.IdCaixaBanco.Should().Be(Caixa);
        origem.IdNatureza.Should().Be(NaturezaTipo.Devedora);
        destino!.IdCaixaBanco.Should().Be(Caixa2);
        destino.IdNatureza.Should().Be(NaturezaTipo.Credora);
        foreach (var m in new[] { origem, destino })
        {
            m.DataMovimento.Should().Be(Data);
            m.Valor.Should().Be(50m);
            m.Documento.Should().Be("DOC-T");
            m.Historico.Should().Be("TRANSFERENCIA");                       // o histórico do pedido, não o padrão da operação
            m.IdProcessoOrigem.Should().Be(ProcessoOrigem.CaixaBanco);
            m.IdSituacao.Should().Be(SituacaoMovimento.Normal);
        }

        SaldosDo(SaldoCaixaTipo.Caixa).Where(s => s.Item.IdCaixaBanco == Caixa).Sum(s => s.Valores[SaldoCaixaBancoCalculo.Saldo]).Should().Be(-50m);
        SaldosDo(SaldoCaixaTipo.Caixa).Where(s => s.Item.IdCaixaBanco == Caixa2).Sum(s => s.Valores[SaldoCaixaBancoCalculo.Saldo]).Should().Be(50m);
    }

    [Fact]
    public async Task VAL_E5_68_transferencia_recusada_na_validacao_nao_grava_nada()
    {
        await Caixas();

        var r = await Transferir().ExecutarAsync(new TransferirCommand(Pedido(valor: 0m)));

        Mensagem(r).Should().Be(TransferenciaContasService.MsgValor);
        (await _readContext.MovimentosFinanceiros.CountAsync()).Should().Be(0);
        _saldos.Should().BeEmpty();
    }

    [Fact]
    public async Task VAL_E5_69_transferencia_entre_o_mesmo_caixa_e_recusada()
    {
        await Caixas();

        var r = await Transferir().ExecutarAsync(new TransferirCommand(Pedido(destino: Caixa)));

        Mensagem(r).Should().Be(string.Format(TransferenciaContasService.MsgOrigemDestinoIguais, TransferenciaContasService.TextoEntreCaixas));
        (await _readContext.MovimentosFinanceiros.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task VAL_E5_26_transferencia_acima_do_saldo_sem_confirmacao_devolve_o_pedido()
    {
        await Caixas();
        SaidaComSaldo(5m);

        var r = await Transferir().ExecutarAsync(new TransferirCommand(Pedido(AcaoTransferencia.CaixaCofre, 30m, destino: Cofre)));

        r.IsSuccess.Should().BeFalse();
        r.Errors.Single().Campo.Should().Be(LancamentoManual.CampoConfirmarSaldo);
        r.Errors.Single().Mensagem.Should().Be(
            "O valor informado (30,00) é maior que o saldo disponível (5,00) do período.\r\nDeseja efetuar realmente este movimento ?");
        (await _readContext.MovimentosFinanceiros.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task VAL_E5_20_transferencia_com_rateio_informado_e_recusada()
    {
        await Caixas();

        var r = await Transferir().ExecutarAsync(new TransferirCommand(Pedido(), RateioInformado: true));

        r.IsSuccess.Should().BeFalse();
        (await _readContext.MovimentosFinanceiros.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task OP_E5_07_destino_copia_data_valor_documento_e_historico_e_fica_credor()
    {
        var origem = new MovimentoFinanceiro
        {
            DataMovimento = Data, Valor = 12.34m, Documento = "D1", Historico = "H1", IdNatureza = NaturezaTipo.Devedora,
        };
        var destino = new MovimentoFinanceiro { IdCaixaBanco = Caixa2, IdOperacao = OpCaixa, Historico = "PADRAO", IdNatureza = NaturezaTipo.Devedora };

        var r = await Transferir().AssimilarTransferenciaDestinoAsync(destino, origem);

        r.IsValid.Should().BeTrue();
        destino.DataMovimento.Should().Be(Data);
        destino.Valor.Should().Be(12.34m);
        destino.Documento.Should().Be("D1");
        destino.Historico.Should().Be("H1");
        destino.IdNatureza.Should().Be(NaturezaTipo.Credora);
        destino.IdCaixaBanco.Should().Be(Caixa2);
    }
}
