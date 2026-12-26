using Versatus.Framework.Repositories;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Movimentos;

namespace Versatus.GestaoFinanceira.Domain.Repositories;

// Origem: servidor/objeto de negócio/gestao.financeira/MovimentoFinanceiro.cs (legado). Tabela: FINMOVIMENTO
// (PK IDFINMOVIMENTO + IDGLOFILIAL, trigger TRGFINMOVIMENTOSALDOCAIXABANCO) — E5-T04b1.
public interface IMovimentoFinanceiroRepository : IRepositorio<MovimentoFinanceiro>
{
    Task<MovimentoFinanceiro?> ObterAsync(int idMovimentoFinanceiro, int idFilial, CancellationToken cancellationToken = default);

    Task<MovimentoFinanceiro?> ObterParaEdicaoAsync(int idMovimentoFinanceiro, int idFilial, CancellationToken cancellationToken = default);

    /// <summary>Conciliados na data (FConciliacaoBancaria.Filtrar 169-175, OP-E5-42): situação Normal, ordem por id.</summary>
    Task<IReadOnlyList<MovimentoFinanceiro>> ListarConciliadosAsync(int idFilial, int idCaixaBanco, DateTime dataConciliacao,
        CancellationToken cancellationToken = default);

    /// <summary>A conciliar (FConciliacaoBancaria.FiltrarAdicionar 251-286, OP-E5-42): situação Normal, ordem por data e id.</summary>
    Task<IReadOnlyList<MovimentoFinanceiro>> ListarAConciliarAsync(int idFilial, FiltroMovimentoAConciliarDto filtro,
        CancellationToken cancellationToken = default);
}
