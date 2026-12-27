using Microsoft.AspNetCore.Mvc;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Api.Controllers;

// Listas de consulta das telas Caixa/Banco (E3-T07 — DÚVIDA-CB5) e Documento (E4-T09a0).
// Adaptador HTTP fino (Artigo IV).
[ApiController]
[Route("api/financeiro/lookups")]
public class LookupFinanceiroController(ILookupFinanceiroService service) : ControllerBase
{
    [HttpGet("agencias")]
    public async Task<IActionResult> Agencias([FromQuery] string? texto, CancellationToken cancellationToken)
        => Ok(await service.ListarAgenciasAsync(texto, cancellationToken));

    [HttpGet("usuarios")]
    public async Task<IActionResult> Usuarios([FromQuery] string? texto, CancellationToken cancellationToken)
        => Ok(await service.ListarUsuariosAsync(texto, cancellationToken));

    [HttpGet("instituicoes-financeiras")]
    public async Task<IActionResult> InstituicoesFinanceiras([FromQuery] string? texto, CancellationToken cancellationToken)
        => Ok(await service.ListarInstituicoesFinanceirasAsync(texto, cancellationToken));

    [HttpGet("planos-contabeis")]
    public async Task<IActionResult> PlanosContabeis([FromQuery] string? texto, CancellationToken cancellationToken)
        => Ok(await service.ListarPlanosContabeisAsync(texto, cancellationToken));

    [HttpGet("contas-correntes")]
    public async Task<IActionResult> ContasCorrentes([FromQuery] string? texto, CancellationToken cancellationToken)
        => Ok(await service.ListarContasCorrentesAsync(texto, cancellationToken));

    // ---- Tela do documento (E4-T09a0) ----------------------------------------------------------------

    [HttpGet("operacoes")]
    public async Task<IActionResult> Operacoes([FromQuery] PagarReceberTipo pagarReceber, [FromQuery] string? texto,
        CancellationToken cancellationToken, [FromQuery] OperacaoTipo? tipoOperacao = null)
        => Ok(tipoOperacao is { } tipo
            ? await service.ListarOperacoesDoTipoAsync(tipo, texto, cancellationToken)        // E5-T09a (FM-B2)
            : await service.ListarOperacoesAsync(pagarReceber, texto, cancellationToken));

    [HttpGet("tipos-documento")]
    public async Task<IActionResult> TiposDocumento([FromQuery] PagarReceberTipo pagarReceber, [FromQuery] string? texto,
        CancellationToken cancellationToken)
        => Ok(await service.ListarTiposDocumentoAsync(pagarReceber, texto, cancellationToken));

    [HttpGet("portadores")]
    public async Task<IActionResult> Portadores([FromQuery] string? texto, CancellationToken cancellationToken)
        => Ok(await service.ListarPortadoresAsync(texto, cancellationToken));

    [HttpGet("indices-economicos")]
    public async Task<IActionResult> IndicesEconomicos([FromQuery] string? texto, CancellationToken cancellationToken)
        => Ok(await service.ListarIndicesEconomicosAsync(texto, cancellationToken));

    [HttpGet("itens-financeiros")]
    public async Task<IActionResult> ItensFinanceiros([FromQuery] string? texto, CancellationToken cancellationToken)
        => Ok(await service.ListarItensFinanceirosAsync(texto, cancellationToken));

    [HttpGet("tributos")]
    public async Task<IActionResult> Tributos([FromQuery] string? texto, CancellationToken cancellationToken)
        => Ok(await service.ListarTributosAsync(texto, cancellationToken));

    [HttpGet("comissionados")]
    public async Task<IActionResult> Comissionados([FromQuery] string? texto, CancellationToken cancellationToken)
        => Ok(await service.ListarComissionadosAsync(texto, cancellationToken));

    [HttpGet("bandeiras-cartao")]
    public async Task<IActionResult> BandeirasCartao([FromQuery] string? texto, CancellationToken cancellationToken)
        => Ok(await service.ListarBandeirasCartaoAsync(texto, cancellationToken));
}
