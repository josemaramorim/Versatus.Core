using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Api.Controllers;

/// <summary>
/// Cadastro de tipo de documento (FTipoDocumento, rotina 5) — spec docs/spec_ftipodocumento.md §4 (E5-T09b0b).
/// Controller fino (Regra 17): só repassa ao ITipoDocumentoService e traduz Result em 400.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class TipoDocumentoController : ControllerBase
{
    private readonly ITipoDocumentoService _service;

    public TipoDocumentoController(ITipoDocumentoService service)
    {
        _service = service;
    }

    [HttpGet("paginado")]
    public async Task<IActionResult> ListarPaginado([FromQuery] int page = 1, [FromQuery] int limit = 10,
        [FromQuery] string? search = null, [FromQuery] bool? ativo = null, [FromQuery] int? idDisponibilidade = null,
        CancellationToken cancellationToken = default)
        => Ok(await _service.ListarPaginadoAsync(page, limit, search, ativo, idDisponibilidade, cancellationToken));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> ObterPorId(int id, CancellationToken cancellationToken = default)
    {
        var t = await _service.ObterPorIdAsync(id, cancellationToken);
        return t == null ? NotFound() : Ok(t);
    }

    [HttpGet("lookup")]
    public async Task<IActionResult> Lookup([FromQuery] string? texto = null, [FromQuery] int[]? idsDisponibilidade = null,
        CancellationToken cancellationToken = default)
        => Ok(await _service.LookupAsync(texto, idsDisponibilidade, cancellationToken));

    [HttpGet("disponibilidades")]
    public async Task<IActionResult> ListarDisponibilidades(CancellationToken cancellationToken = default)
        => Ok(await _service.ListarDisponibilidadesAsync(cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Criar([FromBody] SalvarTipoDocumentoDto dto, CancellationToken cancellationToken = default)
    {
        var result = await _service.CriarAsync(dto, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(ObterPorId), new { id = result.Value!.IdTipoDocumento }, result.Value)
            : Recusa(result);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Atualizar(int id, [FromBody] SalvarTipoDocumentoDto dto,
        CancellationToken cancellationToken = default)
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
