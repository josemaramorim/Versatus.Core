using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Versatus.GestaoFinanceira.Domain.ItensFinanceiros;
using Versatus.GestaoFinanceira.Domain.Repositories;

namespace Versatus.GestaoFinanceira.Infrastructure.Repositories;

// Origem: servidor/objeto de negócio/gestao.financeira/ItemFinanceiro.cs (legado). Tabela: FINITEMFINANCEIRO (E5-T04a).
public class ItemFinanceiroRepository(GestaoFinanceiraDbContext context, GestaoFinanceiraReadDbContext readContext)
    : GestaoFinanceiraRepositorioBase<ItemFinanceiro>(context, readContext), IItemFinanceiroRepository
{
    public Task<IDbContextTransaction> IniciarTransacaoAsync(CancellationToken cancellationToken = default)
        => Context.Database.BeginTransactionAsync(cancellationToken);

    public async Task<IReadOnlyList<ItemFinanceiro>> ListarAsync(string? texto, bool? ativo, CancellationToken cancellationToken = default)
    {
        IQueryable<ItemFinanceiro> query = ReadDbSet;

        if (!string.IsNullOrWhiteSpace(texto))
        {
            var termo = texto.Trim();
            query = int.TryParse(termo, out var id)
                ? query.Where(x => x.IdItemFinanceiro == id || x.Descricao.Contains(termo))
                : query.Where(x => x.Descricao.Contains(termo));
        }

        if (ativo.HasValue)
            query = query.Where(x => x.Ativo == ativo.Value);

        return await query.OrderBy(x => x.IdItemFinanceiro).ToListAsync(cancellationToken);
    }

    public Task<ItemFinanceiro?> ObterAsync(int idItemFinanceiro, CancellationToken cancellationToken = default)
        => ReadDbSet.Include(x => x.Operacoes).FirstOrDefaultAsync(x => x.IdItemFinanceiro == idItemFinanceiro, cancellationToken);

    public Task<ItemFinanceiro?> ObterParaEdicaoAsync(int idItemFinanceiro, CancellationToken cancellationToken = default)
        => DbSet.Include(x => x.Operacoes).FirstOrDefaultAsync(x => x.IdItemFinanceiro == idItemFinanceiro, cancellationToken);
}
