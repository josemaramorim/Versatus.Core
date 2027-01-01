using Microsoft.AspNetCore.Mvc;
using Versatus.AcessoGlobal.Domain.Services;

namespace Versatus.AcessoGlobal.Api.Controllers;

/// <summary>Busca do tipo `representante` do Lookup (spec_entidade_representante RP-D4).</summary>
[ApiController]
[Route("api/[controller]")]
public class RepresentanteController : ControllerBase
{
    private readonly EntidadeRepresentanteService _representantes;

    public RepresentanteController(EntidadeRepresentanteService representantes)
    {
        _representantes = representantes;
    }

    [HttpGet("lookup")]
    public async Task<IActionResult> Lookup([FromQuery] string? texto = null)
        => Ok(await _representantes.LookupAsync(texto, HttpContext.RequestAborted));
}
