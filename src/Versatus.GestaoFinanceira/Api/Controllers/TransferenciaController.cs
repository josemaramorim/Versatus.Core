using Microsoft.AspNetCore.Mvc;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Handlers.Movimentos;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Services;

namespace Versatus.GestaoFinanceira.Api.Controllers;

// Contrato: specs/modulos/MOD-05/contracts/movimento.md §Transferência entre contas (E5-T07b).
// Adaptador HTTP fino (Artigo IV / Regra 17): valores padrão via TransferenciaContasPadraoService (E5-T04d2, OP-E5-40,
// VAL-E5-84/85, sem gravar) e a transferência via TransferirHandler (E5-T06c, OP-E5-39: os dois movimentos numa transação).
// Result → 400. A filial vem do usuário logado.
[ApiController]
[Route("api/financeiro/transferencia")]
public class TransferenciaController(TransferenciaContasPadraoService padrao) : ControllerBase
{
    /// <summary>Executar a ação: valida ação, data e valor e devolve as contas e operações padrão da ação.</summary>
    [HttpPost("edicao/executar")]
    public async Task<IActionResult> Executar([FromBody] ExecutarTransferenciaDto dto, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dto);
        return Estado(await padrao.ExecutarAsync(dto.Acao, dto.Data, dto.Valor, cancellationToken));
    }

    [HttpPost("edicao/conta-origem")]
    public Task<IActionResult> ContaOrigem([FromBody] EdicaoTransferenciaDto dto, CancellationToken ct)
        => Editar(dto, (e, id) => padrao.AlterarContaOrigemAsync(e, id, ct));

    [HttpPost("edicao/conta-destino")]
    public Task<IActionResult> ContaDestino([FromBody] EdicaoTransferenciaDto dto, CancellationToken ct)
        => Editar(dto, (e, id) => padrao.AlterarContaDestinoAsync(e, id, ct));

    [HttpPost("edicao/operacao-origem")]
    public Task<IActionResult> OperacaoOrigem([FromBody] EdicaoTransferenciaDto dto, CancellationToken ct)
        => Editar(dto, (e, id) => padrao.AlterarOperacaoOrigemAsync(e, id, ct));

    [HttpPost("edicao/operacao-destino")]
    public Task<IActionResult> OperacaoDestino([FromBody] EdicaoTransferenciaDto dto, CancellationToken ct)
        => Editar(dto, (e, id) => padrao.AlterarOperacaoDestinoAsync(e, id, ct));

    /// <summary>
    /// A transferência (OP-E5-39). Sem <c>ConfirmarSaldo</c> e com o valor acima do saldo do período, 400 com o erro no
    /// campo <c>ConfirmarSaldo</c> (VAL-E5-26), como no lançamento manual.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Transferir([FromBody] TransferirDto dto, [FromServices] TransferirHandler handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var resultado = await handler.ExecutarAsync(new TransferirCommand(TransferenciaDtoMapper.ParaPedido(dto), dto.Documento,
            dto.ConfirmarSaldo, dto.RateioInformado), cancellationToken);
        if (!resultado.IsSuccess)
            return Falha(resultado.Errors);

        var r = resultado.Value!;
        return Ok(new TransferenciaRealizadaDto(MovimentoDtoMapper.ParaDto(r.Origem), MovimentoDtoMapper.ParaDto(r.Destino)));
    }

    private async Task<IActionResult> Editar(EdicaoTransferenciaDto? dto, Func<EstadoTransferencia, int?, Task<Result<EstadoTransferencia>>> acao)
    {
        ArgumentNullException.ThrowIfNull(dto);
        return Estado(await acao(TransferenciaDtoMapper.ParaEstado(dto.Estado), dto.Id));
    }

    private IActionResult Estado(Result<EstadoTransferencia> resultado)
        => resultado.IsSuccess ? Ok(TransferenciaDtoMapper.ParaDto(resultado.Value!)) : Falha(resultado.Errors);

    private BadRequestObjectResult Falha(IReadOnlyList<ValidationError> erros)
        => BadRequest(new { message = erros.Count > 0 ? erros[0].Mensagem : "Erro de validação.", errors = erros });
}
