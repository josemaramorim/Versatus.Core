using Microsoft.AspNetCore.Mvc;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Services;

namespace Versatus.GestaoFinanceira.Api.Controllers;

// Contrato: specs/modulos/MOD-05/contracts/dominio-periodo.md §Dominio (E2-T06).
// Adaptador HTTP fino (Artigo IV / Regra 17): só IDominioService; Result → 400.
// Cadastro (OP-E2-01/02) e consultas do domínio (OP-E2-17 central, OP-E2-18 auxiliares).
[ApiController]
[Route("api/financeiro/dominio")]
public class DominioController(IDominioService service) : ControllerBase
{
    [HttpGet("paginado")]
    public async Task<IActionResult> ListarPaginado([FromQuery] FiltroDominioDto filtro, CancellationToken cancellationToken)
        => Ok(await service.ListarPaginadoAsync(filtro, cancellationToken));

    [HttpGet("{idFilial:int}/{id:int}")]
    public async Task<IActionResult> ObterPorId(int idFilial, int id, CancellationToken cancellationToken)
        => await service.ObterPorIdAsync(id, idFilial, cancellationToken) is { } dto ? Ok(dto) : NotFound();

    [HttpPost]
    public async Task<IActionResult> Criar([FromBody] SalvarDominioDto dto, CancellationToken cancellationToken)
    {
        var resultado = await service.CriarAsync(dto, cancellationToken);
        if (!resultado.IsSuccess)
            return Falha(resultado.Errors);

        var criado = resultado.Value!;
        return CreatedAtAction(nameof(ObterPorId), new { idFilial = criado.IdFilial, id = criado.IdDominio }, criado);
    }

    [HttpPut("{idFilial:int}/{id:int}")]
    public async Task<IActionResult> Atualizar(int idFilial, int id, [FromBody] SalvarDominioDto dto, CancellationToken cancellationToken)
    {
        if (await service.ObterPorIdAsync(id, idFilial, cancellationToken) is null)
            return NotFound();

        var resultado = await service.AtualizarAsync(id, idFilial, dto, cancellationToken);
        return resultado.IsSuccess ? Ok(resultado.Value) : Falha(resultado.Errors);
    }

    [HttpDelete("{idFilial:int}/{id:int}")]
    public async Task<IActionResult> Excluir(int idFilial, int id, CancellationToken cancellationToken)
    {
        if (await service.ObterPorIdAsync(id, idFilial, cancellationToken) is null)
            return NotFound();

        var resultado = await service.ExcluirAsync(id, idFilial, cancellationToken);
        return resultado.IsValid ? NoContent() : Falha(resultado.Errors);
    }

    /// <summary>Data/hora do último fechamento (Dominio.GetDataUltimoFechamento); 404 se nunca fechou.</summary>
    [HttpGet("{idFilial:int}/{id:int}/ultimo-fechamento")]
    public async Task<IActionResult> ObterUltimoFechamento(int idFilial, int id, CancellationToken cancellationToken)
        => await service.ObterUltimoFechamentoAsync(id, idFilial, cancellationToken) is { } dto ? Ok(dto) : NotFound();

    /// <summary>Domínio do usuário (sem <c>idUsuario</c>, o logado) — DominioUsuario.GetDominio.</summary>
    [HttpGet("do-usuario")]
    public async Task<IActionResult> ObterDoUsuario([FromQuery] int? idUsuario, CancellationToken cancellationToken)
        => await service.ObterDominioDoUsuarioAsync(idUsuario, cancellationToken) is { } dto ? Ok(dto) : NotFound();

    /// <summary>Usuário principal do domínio padrão — Dominio.GetUsuarioPadrao (VAL-E2-28).</summary>
    [HttpGet("usuario-padrao")]
    public async Task<IActionResult> ObterUsuarioPadrao(CancellationToken cancellationToken)
    {
        var resultado = await service.ObterUsuarioPadraoAsync(cancellationToken);
        return resultado.IsSuccess ? Ok(new UsuarioPadraoDto(resultado.Value)) : Falha(resultado.Errors);
    }

    /// <summary>Central do domínio do usuário logado — FCentralDominio (OP-E2-17).</summary>
    [HttpGet("central")]
    public async Task<IActionResult> ObterCentral(CancellationToken cancellationToken)
        => Ok(await service.ObterCentralAsync(cancellationToken));

    private BadRequestObjectResult Falha(IReadOnlyList<ValidationError> erros)
        => BadRequest(new { message = erros.Count > 0 ? erros[0].Mensagem : "Erro de validação.", errors = erros });
}
