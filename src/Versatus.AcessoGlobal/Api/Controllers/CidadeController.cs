using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Api.Controllers;

/// <summary>
/// Cadastro de cidade (rotina 12) — spec docs/spec_cadastro_cidade_bairro.md §3.2. Controller fino (Regra 17): repassa ao serviço
/// e traduz Result em 400.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class CidadeController : ControllerBase
{
    private readonly ICidadeService _service;

    public CidadeController(ICidadeService service)
    {
        _service = service;
    }

    [HttpGet("paginado")]
    public async Task<IActionResult> ListarPaginado([FromQuery] int page = 1, [FromQuery] int limit = 10,
        [FromQuery] string? search = null, [FromQuery] bool? ativo = null, [FromQuery] string? uf = null, CancellationToken cancellationToken = default)
        => Ok(await _service.ListarPaginadoAsync(page, limit, search, ativo, uf, cancellationToken));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> ObterPorId(int id, CancellationToken cancellationToken = default)
    {
        var r = await _service.ObterPorIdAsync(id, cancellationToken);
        return r == null ? NotFound() : Ok(r);
    }

    [HttpGet("lookup")]
    public async Task<IActionResult> Lookup([FromQuery] string? texto = null, CancellationToken cancellationToken = default)
        => Ok(await _service.LookupAsync(texto, cancellationToken));

    /// <summary>OP-CI-03 — o que o SetInfoPais do legado grava ao trocar o país (CB-D3).</summary>
    [HttpGet("info-pais/{idPais:int}")]
    public async Task<IActionResult> InfoPais(int idPais, CancellationToken cancellationToken = default)
        => Ok(await _service.InfoPaisAsync(idPais, cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Criar([FromBody] SalvarCidadeDto dto, CancellationToken cancellationToken = default)
    {
        var result = await _service.CriarAsync(dto, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(ObterPorId), new { id = result.Value!.IdCidade }, result.Value)
            : Recusa(result);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Atualizar(int id, [FromBody] SalvarCidadeDto dto, CancellationToken cancellationToken = default)
    {
        var result = await _service.AtualizarAsync(id, dto, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : Recusa(result);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Excluir(int id, CancellationToken cancellationToken = default)
    {
        var result = await _service.ExcluirAsync(id, cancellationToken);
        return result.IsSuccess ? NoContent() : Recusa(result);
    }

    private BadRequestObjectResult Recusa<T>(Result<T> result) =>
        BadRequest(new { message = result.Errors.FirstOrDefault()?.Mensagem ?? "Erro de validação.", errors = result.Errors });
}
