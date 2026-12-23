using Versatus.Framework.Pagination;
using Versatus.GestaoFinanceira.Domain.DTOs;

namespace Versatus.GestaoFinanceira.Domain.Services;

/// <summary>
/// Consultas do documento financeiro e da parcela (contracts/documento.md, OP-E4-27). Leitura pura
/// (ReadConnection). As validações do documento ficam no <see cref="DocumentoValidador"/>.
/// </summary>
public interface IDocumentoService
{
    Task<PagedResult<DocumentoListaDto>> ListarPaginadoAsync(FiltroDocumentoDto filtro, CancellationToken cancellationToken = default);

    Task<DocumentoDto?> ObterPorIdAsync(int idDocumento, int idFilial, CancellationToken cancellationToken = default);

    Task<DocumentoCompletoDto?> ObterCompletoAsync(int idDocumento, int idFilial, CancellationToken cancellationToken = default);

    Task<PagedResult<DocumentoParcelaListaDto>> ListarParcelasPaginadoAsync(FiltroParcelaDto filtro, CancellationToken cancellationToken = default);

    /// <summary>DocumentoParcela.Retornar(idFilial, idDocumentoParcela).</summary>
    Task<DocumentoParcelaDto?> ObterParcelaAsync(int idFilial, int idDocumentoParcela, CancellationToken cancellationToken = default);

    /// <summary>DocumentoParcela.Retornar(idDocumento, numeroParcela, idFilial) / DocumentoParcelaLista.RetornaDocumentoParcela.</summary>
    Task<DocumentoParcelaDto?> ObterParcelaPorNumeroAsync(int idDocumento, int numeroParcela, int idFilial, CancellationToken cancellationToken = default);

    /// <summary>DocumentoParcela.RetornarListaMovtoParcela.</summary>
    Task<IReadOnlyList<DocumentoMovtoDto>> ListarMovimentosDaParcelaAsync(int idFilial, int idDocumentoParcela, CancellationToken cancellationToken = default);

    /// <summary>
    /// DocumentoParcela.RetornarLiquidacao — liquidações distintas (IdOrigem) dos movimentos de origem
    /// <c>Liquidacao</c>, na ordem dos movimentos.
    /// </summary>
    Task<IReadOnlyList<int>> ListarLiquidacoesDaParcelaAsync(int idFilial, int idDocumentoParcela, CancellationToken cancellationToken = default);

    /// <summary>DocumentoParcelaLista.ParcelaMovto (usado pela VAL-E4-12).</summary>
    Task<bool> PossuiMovimentoAsync(int idDocumento, int idFilial, CancellationToken cancellationToken = default);

    /// <summary>DocumentoParcelaLista.ParcelaBoleto.</summary>
    Task<bool> PossuiBoletoAsync(int idDocumento, int idFilial, CancellationToken cancellationToken = default);
}
