using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.Services;

/// <summary>Listas de consulta da tela Caixa/Banco (E3-T07 — DÚVIDA-CB5). Filial = a do contexto.</summary>
public interface ILookupFinanceiroService
{
    Task<IReadOnlyList<ItemLookupDto>> ListarAgenciasAsync(string? texto, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ItemLookupDto>> ListarUsuariosAsync(string? texto, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ItemLookupDto>> ListarInstituicoesFinanceirasAsync(string? texto, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ItemLookupDto>> ListarPlanosContabeisAsync(string? texto, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ItemLookupDto>> ListarContasCorrentesAsync(string? texto, CancellationToken cancellationToken = default);

    // ---- Tela do documento (E4-T09a0) ----------------------------------------------------------------

    /// <summary>Operações do tipo que casa com a ação (Receber, Pagar ou Movimento cartão).</summary>
    /// <summary>FMovimentoCaixaBanco.lookupOperacao_GetExtraFilter (1597-1604): só as operações do tipo informado (Caixa ou Banco).</summary>
    Task<IReadOnlyList<ItemLookupDto>> ListarOperacoesDoTipoAsync(OperacaoTipo tipo, string? texto, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ItemLookupDto>> ListarOperacoesAsync(PagarReceberTipo pagarReceber, string? texto, CancellationToken cancellationToken = default);

    /// <summary>Tipos de documento disponíveis para a ação (Ambos + Pagar ou Receber).</summary>
    Task<IReadOnlyList<ItemLookupDto>> ListarTiposDocumentoAsync(PagarReceberTipo pagarReceber, string? texto, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ItemLookupDto>> ListarPortadoresAsync(string? texto, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ItemLookupDto>> ListarIndicesEconomicosAsync(string? texto, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ItemLookupDto>> ListarItensFinanceirosAsync(string? texto, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ItemLookupDto>> ListarTributosAsync(string? texto, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ItemLookupDto>> ListarComissionadosAsync(string? texto, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ItemLookupDto>> ListarBandeirasCartaoAsync(string? texto, CancellationToken cancellationToken = default);
}
