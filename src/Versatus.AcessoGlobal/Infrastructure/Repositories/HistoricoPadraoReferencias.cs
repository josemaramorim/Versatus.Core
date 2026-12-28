using System.Threading;
using System.Threading.Tasks;
using Versatus.AcessoGlobal.Domain.Repositories;

namespace Versatus.AcessoGlobal.Infrastructure.Repositories;

/// <summary>
/// HP-D1: as colunas que apontam para GLOHISTORICOPADRAO (22 no banco de dev em 2026-12-28), pela conferência
/// genérica do <see cref="ITabelaReferencias"/> (E5-T09b0b).
/// </summary>
public sealed class HistoricoPadraoReferencias : IHistoricoPadraoReferencias
{
    private readonly ITabelaReferencias _referencias;

    public HistoricoPadraoReferencias(ITabelaReferencias referencias)
    {
        _referencias = referencias;
    }

    public Task<bool> EmUsoAsync(int idHistoricoPadrao, CancellationToken cancellationToken = default)
        => _referencias.EmUsoAsync("GLOHISTORICOPADRAO", idHistoricoPadrao, cancellationToken);
}
