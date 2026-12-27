using Microsoft.EntityFrameworkCore.Storage;
using Versatus.Framework.Repositories;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Movimentos;

namespace Versatus.GestaoFinanceira.Domain.Repositories;

// Origem: servidor/objeto de negócio/gestao.financeira/MovimentoFinanceiro.cs (legado). Tabela: FINMOVIMENTO
// (PK IDFINMOVIMENTO + IDGLOFILIAL, trigger TRGFINMOVIMENTOSALDOCAIXABANCO) — E5-T04b1.
public interface IMovimentoFinanceiroRepository : IRepositorio<MovimentoFinanceiro>
{
    /// <summary>Uma transação = uma operação (Artigo VII.6); o handler confirma (E5-T06b).</summary>
    Task<IDbContextTransaction> IniciarTransacaoAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Rateio gravado do movimento (FINMOVIMENTORATEIO com a origem do movimento — RateioMovto.PermitePersistirRateio).
    /// Até o rateio do MOD-02 migrar, alterar com rateio a regravar e excluir com rateio são recusados (E5-T06b).
    /// </summary>
    Task<bool> ExisteRateioAsync(MovimentoFinanceiro movimento, CancellationToken cancellationToken = default);

    Task<MovimentoFinanceiro?> ObterAsync(int idMovimentoFinanceiro, int idFilial, CancellationToken cancellationToken = default);

    Task<MovimentoFinanceiro?> ObterParaEdicaoAsync(int idMovimentoFinanceiro, int idFilial, CancellationToken cancellationToken = default);

    /// <summary>Conciliados na data (FConciliacaoBancaria.Filtrar 169-175, OP-E5-42): situação Normal, ordem por id.</summary>
    Task<IReadOnlyList<MovimentoFinanceiro>> ListarConciliadosAsync(int idFilial, int idCaixaBanco, DateTime dataConciliacao,
        CancellationToken cancellationToken = default);

    /// <summary>A conciliar (FConciliacaoBancaria.FiltrarAdicionar 251-286, OP-E5-42): situação Normal, ordem por data e id.</summary>
    Task<IReadOnlyList<MovimentoFinanceiro>> ListarAConciliarAsync(int idFilial, FiltroMovimentoAConciliarDto filtro,
        CancellationToken cancellationToken = default);
}
