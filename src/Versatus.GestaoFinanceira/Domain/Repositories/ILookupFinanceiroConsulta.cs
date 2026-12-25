using Versatus.GestaoFinanceira.Domain.DTOs;

namespace Versatus.GestaoFinanceira.Domain.Repositories;

/// <summary>
/// Porta de leitura das listas de consulta da tela Caixa/Banco (DÚVIDA-CB5, decisão do usuário em
/// 2026-09-27): tabelas do MOD-02 e do módulo contábil ainda sem endpoint próprio. Filtro por
/// texto (código ou descrição); resultado limitado a <see cref="LimiteItens"/>.
/// </summary>
public interface ILookupFinanceiroConsulta
{
    const int LimiteItens = 100;

    /// <summary>GLOAGENCIA + GLOBANCO — lookupAgencia.</summary>
    Task<IReadOnlyList<ItemLookupDto>> ListarAgenciasAsync(string? texto, CancellationToken cancellationToken = default);

    /// <summary>GLOUSUARIO — grade de usuários do caixa.</summary>
    Task<IReadOnlyList<ItemLookupDto>> ListarUsuariosAsync(string? texto, CancellationToken cancellationToken = default);

    /// <summary>GLOINSTITUICAOFINANCEIRA de pessoa jurídica — FCaixaBanco.cs:2387-2391 (UI-14).</summary>
    Task<IReadOnlyList<ItemLookupDto>> ListarInstituicoesFinanceirasAsync(string? texto, CancellationToken cancellationToken = default);

    /// <summary>CONPLANOCONTABIL analítico da filial — CaixaBanco.cs:460 (ValidacaoSinteticoAnalitico).</summary>
    Task<IReadOnlyList<ItemLookupDto>> ListarPlanosContabeisAsync(int idFilial, string? texto, CancellationToken cancellationToken = default);

    /// <summary>Contas bancárias Conta corrente da filial — FCaixaBanco.cs:2372-2376 (UI-12).</summary>
    Task<IReadOnlyList<ItemLookupDto>> ListarContasCorrentesAsync(int idFilial, string? texto, CancellationToken cancellationToken = default);

    // ---- Tela do documento (E4-T09a0) ----------------------------------------------------------------

    /// <summary>GLOOPERACAO do tipo — FDocumento.lookupOperacao_GetExtraFilter (IdTipoOperacao).</summary>
    Task<IReadOnlyList<ItemLookupDto>> ListarOperacoesAsync(int idTipoOperacao, string? texto, CancellationToken cancellationToken = default);

    /// <summary>GLOTIPODOCUMENTO das disponibilidades — FDocumento.GetFiltroTipoDocumento (IdDisponibilidade IN).</summary>
    Task<IReadOnlyList<ItemLookupDto>> ListarTiposDocumentoAsync(IReadOnlyCollection<int> idsDisponibilidade, string? texto,
        CancellationToken cancellationToken = default);

    /// <summary>GLOPORTADOR da filial — FDocumento.lookupPortador.</summary>
    Task<IReadOnlyList<ItemLookupDto>> ListarPortadoresAsync(int idFilial, string? texto, CancellationToken cancellationToken = default);

    /// <summary>GLOINDICEECONOMICO — FDocumento.lookupIndiceEconomico.</summary>
    Task<IReadOnlyList<ItemLookupDto>> ListarIndicesEconomicosAsync(string? texto, CancellationToken cancellationToken = default);

    /// <summary>FINITEMFINANCEIRO — grade de itens financeiros (FDocumento.gridItemFin).</summary>
    Task<IReadOnlyList<ItemLookupDto>> ListarItensFinanceirosAsync(string? texto, CancellationToken cancellationToken = default);

    /// <summary>GLOTRIBUTO — grade de tributos (FDocumento.gridTributo).</summary>
    Task<IReadOnlyList<ItemLookupDto>> ListarTributosAsync(string? texto, CancellationToken cancellationToken = default);

    /// <summary>GLOCOMISSIONADO da filial — grade de comissionados (FDocumento.gridComissionado).</summary>
    Task<IReadOnlyList<ItemLookupDto>> ListarComissionadosAsync(int idFilial, string? texto, CancellationToken cancellationToken = default);

    /// <summary>GLOBANDEIRACARTAO — FDocumento.lookupEditBandeiraCartao (aba Movimento cartão).</summary>
    Task<IReadOnlyList<ItemLookupDto>> ListarBandeirasCartaoAsync(string? texto, CancellationToken cancellationToken = default);

    // ---- Nomes da grade de documentos (E4-T09a1, DÚVIDA-FD1) -------------------------------------------

    Task<IReadOnlyList<ItemLookupDto>> ObterNomesEntidadesAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ItemLookupDto>> ObterDescricoesOperacoesAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken = default);

    /// <summary>GLOTIPODOCUMENTO.SIGLADOCUMENTO — coluna "Tipo" da pesquisa de parcelas (E4-T09b, DÚVIDA-FC1).</summary>
    Task<IReadOnlyList<ItemLookupDto>> ObterSiglasTiposDocumentoAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken = default);
}
