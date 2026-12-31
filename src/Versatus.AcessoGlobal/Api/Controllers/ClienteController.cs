using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Domain.DTOs;

namespace Versatus.AcessoGlobal.Api.Controllers;

/// <summary>
/// Consulta e exclusão do cliente. Incluir e alterar é pela Entidade (spec_entidade_cliente_parte1 CL-D2): o POST e o PUT
/// daqui gravavam o cliente sem as linhas da filial e da empresa (CL-04).
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class ClienteController : ControllerBase
{
    private readonly IClienteService _clienteService;

    public ClienteController(IClienteService clienteService)
    {
        _clienteService = clienteService;
    }

    [HttpGet]
    public async Task<IActionResult> Listar()
    {
        var clientes = await _clienteService.ListarTodosAsync();
        return Ok(clientes);
    }

    /// <summary>Busca do tipo `cliente` do Lookup (spec_entidade_cliente_parte4 §6).</summary>
    [HttpGet("lookup")]
    public async Task<IActionResult> Lookup([FromQuery] string? texto = null)
        => Ok(await _clienteService.LookupAsync(texto));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> ObterPorId(int id)
    {
        var cliente = await _clienteService.ObterPorIdAsync(id);
        if (cliente == null)
        {
            return NotFound();
        }
        return Ok(cliente);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Excluir(int id)
    {
        try
        {
            if (await _clienteService.MotivoNaoExcluirAsync(id) is { } motivo) // CL4-D5 (RV-61)
                return BadRequest(new { message = motivo });
            await _clienteService.ExcluirAsync(id);
            return NoContent();
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { message = "Erro interno ao excluir cliente.", error = ex.Message });
        }
    }
}
