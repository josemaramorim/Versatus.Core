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

    /// <summary>CR-D2 — valores iniciais do cadastro rápido (OP-CR-02, 03, 12, 13). <c>modo</c>: cidade ou bairro.</summary>
    [HttpGet("cadastro-rapido")]
    public async Task<IActionResult> CadastroRapido([FromServices] CadastroCidadeBairroService rapido, [FromQuery] string modo = "cidade",
        [FromQuery] int? idCidade = null, CancellationToken cancellationToken = default)
    {
        var result = await rapido.PadroesAsync(!string.Equals(modo, "bairro", System.StringComparison.OrdinalIgnoreCase), idCidade,
            cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : Recusa(result);
    }

    /// <summary>OP-CR-13/14 — trocar o país no cadastro rápido (modo Cidade).</summary>
    [HttpGet("cadastro-rapido/troca-pais")]
    public async Task<IActionResult> TrocaPaisRapido([FromServices] CadastroCidadeBairroService rapido, [FromQuery] int? idPais = null,
        CancellationToken cancellationToken = default)
        => Ok(await rapido.TrocaPaisAsync(idPais, cancellationToken));

    /// <summary>VAL-CR-01 — aviso ao trocar a UF (não bloqueia).</summary>
    [HttpGet("cadastro-rapido/aviso-uf")]
    public async Task<IActionResult> AvisoUfRapido([FromServices] CadastroCidadeBairroService rapido, [FromQuery] int? idPais = null,
        [FromQuery] string? uf = null, CancellationToken cancellationToken = default)
        => Ok(await rapido.AvisoUfAsync(idPais, uf, cancellationToken));

    /// <summary>CR-D1 / OP-CR-15 — grava a cidade nova e o primeiro bairro dela juntos.</summary>
    [HttpPost("com-bairro")]
    public async Task<IActionResult> CriarComBairro([FromServices] CadastroCidadeBairroService rapido,
        [FromBody] SalvarCidadeComBairroDto dto, CancellationToken cancellationToken = default)
    {
        var result = await rapido.CriarCidadeComBairroAsync(dto, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(ObterPorId), new { id = result.Value!.Cidade.IdCidade }, result.Value)
            : Recusa(result);
    }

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
