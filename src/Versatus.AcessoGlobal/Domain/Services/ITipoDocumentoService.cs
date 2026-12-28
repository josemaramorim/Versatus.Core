using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.Framework.Pagination;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Domain.Services;

public interface ITipoDocumentoService
{
    Task<PagedResult<TipoDocumentoResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo,
        int? idDisponibilidade, CancellationToken cancellationToken = default);

    Task<TipoDocumentoResponseDto?> ObterPorIdAsync(int id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TipoDocumentoLookupDto>> LookupAsync(string? texto, IReadOnlyCollection<int>? idsDisponibilidade,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TipoDocumentoDisponibilidadeDto>> ListarDisponibilidadesAsync(CancellationToken cancellationToken = default);

    Task<Result<TipoDocumentoResponseDto>> CriarAsync(SalvarTipoDocumentoDto dto, CancellationToken cancellationToken = default);

    Task<Result<TipoDocumentoResponseDto>> AtualizarAsync(int id, SalvarTipoDocumentoDto dto,
        CancellationToken cancellationToken = default);

    Task<Result<bool>> ExcluirAsync(int id, CancellationToken cancellationToken = default);
}
