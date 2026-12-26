using Versatus.Framework.Pagination;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Domain.DTOs;

namespace Versatus.GestaoFinanceira.Domain.Services;

/// <summary>Cadastro do item financeiro (E5-T04a) — OP-E5-25..27, VAL-E5-51..57.</summary>
public interface IItemFinanceiroService
{
    Task<PagedResult<ItemFinanceiroListaDto>> ListarPaginadoAsync(FiltroItemFinanceiroDto filtro, CancellationToken cancellationToken = default);

    Task<ItemFinanceiroDto?> ObterPorIdAsync(int idItemFinanceiro, CancellationToken cancellationToken = default);

    Task<Result<ItemFinanceiroDto>> CriarAsync(SalvarItemFinanceiroDto dto, CancellationToken cancellationToken = default);

    Task<Result<ItemFinanceiroDto>> AtualizarAsync(int idItemFinanceiro, SalvarItemFinanceiroDto dto, CancellationToken cancellationToken = default);

    Task<ValidationResult> ExcluirAsync(int idItemFinanceiro, CancellationToken cancellationToken = default);
}
