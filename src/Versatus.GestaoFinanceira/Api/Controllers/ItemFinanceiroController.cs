using Microsoft.AspNetCore.Mvc;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Services;

namespace Versatus.GestaoFinanceira.Api.Controllers;

// Contrato: specs/modulos/MOD-05/contracts/movimento.md §Item financeiro (E5-T07a).
// Adaptador HTTP fino (Artigo IV / Regra 17): só IItemFinanceiroService (E5-T04a: OP-E5-25..27, VAL-E5-51..57). O item é
// global (sem filial na PK); as operações do item ficam na filial do usuário logado. Result → 400; item inexistente → 404.
[ApiController]
[Route("api/financeiro/item-financeiro")]
public class ItemFinanceiroController(IItemFinanceiroService service) : ControllerBase
{
    [HttpGet("paginado")]
    public async Task<IActionResult> ListarPaginado([FromQuery] FiltroItemFinanceiroDto filtro, CancellationToken cancellationToken)
        => Ok(await service.ListarPaginadoAsync(filtro, cancellationToken));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> ObterPorId(int id, CancellationToken cancellationToken)
        => await service.ObterPorIdAsync(id, cancellationToken) is { } dto ? Ok(dto) : NotFound();

    [HttpPost]
    public async Task<IActionResult> Criar([FromBody] SalvarItemFinanceiroDto dto, CancellationToken cancellationToken)
    {
        var resultado = await service.CriarAsync(dto, cancellationToken);
        if (!resultado.IsSuccess)
            return Falha(resultado.Errors);

        var criado = resultado.Value!;
        return CreatedAtAction(nameof(ObterPorId), new { id = criado.IdItemFinanceiro }, criado);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Atualizar(int id, [FromBody] SalvarItemFinanceiroDto dto, CancellationToken cancellationToken)
    {
        var resultado = await service.AtualizarAsync(id, dto, cancellationToken);
        return resultado.IsSuccess ? Ok(resultado.Value) : FalhaOuNaoEncontrado(resultado.Errors);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Excluir(int id, CancellationToken cancellationToken)
    {
        var resultado = await service.ExcluirAsync(id, cancellationToken);
        return resultado.IsValid ? NoContent() : FalhaOuNaoEncontrado(resultado.Errors);
    }

    private IActionResult FalhaOuNaoEncontrado(IReadOnlyList<ValidationError> erros)
        => erros.Any(e => e.Mensagem == ItemFinanceiroService.MsgNaoEncontrado) ? NotFound() : Falha(erros);

    private BadRequestObjectResult Falha(IReadOnlyList<ValidationError> erros)
        => BadRequest(new { message = erros.Count > 0 ? erros[0].Mensagem : "Erro de validação.", errors = erros });
}
