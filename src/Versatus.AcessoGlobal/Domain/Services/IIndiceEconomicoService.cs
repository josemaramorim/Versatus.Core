using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.Framework.Pagination;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Domain.Services;

public interface IIndiceEconomicoService
{
    Task<PagedResult<IndiceEconomicoResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo,
        CancellationToken cancellationToken = default);

    Task<IndiceEconomicoResponseDto?> ObterPorIdAsync(int id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<IndiceEconomicoLookupDto>> LookupAsync(string? texto, CancellationToken cancellationToken = default);

    Task<IndiceEconomicoEnumeradosDto> ListarEnumeradosAsync(CancellationToken cancellationToken = default);

    Task<Result<IndiceEconomicoResponseDto>> CriarAsync(SalvarIndiceEconomicoDto dto, CancellationToken cancellationToken = default);

    Task<Result<IndiceEconomicoResponseDto>> AtualizarAsync(int id, SalvarIndiceEconomicoDto dto,
        CancellationToken cancellationToken = default);

    Task<Result<bool>> ExcluirAsync(int id, CancellationToken cancellationToken = default);
}
