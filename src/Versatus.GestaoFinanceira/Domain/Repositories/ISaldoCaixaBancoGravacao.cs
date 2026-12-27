using Microsoft.EntityFrameworkCore.Storage;
using Versatus.GestaoFinanceira.Domain.Bancos;
using Versatus.GestaoFinanceira.Domain.Services;

namespace Versatus.GestaoFinanceira.Domain.Repositories;

/// <summary>
/// Gravação do saldo do caixa/banco no banco (E5-T06a): os comandos SQL do legado (acesso.global/Saldo/SaldoItem.cs e
/// Helpers/SaldoCaixaHelper.cs), sempre pelo contexto de ESCRITA — dentro da transação do handler, que enxerga o que a
/// própria transação já gravou. Os valores vão por parâmetro (sem o texto do legado, DÚVIDA-E5-4).
/// </summary>
public interface ISaldoCaixaBancoGravacao
{
    /// <summary>Uma transação = uma operação (Artigo VII.6); o handler confirma.</summary>
    Task<IDbContextTransaction> IniciarTransacaoAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// SaldoItem.PersistirData (71-91): <c>UPDATE {tabela} SET col = col + v, … WHERE IdGloFilial = f AND IdFinCaixaBanco = c
    /// [AND DATASALDO = d]</c>. Devolve as linhas alteradas.
    /// </summary>
    Task<int> SomarNaDataAsync(ItemSaldoCaixa item, IReadOnlyDictionary<string, decimal> valores, CancellationToken cancellationToken = default);

    /// <summary>SaldoItem.PersistirDatasPosteriores (96-105): o mesmo UPDATE com <c>DATASALDO &gt; d</c>.</summary>
    Task SomarNasDatasPosterioresAsync(ItemSaldoCaixa item, IReadOnlyDictionary<string, decimal> saldos, CancellationToken cancellationToken = default);

    /// <summary>SaldoItem.InserirSaldoItem (39-53): a última linha de FINSALDOCAIXABANCO do caixa com data menor que a do item.</summary>
    Task<SaldoCaixaBanco?> ObterLinhaAnteriorAsync(int idFilial, int idCaixaBanco, DateTime data, CancellationToken cancellationToken = default);

    /// <summary>INSERT INTO FINSALDOCAIXABANCO (InsertSaldo 760-776 e AddSaldoCaixaBanco 935-948).</summary>
    Task InserirLinhaAsync(SaldoCaixaBanco linha, CancellationToken cancellationToken = default);

    /// <summary>GetSaldosPersistidos (1059-1127): vazio quando o recálculo não tem data.</summary>
    Task<IReadOnlyList<SaldoPersistidoRecalculo>> ListarSaldosPersistidosAsync(int idFilial, FiltroRecalculoSaldo filtro,
        CancellationToken cancellationToken = default);

    /// <summary>ZerarSaldoFinanceiro (1132-1190).</summary>
    Task ZerarSaldoFinanceiroAsync(int idFilial, FiltroRecalculoSaldo filtro, CancellationToken cancellationToken = default);

    /// <summary>GetFiltroRecalculoSaldo (953-1010): as linhas somadas, na ordem do ORDER BY do legado.</summary>
    Task<IReadOnlyList<LinhaMovimentoRecalculo>> ListarMovimentosRecalculoAsync(int idFilial, FiltroRecalculoSaldo filtro,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// UpdateSaldoCaixaBanco (880-908): <c>UPDATE FINCAIXABANCO SET SALDO</c> e, se a conta não for Caixa,
    /// <c>UPDATE FINCONTABANCARIA SET CREDITOPENDENTE, DEBITOPENDENTE, CHEQUEPENDENTE</c> com o cheque pendente lido
    /// por GetValorChequePendenteContaBancaria (913-930).
    /// </summary>
    Task AtualizarCaixaBancoAsync(int idFilial, AtualizarCaixaBanco passo, CancellationToken cancellationToken = default);
}

/// <summary>Os filtros da tela de recálculo (htFiltro de FRecalculoSaldoFinanceiro: Data, IdCaixaBanco, TodoCaixa, TodoBanco).</summary>
/// <param name="Data">null = sem data (DateTime.MinValue no legado).</param>
/// <param name="IdCaixaBanco">null = nenhum caixa/banco específico.</param>
public sealed record FiltroRecalculoSaldo(DateTime? Data, int? IdCaixaBanco, bool TodoCaixa, bool TodoBanco)
{
    /// <summary>allContas = (!caixaAll &amp;&amp; !bancoAll) — ExecutarRecalculoSaldoFinanceiro:1205.</summary>
    public bool TodasContas => !TodoCaixa && !TodoBanco;
}
