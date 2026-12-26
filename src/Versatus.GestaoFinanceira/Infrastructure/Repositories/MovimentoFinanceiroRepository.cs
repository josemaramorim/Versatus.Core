using Microsoft.EntityFrameworkCore;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.GestaoFinanceira.Domain.Repositories;

namespace Versatus.GestaoFinanceira.Infrastructure.Repositories;

// Origem: servidor/objeto de negócio/gestao.financeira/MovimentoFinanceiro.cs (legado). Tabela: FINMOVIMENTO (E5-T04b1).
public class MovimentoFinanceiroRepository(GestaoFinanceiraDbContext context, GestaoFinanceiraReadDbContext readContext)
    : GestaoFinanceiraRepositorioBase<MovimentoFinanceiro>(context, readContext), IMovimentoFinanceiroRepository
{
    public Task<MovimentoFinanceiro?> ObterAsync(int idMovimentoFinanceiro, int idFilial, CancellationToken cancellationToken = default)
        => ReadDbSet.FirstOrDefaultAsync(x => x.IdMovimentoFinanceiro == idMovimentoFinanceiro && x.IdFilial == idFilial, cancellationToken);

    public Task<MovimentoFinanceiro?> ObterParaEdicaoAsync(int idMovimentoFinanceiro, int idFilial, CancellationToken cancellationToken = default)
        => DbSet.FirstOrDefaultAsync(x => x.IdMovimentoFinanceiro == idMovimentoFinanceiro && x.IdFilial == idFilial, cancellationToken);
}
