using Versatus.Framework.Context;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Application.Handlers.Movimentos;

/// <summary>Um movimento da lista da conciliação: marcado = conciliar, desmarcado = desconciliar (Q18).</summary>
public sealed record MovimentoConciliacao(int IdMovimentoFinanceiro, bool Marcado);

/// <summary>OP-E5-04: um movimento.</summary>
public sealed record ConciliarMovimentoCommand(int IdMovimentoFinanceiro, bool Marcado, DateTime? DataConciliacao);

/// <summary>OP-E5-41: a lista da tela de conciliação bancária.</summary>
public sealed record ConciliarMovimentosCommand(int? IdCaixaBanco, DateTime? DataConciliacao, IReadOnlyList<MovimentoConciliacao>? Movimentos);

/// <summary>OP-E5-39: o pedido da tela de transferência (VAL-E5-63..83) e a confirmação do saldo (VAL-E5-26).</summary>
public sealed record TransferirCommand(PedidoTransferencia Pedido, string? Documento = null, bool ConfirmarSaldo = false, bool RateioInformado = false);

public sealed record TransferenciaRealizada(MovimentoFinanceiro Origem, MovimentoFinanceiro Destino);

// Origem: FConciliacaoBancaria.cs (PersistirConciliacao 120-144) + MovimentoFinanceiro.cs (PersistirConciliacao
// 2027-2061). Cobre (E5-T06c): OP-E5-04, OP-E5-41. 1 handler = 1 transação: os movimentos da lista e o saldo do
// caixa/banco; qualquer falha desfaz todos.
public sealed class ConciliarMovimentoHandler(ConciliacaoBancariaService conciliacao, MovimentoFinanceiroPersistencia persistencia,
    SaldoCaixaBancoPersistencia saldo, IMovimentoFinanceiroRepository repository, IContextoExecucao contexto)
{
    /// <summary>
    /// Um movimento só: a mesma gravação da lista, com a conta do próprio movimento (filtros VAL-E5-87/88).
    /// </summary>
    public async Task<Result<IReadOnlyList<MovimentoFinanceiro>>> ExecutarAsync(ConciliarMovimentoCommand comando,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var movimento = await repository.ObterAsync(comando.IdMovimentoFinanceiro, contexto.IdFilial, cancellationToken);
        if (movimento is null)
            return Result<IReadOnlyList<MovimentoFinanceiro>>.Fail(new ValidationError(nameof(MovimentoFinanceiro.IdMovimentoFinanceiro),
                MovimentoFinanceiroService.MsgNaoEncontrado));

        return await ExecutarLoteAsync(new ConciliarMovimentosCommand(movimento.IdCaixaBanco, comando.DataConciliacao,
            [new MovimentoConciliacao(comando.IdMovimentoFinanceiro, comando.Marcado)]), cancellationToken);
    }

    public async Task<Result<IReadOnlyList<MovimentoFinanceiro>>> ExecutarLoteAsync(ConciliarMovimentosCommand comando,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var filtro = await conciliacao.ValidarFiltroAsync(comando.IdCaixaBanco, comando.DataConciliacao, cancellationToken);   // VAL-E5-86..88
        if (!filtro.IsValid)
            return Result<IReadOnlyList<MovimentoFinanceiro>>.Fail([.. filtro.Errors]);

        var ids = comando.Movimentos?.Select(m => m.IdMovimentoFinanceiro).ToList();
        var lista = ConciliacaoBancariaService.ValidarLista(ids);                                                            // VAL-E5-90
        if (!lista.IsValid)
            return Result<IReadOnlyList<MovimentoFinanceiro>>.Fail([.. lista.Errors]);

        var data = comando.DataConciliacao!.Value;
        var gravados = new List<MovimentoFinanceiro>();

        await using var transacao = await repository.IniciarTransacaoAsync(cancellationToken);
        var acumulador = new AcumuladorSaldoCaixa();
        foreach (var item in comando.Movimentos!)
        {
            // A lista da tela só tem movimentos da conta filtrada
            var movimento = await repository.ObterParaEdicaoAsync(item.IdMovimentoFinanceiro, contexto.IdFilial, cancellationToken);
            if (movimento is null || movimento.IdCaixaBanco != comando.IdCaixaBanco)
                return Result<IReadOnlyList<MovimentoFinanceiro>>.Fail(new ValidationError(nameof(MovimentoFinanceiro.IdMovimentoFinanceiro),
                    MovimentoFinanceiroService.MsgNaoEncontrado));   // sem commit: o Dispose desfaz

            var conciliado = await persistencia.ConciliarAsync(movimento, item.Marcado, data, acumulador, cancellationToken);
            if (!conciliado.IsValid)
                return Result<IReadOnlyList<MovimentoFinanceiro>>.Fail([.. conciliado.Errors]);
            gravados.Add(movimento);
        }

        await saldo.PersistirAsync(acumulador, cancellationToken);
        await transacao.CommitAsync(cancellationToken);
        return Result<IReadOnlyList<MovimentoFinanceiro>>.Ok(gravados);
    }
}

