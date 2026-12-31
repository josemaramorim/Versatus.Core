using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Services;

namespace Versatus.AcessoGlobal.Api.Controllers;

/// <summary>
/// Rotina "Cliente SPC" (FClienteSPC, rotina 162) — spec docs/spec_entidade_cliente_parte4.md §6. Controller fino
/// (Regra 17): repassa ao serviço e traduz Result em 400.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class ClienteSpcController : ControllerBase
{
    private readonly IClienteSpcService _service;

    public ClienteSpcController(IClienteSpcService service)
    {
        _service = service;
    }

    [HttpGet("{idCliente:int}")]
    public async Task<IActionResult> Obter(int idCliente, CancellationToken cancellationToken = default)
    {
        var r = await _service.ObterAsync(idCliente, cancellationToken);
        return r == null ? NotFound() : Ok(r);
    }

    [HttpGet("{idCliente:int}/sugestao")]
    public async Task<IActionResult> Sugerir(int idCliente, [FromQuery] int? tipo = null, CancellationToken cancellationToken = default)
    {
        var r = await _service.SugerirAsync(idCliente, tipo, cancellationToken);
        return r == null ? NotFound() : Ok(r);
    }

    [HttpPost]
    public async Task<IActionResult> Incluir([FromBody] SalvarClienteSpcDto dto, CancellationToken cancellationToken = default)
    {
        var result = await _service.IncluirAsync(dto, cancellationToken);
        return result.IsSuccess
            ? Ok(new { idClienteSpc = result.Value })
            : BadRequest(new { message = result.Errors.FirstOrDefault()?.Mensagem ?? "Erro de validação.", errors = result.Errors });
    }
}
