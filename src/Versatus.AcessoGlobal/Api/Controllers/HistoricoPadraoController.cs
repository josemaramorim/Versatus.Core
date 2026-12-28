using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Api.Controllers;

/// <summary>
/// Cadastro de histórico padrão (FHistoricoPadrao, rotina 27) — spec docs/spec_fhistoricopadrao.md §4 (E5-T09b0a).
/// Controller fino (Regra 17): só repassa ao IHistoricoPadraoService e traduz Result em 400.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class HistoricoPadraoController : ControllerBase
{
    private readonly IHistoricoPadraoService _service;

    public HistoricoPadraoController(IHistoricoPadraoService service)
    {
        _service = service;
    }

    [HttpGet("paginado")]
    public async Task<IActionResult> ListarPaginado([FromQuery] int page = 1, [FromQuery] int limit = 10,
        [FromQuery] string? search = null, [FromQuery] bool? ativo = null, [FromQuery] int? idProcesso = null,
        CancellationToken cancellationToken = default)
        => Ok(await _service.ListarPaginadoAsync(page, limit, search, ativo, idProcesso, cancellationToken));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> ObterPorId(int id, CancellationToken cancellationToken = default)
    {
        var h = await _service.ObterPorIdAsync(id, cancellationToken);
        return h == null ? NotFound() : Ok(h);
    }

    [HttpGet("lookup")]
    public async Task<IActionResult> Lookup([FromQuery] string? texto = null, [FromQuery] int? idProcesso = null,
        CancellationToken cancellationToken = default)
        => Ok(await _service.LookupAsync(texto, idProcesso, cancellationToken));

    [HttpGet("processos")]
    public async Task<IActionResult> ListarProcessos(CancellationToken cancellationToken = default)
        => Ok(await _service.ListarProcessosAsync(cancellationToken));

    [HttpGet("campos")]
    public IActionResult ListarCampos([FromQuery] int? idProcesso = null) => Ok(_service.ListarCampos(idProcesso));

    [HttpPost]
    public async Task<IActionResult> Criar([FromBody] SalvarHistoricoPadraoDto dto, CancellationToken cancellationToken = default)
    {
        var result = await _service.CriarAsync(dto, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(ObterPorId), new { id = result.Value!.IdHistoricoPadrao }, result.Value)
            : Recusa(result);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Atualizar(int id, [FromBody] SalvarHistoricoPadraoDto dto,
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
