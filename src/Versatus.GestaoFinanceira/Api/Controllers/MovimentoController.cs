using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Versatus.Framework.Context;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Handlers.Movimentos;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Api.Controllers;

// Contrato: specs/modulos/MOD-05/contracts/movimento.md §Movimento (E5-T07a).
// Adaptador HTTP fino (Artigo IV / Regra 17): consultas via IMovimentoFinanceiroConsultaService; lançamento manual via os
// handlers da E5-T06b (1 transação cada); valores padrão da edição via MovimentoFinanceiroService (sem gravar); recálculo
// via o handler da E5-T06a. Result → 400; movimento inexistente → 404. Empresa e filial vêm do usuário logado.
[ApiController]
[Route("api/financeiro/movimento")]
public class MovimentoController(IMovimentoFinanceiroConsultaService consultas, IContextoExecucao contexto) : ControllerBase
{
    // ---- Consultas ------------------------------------------------------------------------------

    [HttpGet("paginado")]
    public async Task<IActionResult> ListarPaginado([FromQuery] FiltroMovimentoDto filtro, CancellationToken cancellationToken)
        => Ok(await consultas.ListarPaginadoAsync(filtro, cancellationToken));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> ObterPorId(int id, CancellationToken cancellationToken)
        => await consultas.ObterPorIdAsync(id, cancellationToken) is { } dto ? Ok(dto) : NotFound();

    /// <summary>Aba Cheque (E5-T09a, DÚVIDA-FM2): o cheque emitido do movimento; 404 se não existe ou não é de cheque emitido.</summary>
    [HttpGet("{id:int}/cheque-emitido")]
    public async Task<IActionResult> ObterChequeEmitido(int id, [FromServices] MovimentoFinanceiroService servico,
        CancellationToken cancellationToken)
        => await servico.ObterChequeEmitidoAsync(id, cancellationToken) is { } c
            ? Ok(new ChequeEmitidoMovimentoDto(c.Cheque, c.DataVencimento, c.Nominal))
            : NotFound();

    // ---- Lançamento manual (OP-E5-43 → OP-E5-01/02/03) ------------------------------------------

    /// <summary>
    /// Inclusão. Sem <c>ConfirmarSaldo</c> e com o valor acima do saldo do período, devolve 400 com o erro no campo
    /// <c>ConfirmarSaldo</c> (VAL-E5-26): a tela pergunta e reenvia confirmando (DÚVIDA-E5-12).
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Incluir([FromBody] GravarMovimentoDto dto, [FromServices] IncluirMovimentoHandler handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var resultado = await handler.ExecutarAsync(new IncluirMovimentoCommand(Entidade(dto.Movimento), dto.ConfirmarSaldo,
            dto.RateioInformado), cancellationToken);
        if (!resultado.IsSuccess)
            return Falha(resultado.Errors);

        var gravado = MovimentoDtoMapper.ParaDto(resultado.Value!);
        return CreatedAtAction(nameof(ObterPorId), new { id = gravado.IdMovimentoFinanceiro }, gravado);
    }

    /// <summary>Alteração: só histórico, documento e entidade (VAL-E5-95); a confirmação do saldo como na inclusão.</summary>
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Alterar(int id, [FromBody] GravarMovimentoDto dto, [FromServices] AlterarMovimentoHandler handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dto);
        if (dto.Movimento.IdMovimentoFinanceiro != id)
            return Falha([new ValidationError(nameof(MovimentoFinanceiro.IdMovimentoFinanceiro),
                string.Format(CultureInfo.InvariantCulture, MsgIdDivergente, dto.Movimento.IdMovimentoFinanceiro, id))]);

        var resultado = await handler.ExecutarAsync(new AlterarMovimentoCommand(Entidade(dto.Movimento), dto.ConfirmarSaldo,
            dto.RateioInformado), cancellationToken);
        return resultado.IsSuccess ? Ok(MovimentoDtoMapper.ParaDto(resultado.Value!)) : FalhaOuNaoEncontrado(resultado.Errors);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Excluir(int id, [FromServices] ExcluirMovimentoHandler handler, CancellationToken cancellationToken)
    {
        var resultado = await handler.ExecutarAsync(new ExcluirMovimentoCommand(id), cancellationToken);
        return resultado.IsSuccess ? NoContent() : FalhaOuNaoEncontrado(resultado.Errors);
    }

    // ---- Edição: valores padrão (OP-E5-05, 06), sem gravar --------------------------------------

    /// <summary>Movimento novo do lançamento manual (origem CaixaBanco); com SugerirDataAtual, a data é a do sistema.</summary>
    [HttpPost("edicao/novo")]
    public async Task<IActionResult> Novo([FromServices] MovimentoFinanceiroService servico,
        [FromServices] MovimentoFinanceiroPersistencia persistencia, CancellationToken cancellationToken)
    {
        var movimento = await servico.NovoAsync(ProcessoOrigem.CaixaBanco, cancellationToken);
        await persistencia.AplicarMovimentoPeriodoAsync(movimento, cancellationToken);                 // FM-B1 (SetMovimentoPeriodo)
        return Ok(MovimentoDtoMapper.ParaEdicaoDto(movimento));
    }

