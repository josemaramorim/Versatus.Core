using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.Framework.Pagination;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Domain.Services;

public interface IHistoricoPadraoService
{
    Task<PagedResult<HistoricoPadraoResponseDto>> ListarPaginadoAsync(int page, int limit, string? search, bool? ativo,
        int? idProcesso, CancellationToken cancellationToken = default);

    Task<HistoricoPadraoResponseDto?> ObterPorIdAsync(int id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<HistoricoPadraoLookupDto>> LookupAsync(string? texto, int? idProcesso,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<HistoricoPadraoProcessoDto>> ListarProcessosAsync(CancellationToken cancellationToken = default);

    IReadOnlyList<string> ListarCampos(int? idProcesso);

    Task<Result<HistoricoPadraoResponseDto>> CriarAsync(SalvarHistoricoPadraoDto dto, CancellationToken cancellationToken = default);

    Task<Result<HistoricoPadraoResponseDto>> AtualizarAsync(int id, SalvarHistoricoPadraoDto dto,
        CancellationToken cancellationToken = default);

    Task<Result<bool>> ExcluirAsync(int id, CancellationToken cancellationToken = default);
}
