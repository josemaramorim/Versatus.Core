using Microsoft.AspNetCore.Mvc;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Handlers.Movimentos;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.GestaoFinanceira.Domain.Services;

namespace Versatus.GestaoFinanceira.Api.Controllers;

// Contrato: specs/modulos/MOD-05/contracts/movimento.md §Conciliação bancária (E5-T07b).
// Adaptador HTTP fino (Artigo IV / Regra 17): consultas via ConciliacaoBancariaService (E5-T04b2, OP-E5-42), totais via
// ConciliacaoTotaisService (CALC-E5-24) e gravação via ConciliarMovimentoHandler (E5-T06c, OP-E5-04/41, 1 transação).
// Result → 400; movimento inexistente (um só) → 404. A filial vem do usuário logado.
[ApiController]
[Route("api/financeiro/conciliacao")]
public class ConciliacaoController(ConciliacaoBancariaService conciliacao) : ControllerBase
{
    /// <summary>Movimentos já conciliados na data (Filtrar): VAL-E5-86..88.</summary>
    [HttpGet("conciliados")]
    public async Task<IActionResult> ListarConciliados([FromQuery] int? idCaixaBanco, [FromQuery] DateTime? dataConciliacao,
        CancellationToken cancellationToken)
        => Lista(await conciliacao.ListarConciliadosAsync(idCaixaBanco, dataConciliacao, cancellationToken));

    /// <summary>Movimentos a conciliar (FiltrarAdicionar): VAL-E5-91.</summary>
    [HttpGet("a-conciliar")]
    public async Task<IActionResult> ListarAConciliar([FromQuery] FiltroMovimentoAConciliarDto filtro, CancellationToken cancellationToken)
        => Lista(await conciliacao.ListarAConciliarAsync(filtro, cancellationToken));

    /// <summary>Totais da tela com as marcas atuais da grade (CALC-E5-24), sem gravar.</summary>
    [HttpPost("totais")]
    public async Task<IActionResult> Totais([FromBody] ConciliarMovimentosDto dto, [FromServices] ConciliacaoTotaisService totais,
        CancellationToken cancellationToken)
    {
        var resultado = await totais.CalcularAsync(dto, cancellationToken);
        return resultado.IsSuccess ? Ok(resultado.Value) : Falha(resultado.Errors);
    }

    /// <summary>Gravação da grade (OP-E5-41): marcado concilia, desmarcado desconcilia; uma transação para a lista.</summary>
    [HttpPost]
    public async Task<IActionResult> Conciliar([FromBody] ConciliarMovimentosDto dto, [FromServices] ConciliarMovimentoHandler handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var comando = new ConciliarMovimentosCommand(dto.IdCaixaBanco, dto.DataConciliacao,
            dto.Movimentos?.Select(m => new MovimentoConciliacao(m.IdMovimentoFinanceiro, m.Marcado)).ToList());
        return Lista(await handler.ExecutarLoteAsync(comando, cancellationToken));
    }

    /// <summary>Conciliação ou desconciliação de um movimento (OP-E5-04), com a conta dele.</summary>
    [HttpPost("movimento/{id:int}")]
    public async Task<IActionResult> ConciliarMovimento(int id, [FromBody] ConciliarMovimentoDto dto,
        [FromServices] ConciliarMovimentoHandler handler, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var resultado = await handler.ExecutarAsync(new ConciliarMovimentoCommand(id, dto.Marcado, dto.DataConciliacao), cancellationToken);
        if (!resultado.IsSuccess && resultado.Errors.Any(e => e.Mensagem == MovimentoFinanceiroService.MsgNaoEncontrado))
            return NotFound();
        return Lista(resultado);
    }

    private IActionResult Lista(Result<IReadOnlyList<MovimentoFinanceiro>> resultado)
        => resultado.IsSuccess ? Ok(resultado.Value!.Select(MovimentoDtoMapper.ParaDto).ToList()) : Falha(resultado.Errors);

    private BadRequestObjectResult Falha(IReadOnlyList<ValidationError> erros)
        => BadRequest(new { message = erros.Count > 0 ? erros[0].Mensagem : "Erro de validação.", errors = erros });
}
