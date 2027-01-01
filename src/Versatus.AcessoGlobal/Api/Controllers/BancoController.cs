using Microsoft.AspNetCore.Mvc;
using Versatus.AcessoGlobal.Domain.Services;

namespace Versatus.AcessoGlobal.Api.Controllers;

/// <summary>
/// Busca do tipo `banco` do Lookup (spec_entidade_fornecedor_parte1 FN-D5). Só a busca: a tela de Banco é a PX-12.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class BancoController : ControllerBase
{
    private readonly EntidadeFornecedorService _fornecedores;

    public BancoController(EntidadeFornecedorService fornecedores)
    {
        _fornecedores = fornecedores;
    }

    [HttpGet("lookup")]
    public async Task<IActionResult> Lookup([FromQuery] string? texto = null)
        => Ok(await _fornecedores.LookupBancosAsync(texto, HttpContext.RequestAborted));
}
