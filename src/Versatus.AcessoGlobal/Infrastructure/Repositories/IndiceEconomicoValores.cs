using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.Repositories;

namespace Versatus.AcessoGlobal.Infrastructure.Repositories;

/// <summary>SQL parametrizado sobre GLOINDICEECONOMICOVALOR, no contexto de escrita (vê a transação aberta).</summary>
public sealed class IndiceEconomicoValores : IIndiceEconomicoValores
{
    private readonly AcessoGlobalDbContext _context;

    public IndiceEconomicoValores(AcessoGlobalDbContext context)
    {
        _context = context;
    }

    public async Task<bool> ExistemAsync(int idIndiceEconomico, CancellationToken cancellationToken = default)
    {
        var n = await _context.Database.SqlQuery<int>(
            $"SELECT COUNT(*) AS Value FROM GLOINDICEECONOMICOVALOR WHERE IDGLOINDICEECONOMICO = {idIndiceEconomico}")
            .ToListAsync(cancellationToken);
        return n.FirstOrDefault() > 0;
    }

    public Task RemoverAsync(int idIndiceEconomico, CancellationToken cancellationToken = default)
        => _context.Database.ExecuteSqlAsync(
            $"DELETE FROM GLOINDICEECONOMICOVALOR WHERE IDGLOINDICEECONOMICO = {idIndiceEconomico}", cancellationToken);
}