// Origem: FTransferenciaContas.cs (ExecutarTransferencia 297-402, ValidarTransferencia 230-292, PersistirTransferencia
// 201-225) + MovimentoFinanceiro.cs (AssimilarTransferenciaDestino 1987-2000). Cobre (E5-T06c): OP-E5-07, OP-E5-39.
// 1 handler = 1 transação: a origem e, só se ela gravou, o destino (Q19); qualquer falha desfaz os dois.
public sealed class TransferirHandler(TransferenciaContasService transferencia, MovimentoFinanceiroService servico,
    MovimentoFinanceiroPersistencia persistencia, SaldoCaixaBancoPersistencia saldo, IMovimentoFinanceiroRepository repository)
{
    public async Task<Result<TransferenciaRealizada>> ExecutarAsync(TransferirCommand comando, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        ArgumentNullException.ThrowIfNull(comando.Pedido);
        var pedido = comando.Pedido;

        var valido = await transferencia.ValidarAsync(pedido, cancellationToken);                                       // VAL-E5-63..83
        if (!valido.IsValid)
            return Result<TransferenciaRealizada>.Fail([.. valido.Errors]);

        // Os binders da tela: caixa/banco e operação pelos setters (OP-E5-05), o restante digitado
        var origem = await MontarAsync(pedido.IdCaixaBancoOrigem, pedido.IdOperacaoOrigem, cancellationToken);
        if (!origem.IsSuccess)
            return Result<TransferenciaRealizada>.Fail([.. origem.Errors]);
        var mfDe = origem.Value!;
        mfDe.DataMovimento = pedido.Data!.Value;
        mfDe.Valor = pedido.Valor;
        mfDe.Documento = comando.Documento;
        mfDe.Historico = pedido.Historico;

        var confirmacao = await LancamentoManual.ValidarValorMovtoAsync(servico, mfDe, comando.ConfirmarSaldo, cancellationToken);   // VAL-E5-26
        if (!confirmacao.IsValid)
            return Result<TransferenciaRealizada>.Fail([.. confirmacao.Errors]);

        var natureza = await servico.AlterarNaturezaAsync(mfDe, NaturezaTipo.Devedora, cancellationToken);
        if (!natureza.IsSuccess)
            return Result<TransferenciaRealizada>.Fail([.. natureza.Errors]);

        var destino = await MontarAsync(pedido.IdCaixaBancoDestino, pedido.IdOperacaoDestino, cancellationToken);
        if (!destino.IsSuccess)
            return Result<TransferenciaRealizada>.Fail([.. destino.Errors]);
        var mfPara = destino.Value!;
        var assimilado = await AssimilarTransferenciaDestinoAsync(mfPara, mfDe, cancellationToken);
        if (!assimilado.IsValid)
            return Result<TransferenciaRealizada>.Fail([.. assimilado.Errors]);

        await using var transacao = await repository.IniciarTransacaoAsync(cancellationToken);
        var acumulador = new AcumuladorSaldoCaixa();
        var gravouOrigem = await persistencia.GravarAsync(mfDe, ControleSaldoMovimento.Novo(), persistido: false, acumulador,
            new GravacaoMovimentoOpcoes(comando.RateioInformado, TransferenciaTipo.Origem), cancellationToken);
        if (!gravouOrigem.IsValid)
            return Result<TransferenciaRealizada>.Fail([.. gravouOrigem.Errors]);   // sem commit: o Dispose desfaz

        var gravouDestino = await persistencia.GravarAsync(mfPara, ControleSaldoMovimento.Novo(), persistido: false, acumulador,
            new GravacaoMovimentoOpcoes(comando.RateioInformado, TransferenciaTipo.Destino), cancellationToken);
        if (!gravouDestino.IsValid)
            return Result<TransferenciaRealizada>.Fail([.. gravouDestino.Errors]);  // desfaz também a origem

        await saldo.PersistirAsync(acumulador, cancellationToken);
        await transacao.CommitAsync(cancellationToken);
        return Result<TransferenciaRealizada>.Ok(new TransferenciaRealizada(mfDe, mfPara));
    }

    /// <summary>
    /// OP-E5-07 — AssimilarTransferenciaDestino (1987-2000): data, valor, documento e histórico da origem (o histórico
    /// direto no campo, sem o setter), natureza Credora. O rateio da origem é porta pendente (MOD-02): o pedido com
    /// rateio já é recusado na gravação (VAL-E5-20).
    /// </summary>
    public async Task<ValidationResult> AssimilarTransferenciaDestinoAsync(MovimentoFinanceiro destino, MovimentoFinanceiro origem,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destino);
        ArgumentNullException.ThrowIfNull(origem);

        destino.DataMovimento = origem.DataMovimento;
        destino.Valor = origem.Valor;
        destino.Documento = origem.Documento;
        destino.Historico = origem.Historico;
        var natureza = await servico.AlterarNaturezaAsync(destino, NaturezaTipo.Credora, cancellationToken);
        return natureza.IsSuccess ? ValidationResult.Ok() : ValidationResult.Fail([.. natureza.Errors]);
    }

    private async Task<Result<MovimentoFinanceiro>> MontarAsync(int idCaixaBanco, int idOperacao, CancellationToken cancellationToken)
    {
        var movimento = await servico.NovoAsync(ProcessoOrigem.CaixaBanco, cancellationToken);
        movimento.IdSituacao = SituacaoMovimento.Normal;
        await persistencia.AplicarPeriodoNovoAsync(movimento, cancellationToken);

        var caixa = await servico.AlterarCaixaBancoAsync(movimento, idCaixaBanco, cancellationToken);
        if (!caixa.IsSuccess)
            return caixa;
        return await servico.AlterarOperacaoAsync(movimento, idOperacao, cancellationToken);
    }
}