    /// <summary>Troca da conta: zera a operação que não é do tipo da conta (e os padrões dela).</summary>
    [HttpPost("edicao/caixa-banco")]
    public async Task<IActionResult> CaixaBanco([FromBody] EdicaoMovimentoIdDto dto, [FromServices] MovimentoFinanceiroService s, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var conferencia = await s.ConferirCaixaBancoEscolhidoAsync(dto.Id, ct);                        // FM-B3 (VAL-E5-94, VAL-E3-10)
        if (!conferencia.IsValid)
            return Falha(conferencia.Errors);
        return await Editar(dto.Movimento, m => s.AlterarCaixaBancoAsync(m, dto.Id, ct));
    }

    /// <summary>Troca da operação: VAL-E5-19, conciliação automática, histórico padrão, natureza e movimento de entidade.</summary>
    [HttpPost("edicao/operacao")]
    public Task<IActionResult> Operacao([FromBody] EdicaoMovimentoIdDto dto, [FromServices] MovimentoFinanceiroService s, CancellationToken ct)
        => Editar(dto?.Movimento, m => s.AlterarOperacaoAsync(m, dto!.Id, ct));

    /// <summary>Troca da natureza do movimento (VAL-E5-18).</summary>
    [HttpPost("edicao/natureza")]
    public Task<IActionResult> Natureza([FromBody] EdicaoMovimentoNaturezaDto dto, [FromServices] MovimentoFinanceiroService s,
        CancellationToken ct)
        => Editar(dto?.Movimento, m => s.AlterarNaturezaAsync(m, dto!.Natureza ?? 0, ct));

    /// <summary>Troca da natureza da entidade (VAL-E5-18).</summary>
    [HttpPost("edicao/natureza-entidade")]
    public Task<IActionResult> NaturezaEntidade([FromBody] EdicaoMovimentoNaturezaDto dto, [FromServices] MovimentoFinanceiroService s,
        CancellationToken ct)
        => Editar(dto?.Movimento, m => s.AlterarNaturezaEntidadeAsync(m, dto!.Natureza, ct));

    /// <summary>Liga ou desliga o movimento de entidade: ao ligar, a entidade informada é limpa.</summary>
    [HttpPost("edicao/lanca-movto-entidade")]
    public Task<IActionResult> LancaMovtoEntidade([FromBody] EdicaoMovimentoLancaEntidadeDto dto)
        => Editar(dto?.Movimento, m => Task.FromResult(Result<MovimentoFinanceiro>.Ok(
            MovimentoFinanceiroService.AlterarLancaMovtoEntidade(m, dto!.LancaMovtoEntidade))));

    // ---- Recálculo do saldo financeiro (OP-E5-44) -----------------------------------------------

    [HttpPost("recalculo-saldo")]
    public async Task<IActionResult> RecalcularSaldo([FromBody] RecalcularSaldoDto dto, [FromServices] RecalcularSaldoCaixaBancoHandler handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var resultado = await handler.ExecutarAsync(new RecalcularSaldoCaixaBancoCommand(dto.Data, dto.IdCaixaBanco, dto.TodasContasCaixa,
            dto.TodasContasBanco), cancellationToken);
        return resultado.IsSuccess ? Ok(new { message = resultado.Value }) : Falha(resultado.Errors);
    }

    // ---- Apoio ----------------------------------------------------------------------------------

    public const string MsgIdDivergente = "O movimento do corpo ({0}) não é o da rota ({1}).";

    private MovimentoFinanceiro Entidade(MovimentoEdicaoDto dto) => MovimentoDtoMapper.ParaEntidade(dto, contexto.IdFilial);

    private async Task<IActionResult> Editar(MovimentoEdicaoDto? dto, Func<MovimentoFinanceiro, Task<Result<MovimentoFinanceiro>>> acao)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var resultado = await acao(Entidade(dto));
        return resultado.IsSuccess ? Ok(MovimentoDtoMapper.ParaEdicaoDto(resultado.Value!)) : Falha(resultado.Errors);
    }

    private IActionResult FalhaOuNaoEncontrado(IReadOnlyList<ValidationError> erros)
        => erros.Any(e => e.Mensagem == MovimentoFinanceiroService.MsgNaoEncontrado) ? NotFound() : Falha(erros);

    private BadRequestObjectResult Falha(IReadOnlyList<ValidationError> erros)
        => BadRequest(new { message = erros.Count > 0 ? erros[0].Mensagem : "Erro de validação.", errors = erros });
}
