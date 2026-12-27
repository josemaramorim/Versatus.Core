using Versatus.Framework.Context;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;

namespace Versatus.GestaoFinanceira.Application.Handlers.Movimentos;

/// <param name="Data">Data a partir da qual recalcular; null = todo o período.</param>
/// <param name="IdCaixaBanco">Caixa/banco específico; null ou 0 = nenhum.</param>
/// <param name="TodasContasCaixa">"Todas contas caixa".</param>
/// <param name="TodosContasBanco">"Todos contas banco".</param>
public sealed record RecalcularSaldoCaixaBancoCommand(DateTime? Data, int? IdCaixaBanco, bool TodasContasCaixa, bool TodosContasBanco);

// Origem: FRecalculoSaldoFinanceiro.cs:ExecutarRecalculoFinanceiro (41) → SaldoManager.RecalcularSaldoFinanceiro
// (338-358: uma transação própria; qualquer falha desfaz tudo). Cobre (E5-T06a): OP-E5-44 (VAL-E5-98..100 da E5-T04b2).

/// <summary>Recálculo do saldo do caixa/banco pela tela (OP-E5-44 → OP-E5-13).</summary>
public sealed class RecalcularSaldoCaixaBancoHandler(SaldoCaixaBancoPersistencia persistencia, ISaldoCaixaBancoGravacao gravacao,
    IContextoExecucao contexto)
{
    public const string MsgConcluido = "Processo concluído com sucesso.";

    public async Task<Result<string>> ExecutarAsync(RecalcularSaldoCaixaBancoCommand comando, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var validacao = RecalculoSaldoFinanceiroValidador.Validar(comando.Data, DateTime.Today, comando.IdCaixaBanco,
            comando.TodasContasCaixa, comando.TodosContasBanco);
        if (!validacao.IsValid)
            return Result<string>.Fail([.. validacao.Errors]);

        // htFiltro: Data (MinValue = sem data), IdCaixaBanco, TodoCaixa, TodoBanco
        var data = comando.Data is { } d && d > DateTime.MinValue ? d : (DateTime?)null;
        var idCaixaBanco = comando.IdCaixaBanco is not null and not 0 ? comando.IdCaixaBanco : null;
        var filtro = new FiltroRecalculoSaldo(data, idCaixaBanco, comando.TodasContasCaixa, comando.TodosContasBanco);

        await using var transacao = await gravacao.IniciarTransacaoAsync(cancellationToken);
        await persistencia.RecalcularAsync(contexto.IdFilial, filtro, cancellationToken);
        await transacao.CommitAsync(cancellationToken);

        return Result<string>.Ok(MsgConcluido);
    }
}
