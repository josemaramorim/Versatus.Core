using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.Location;
using Versatus.AcessoGlobal.Infrastructure;

namespace Versatus.AcessoGlobal.Domain.Services;

public class LocalizacaoService : ILocalizacaoService
{
    private readonly AcessoGlobalDbContext _context;

    public LocalizacaoService(AcessoGlobalDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Pais>> ListarPaisesAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Paises.ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<Estado>> ListarEstadosAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Estados.OrderBy(e => e.Descricao).ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<Cidade>> ListarCidadesAsync(string? uf = null, CancellationToken cancellationToken = default)
    {
        var query = _context.Cidades.AsQueryable();
        if (!string.IsNullOrWhiteSpace(uf))
            query = query.Where(c => c.SiglaEstado == uf);
        return await query.ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<Bairro>> ListarBairrosAsync(int? idCidade = null, CancellationToken cancellationToken = default)
    {
        var query = _context.Bairros.AsQueryable();
        if (idCidade.HasValue)
        {
            query = query.Where(b => b.IdCidade == idCidade.Value);
        }
        return await query.ToListAsync(cancellationToken);
    }
}
