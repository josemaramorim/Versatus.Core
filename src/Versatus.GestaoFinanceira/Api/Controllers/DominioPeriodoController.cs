using Microsoft.AspNetCore.Mvc;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Handlers.Periodo;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Services;

namespace Versatus.GestaoFinanceira.Api.Controllers;

// Contrato: specs/modulos/MOD-05/contracts/dominio-periodo.md §DominioPeriodo (E2-T06).
// Adaptador HTTP fino (Artigo IV / Regra 17): consultas via IPeriodosAbertosService/IDominioService e
// operações via os handlers do E2-T05 (1 transação cada), injetados por ação. Result → 400.
// Operações sobre o usuário logado (IContextoExecucao) — empresa/filial vêm do contexto, não da rota.
[ApiController]
[Route("api/financeiro/dominio-periodo")]
public class DominioPeriodoController(IPeriodosAbertosService periodosAbertos) : ControllerBase
{
    // ---- Consultas (OP-E2-13/14/18) ----------------------------------------------------------

    /// <summary>Situação do período do usuário (sem <c>idUsuario</c>, o logado) — PeriodosAbertos.PeriodoAberto.</summary>
    [HttpGet("status")]
    public async Task<IActionResult> ObterStatus([FromQuery] int? idUsuario, CancellationToken cancellationToken)
        => Ok(new PeriodoStatusDto(await periodosAbertos.PeriodoAbertoAsync(idUsuario, cancellationToken)));

    /// <summary>Período aberto do usuário logado (VAL-E2-42) — PeriodosAbertos.RetornarIdPeriodo.</summary>
    [HttpGet("atual")]
    public async Task<IActionResult> ObterAtual(CancellationToken cancellationToken)
    {
        var resultado = await periodosAbertos.RetornarIdPeriodoAsync(cancellationToken);
        return resultado.IsSuccess ? Ok(new PeriodoAtualDto(resultado.Value)) : Falha(resultado.Errors);
    }

    /// <summary>Usuário, caixa e situação de um período — PeriodosAbertos.GetInfoPeriodo.</summary>
    [HttpGet("{id:int}/info")]
    public async Task<IActionResult> ObterInfo(int id, CancellationToken cancellationToken)
        => Ok(await periodosAbertos.ObterInfoPeriodoAsync(id, cancellationToken));

    /// <summary>Valor do lançamento de abertura — DominioPeriodo.RetornarValorAbertura.</summary>
    [HttpGet("{id:int}/valor-abertura")]
    public async Task<IActionResult> ObterValorAbertura(int id, [FromServices] IDominioService dominios, CancellationToken cancellationToken)
        => Ok(new ValorAberturaDto(await dominios.ObterValorAberturaAsync(id, cancellationToken)));

    /// <summary>Caixas com período aberto na filial — PeriodosAbertos.RetornarListaCaixaPeriodo.</summary>
    [HttpGet("caixas-abertos")]
    public async Task<IActionResult> ListarCaixasAbertos(CancellationToken cancellationToken)
        => Ok(await periodosAbertos.ListarCaixasComPeriodoAbertoAsync(cancellationToken));

    /// <summary>Pode trocar o caixa/banco do movimento — Dominio.EditarCaixaBancoDominioPeriodo (OP-E2-14).</summary>
    [HttpGet("pode-editar-caixa-banco")]
    public async Task<IActionResult> PodeEditarCaixaBanco([FromQuery] bool validarBanco, CancellationToken cancellationToken)
        => Ok(new PodeEditarCaixaBancoDto(await periodosAbertos.PodeEditarCaixaBancoAsync(validarBanco, cancellationToken)));

    /// <summary>
    /// Conferência do fechamento do período (OP-E2-15): formas com saldo, divergentes e totais. Sem
    /// <c>formas</c> informadas = tudo zerado, como a tela ao abrir.
    /// </summary>
    [HttpPost("{id:int}/fechamento/conferencia")]
    public async Task<IActionResult> ConferirFechamento(int id, [FromBody] IReadOnlyList<FormaInformadaDto>? formas,
        [FromServices] FechamentoPeriodoService fechamento, CancellationToken cancellationToken)
    {
        var resultado = await fechamento.CarregarAsync(id, PeriodoDtoMapper.ParaInformadas(formas), cancellationToken);
        return resultado.IsSuccess ? Ok(resultado.Value!.ParaDto()) : Falha(resultado.Errors);
    }

    // ---- Operações (OP-E2-03..08) — 1 transação por handler -----------------------------------

    [HttpPost("abrir")]
    public async Task<IActionResult> Abrir([FromBody] AbrirPeriodoDto dto, [FromServices] AbrirPeriodoHandler handler,
        CancellationToken cancellationToken)
        => Periodo(await handler.ExecutarAsync(dto.ParaComando(), cancellationToken));

    [HttpPost("fechar")]
    public async Task<IActionResult> Fechar([FromBody] FecharPeriodoDto dto, [FromServices] FecharPeriodoHandler handler,
        CancellationToken cancellationToken)
        => Periodo(await handler.ExecutarAsync(dto.ParaComando(), cancellationToken));

    [HttpPost("suprimento-dinheiro")]
    public async Task<IActionResult> SuprimentoDinheiro([FromBody] SuprimentoDinheiroDto dto,
        [FromServices] SuprimentoDinheiroHandler handler, CancellationToken cancellationToken)
    {
        var resultado = await handler.ExecutarAsync(dto.ParaComando(), cancellationToken);
        return resultado.IsSuccess ? Ok(new LanctoPeriodoDto(resultado.Value)) : Falha(resultado.Errors);
    }

    [HttpPost("padrao/abrir")]
    public async Task<IActionResult> AbrirPadrao([FromBody] AbrirDominioPadraoDto dto, [FromServices] AbrirDominioPadraoHandler handler,
        CancellationToken cancellationToken)
        => Periodo(await handler.ExecutarAsync(dto.ParaComando(), cancellationToken));

    [HttpPost("padrao/fechar")]
    public async Task<IActionResult> FecharPadrao([FromServices] FecharDominioPadraoHandler handler, CancellationToken cancellationToken)
        => Periodo(await handler.ExecutarAsync(cancellationToken));

    private IActionResult Periodo(Result<int> resultado)
        => resultado.IsSuccess ? Ok(new OperacaoPeriodoDto(resultado.Value)) : Falha(resultado.Errors);

    private BadRequestObjectResult Falha(IReadOnlyList<ValidationError> erros)
        => BadRequest(new { message = erros.Count > 0 ? erros[0].Mensagem : "Erro de validação.", errors = erros });
}
