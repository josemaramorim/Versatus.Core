using Versatus.Framework.Pagination;
using Versatus.GestaoFinanceira.Domain.DTOs;

namespace Versatus.GestaoFinanceira.Domain.Services;

/// <summary>Consultas do movimento financeiro (contracts/movimento.md, E5-T07a). Leitura pura, na filial do usuário logado.</summary>
public interface IMovimentoFinanceiroConsultaService
{
    Task<PagedResult<MovimentoListaDto>> ListarPaginadoAsync(FiltroMovimentoDto filtro, CancellationToken cancellationToken = default);

    Task<MovimentoDto?> ObterPorIdAsync(int idMovimentoFinanceiro, CancellationToken cancellationToken = default);
}
