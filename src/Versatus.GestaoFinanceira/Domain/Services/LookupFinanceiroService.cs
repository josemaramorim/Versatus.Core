using Versatus.Framework.Context;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.Services;

// Origem: lookups do FCaixaBanco.cs (legado). Só consulta — filial = a do ambiente (IContextoExecucao).
public class LookupFinanceiroService(ILookupFinanceiroConsulta consulta, IContextoExecucao contexto) : ILookupFinanceiroService
{
    public Task<IReadOnlyList<ItemLookupDto>> ListarAgenciasAsync(string? texto, CancellationToken cancellationToken = default)
        => consulta.ListarAgenciasAsync(texto, cancellationToken);

    public Task<IReadOnlyList<ItemLookupDto>> ListarUsuariosAsync(string? texto, CancellationToken cancellationToken = default)
        => consulta.ListarUsuariosAsync(texto, cancellationToken);

    public Task<IReadOnlyList<ItemLookupDto>> ListarInstituicoesFinanceirasAsync(string? texto, CancellationToken cancellationToken = default)
        => consulta.ListarInstituicoesFinanceirasAsync(texto, cancellationToken);

    public Task<IReadOnlyList<ItemLookupDto>> ListarPlanosContabeisAsync(string? texto, CancellationToken cancellationToken = default)
        => consulta.ListarPlanosContabeisAsync(contexto.IdFilial, texto, cancellationToken);

    public Task<IReadOnlyList<ItemLookupDto>> ListarContasCorrentesAsync(string? texto, CancellationToken cancellationToken = default)
        => consulta.ListarContasCorrentesAsync(contexto.IdFilial, texto, cancellationToken);

    // ---- Tela do documento (E4-T09a0) — origem: FDocumento.cs ------------------------------------------

    /// <summary>FMovimentoCaixaBanco.lookupOperacao_GetExtraFilter (1597-1604): IdTipoOperacao = tipo da conta (E5-T09a).</summary>
    public Task<IReadOnlyList<ItemLookupDto>> ListarOperacoesDoTipoAsync(OperacaoTipo tipo, string? texto,
        CancellationToken cancellationToken = default)
        => consulta.ListarOperacoesAsync((int)tipo, texto, cancellationToken);

    /// <summary>lookupOperacao_GetExtraFilter: Receber (ou sem ação) → Receber; Pagar → Pagar; senão → Movimento cartão.</summary>
    public Task<IReadOnlyList<ItemLookupDto>> ListarOperacoesAsync(PagarReceberTipo pagarReceber, string? texto,
        CancellationToken cancellationToken = default)
    {
        var tipo = pagarReceber switch
        {
            PagarReceberTipo.Pagar => OperacaoTipo.Pagar,
            PagarReceberTipo.MovimentoCartao => OperacaoTipo.MovimentoCartao,
            _ => OperacaoTipo.Receber,
        };
        return consulta.ListarOperacoesAsync((int)tipo, texto, cancellationToken);
    }

    /// <summary>GetFiltroTipoDocumento: Ambos + (Pagar ? Pagar : Receber) — o movimento cartão usa a de Receber.</summary>
    public Task<IReadOnlyList<ItemLookupDto>> ListarTiposDocumentoAsync(PagarReceberTipo pagarReceber, string? texto,
        CancellationToken cancellationToken = default)
    {
        var disponibilidade = pagarReceber == PagarReceberTipo.Pagar ? DisponibilidadeTipoDocumento.Pagar : DisponibilidadeTipoDocumento.Receber;
        return consulta.ListarTiposDocumentoAsync([(int)DisponibilidadeTipoDocumento.Ambos, (int)disponibilidade], texto, cancellationToken);
    }

    public Task<IReadOnlyList<ItemLookupDto>> ListarPortadoresAsync(string? texto, CancellationToken cancellationToken = default)
        => consulta.ListarPortadoresAsync(contexto.IdFilial, texto, cancellationToken);

    public Task<IReadOnlyList<ItemLookupDto>> ListarIndicesEconomicosAsync(string? texto, CancellationToken cancellationToken = default)
        => consulta.ListarIndicesEconomicosAsync(texto, cancellationToken);

    public Task<IReadOnlyList<ItemLookupDto>> ListarItensFinanceirosAsync(string? texto, CancellationToken cancellationToken = default)
        => consulta.ListarItensFinanceirosAsync(texto, cancellationToken);

    public Task<IReadOnlyList<ItemLookupDto>> ListarTributosAsync(string? texto, CancellationToken cancellationToken = default)
        => consulta.ListarTributosAsync(texto, cancellationToken);

    public Task<IReadOnlyList<ItemLookupDto>> ListarComissionadosAsync(string? texto, CancellationToken cancellationToken = default)
        => consulta.ListarComissionadosAsync(contexto.IdFilial, texto, cancellationToken);

    public Task<IReadOnlyList<ItemLookupDto>> ListarBandeirasCartaoAsync(string? texto, CancellationToken cancellationToken = default)
        => consulta.ListarBandeirasCartaoAsync(texto, cancellationToken);
}
