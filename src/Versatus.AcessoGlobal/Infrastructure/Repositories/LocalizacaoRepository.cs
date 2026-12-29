using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.Location;
using Versatus.AcessoGlobal.Domain.Repositories;

namespace Versatus.AcessoGlobal.Infrastructure.Repositories;

/// <summary>
/// Repositório para entidades geográficas de lookup (Pais, Estado, Cidade, Bairro).
/// Opera diretamente sobre a réplica de leitura (Read Replica) com NoTracking.
/// </summary>
public class LocalizacaoRepository : ILocalizacaoRepository
{
    private readonly AcessoGlobalReadDbContext _context;

    public LocalizacaoRepository(AcessoGlobalReadDbContext context)
    {
        _context = context;
    }

    // ── País ──────────────────────────────────────────────────────────────────
    public async Task<IEnumerable<Pais>> ListarPaisesAsync(CancellationToken cancellationToken = default)
        => await _context.Paises.OrderBy(p => p.Descricao).ToListAsync(cancellationToken);

    public async Task<Pais?> GetPaisByIdAsync(int idPais, CancellationToken cancellationToken = default)
        => await _context.Paises.FirstOrDefaultAsync(p => p.IdPais == idPais, cancellationToken);

    // ── Estado ────────────────────────────────────────────────────────────────
    public async Task<IEnumerable<Estado>> ListarEstadosAsync(CancellationToken cancellationToken = default)
        => await _context.Estados.OrderBy(e => e.Descricao).ToListAsync(cancellationToken);

    public async Task<Estado?> GetEstadoByUfAsync(string uf, CancellationToken cancellationToken = default)
        => await _context.Estados.FirstOrDefaultAsync(e => e.Uf == uf, cancellationToken);

    // ── Cidade ────────────────────────────────────────────────────────────────
    public async Task<IEnumerable<Cidade>> ListarCidadesAsync(string? siglaEstado = null, CancellationToken cancellationToken = default)
    {
        var query = _context.Cidades.AsQueryable();
        if (!string.IsNullOrWhiteSpace(siglaEstado))
            query = query.Where(c => c.Uf == siglaEstado);
        return await query.OrderBy(c => c.Descricao).ToListAsync(cancellationToken);
    }

    public async Task<Cidade?> GetCidadeByIdAsync(int idCidade, CancellationToken cancellationToken = default)
        => await _context.Cidades.FirstOrDefaultAsync(c => c.IdCidade == idCidade, cancellationToken);

    // ── Bairro ────────────────────────────────────────────────────────────────
    public async Task<IEnumerable<Bairro>> ListarBairrosAsync(int? idCidade = null, CancellationToken cancellationToken = default)
    {
        var query = _context.Bairros.AsQueryable();
        if (idCidade.HasValue)
            query = query.Where(b => b.IdCidade == idCidade.Value);
        return await query.OrderBy(b => b.Descricao).ToListAsync(cancellationToken);
    }

    public async Task<Bairro?> GetBairroByIdAsync(int idBairro, CancellationToken cancellationToken = default)
        => await _context.Bairros.FirstOrDefaultAsync(b => b.IdBairro == idBairro, cancellationToken);
}
