using Versatus.Framework.Repositories;
using Versatus.GestaoFinanceira.Domain.Movimentos;

namespace Versatus.GestaoFinanceira.Domain.Repositories;

// Origem: servidor/objeto de negócio/gestao.financeira/MovimentoFinanceiro.cs (legado). Tabela: FINMOVIMENTO
// (PK IDFINMOVIMENTO + IDGLOFILIAL, trigger TRGFINMOVIMENTOSALDOCAIXABANCO) — E5-T04b1.
public interface IMovimentoFinanceiroRepository : IRepositorio<MovimentoFinanceiro>
{
    Task<MovimentoFinanceiro?> ObterAsync(int idMovimentoFinanceiro, int idFilial, CancellationToken cancellationToken = default);

    Task<MovimentoFinanceiro?> ObterParaEdicaoAsync(int idMovimentoFinanceiro, int idFilial, CancellationToken cancellationToken = default);
}
