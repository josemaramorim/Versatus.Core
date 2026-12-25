using Microsoft.AspNetCore.Mvc;
using Versatus.Framework.Context;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Services;

namespace Versatus.GestaoFinanceira.Api.Controllers;

// Contrato: specs/modulos/MOD-05/contracts/documento.md §Consulta de parcelas (E4-T08a).
// Só consultas (OP-E4-27) via IDocumentoService; a manutenção da parcela é PUT /documento/{id}/manutencao
// (a FDocumentoManutencao grava documento e parcelas numa transação). Filial do usuário logado.
[ApiController]
[Route("api/financeiro/parcela")]
public class ParcelaController(IDocumentoService service, IContextoExecucao contexto) : ControllerBase
{
    [HttpGet("paginado")]
    public async Task<IActionResult> ListarPaginado([FromQuery] FiltroParcelaDto filtro, CancellationToken cancellationToken)
        => Ok(await service.ListarParcelasPaginadoAsync(filtro, cancellationToken));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> ObterPorId(int id, CancellationToken cancellationToken)
        => await service.ObterParcelaAsync(contexto.IdFilial, id, cancellationToken) is { } dto ? Ok(dto) : NotFound();

    [HttpGet("{id:int}/movimentos")]
    public async Task<IActionResult> ListarMovimentos(int id, CancellationToken cancellationToken)
        => Ok(await service.ListarMovimentosDaParcelaAsync(contexto.IdFilial, id, cancellationToken));

    [HttpGet("{id:int}/liquidacoes")]
    public async Task<IActionResult> ListarLiquidacoes(int id, CancellationToken cancellationToken)
        => Ok(await service.ListarLiquidacoesDaParcelaAsync(contexto.IdFilial, id, cancellationToken));
}
