using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Versatus.Framework.Context;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Handlers.Documentos;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Services;

namespace Versatus.GestaoFinanceira.Api.Controllers;

// Contrato: specs/modulos/MOD-05/contracts/documento.md (E4-T08a).
// Adaptador HTTP fino (Artigo IV / Regra 17): consultas via IDocumentoService; operações via os handlers do E4-T07
// (1 transação cada) e edição via DocumentoPersistencia (sem gravar), injetados por ação. Result → 400; documento
// inexistente → 404. Empresa e filial vêm do usuário logado (IContextoExecucao), como no E2 — decisão do usuário
// 2026-12-25.
[ApiController]
[Route("api/financeiro/documento")]
public class DocumentoController(IDocumentoService service, IContextoExecucao contexto) : ControllerBase
{
    // ---- Consultas (OP-E4-27) -------------------------------------------------------------------

    [HttpGet("paginado")]
    public async Task<IActionResult> ListarPaginado([FromQuery] FiltroDocumentoDto filtro, CancellationToken cancellationToken)
        => Ok(await service.ListarPaginadoAsync(filtro, cancellationToken));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> ObterPorId(int id, CancellationToken cancellationToken)
        => await service.ObterPorIdAsync(id, contexto.IdFilial, cancellationToken) is { } dto ? Ok(dto) : NotFound();

    [HttpGet("{id:int}/completo")]
    public async Task<IActionResult> ObterCompleto(int id, CancellationToken cancellationToken)
        => await service.ObterCompletoAsync(id, contexto.IdFilial, cancellationToken) is { } dto ? Ok(dto) : NotFound();

    /// <summary>DocumentoParcela.Retornar(idDocumento, numeroParcela, idFilial).</summary>
    [HttpGet("{id:int}/parcela/{numeroParcela:int}")]
    public async Task<IActionResult> ObterParcelaPorNumero(int id, int numeroParcela, CancellationToken cancellationToken)
        => await service.ObterParcelaPorNumeroAsync(id, numeroParcela, contexto.IdFilial, cancellationToken) is { } dto ? Ok(dto) : NotFound();

    [HttpGet("{id:int}/possui-movimento")]
    public async Task<IActionResult> PossuiMovimento(int id, CancellationToken cancellationToken)
        => Ok(await service.PossuiMovimentoAsync(id, contexto.IdFilial, cancellationToken));

    [HttpGet("{id:int}/possui-boleto")]
    public async Task<IActionResult> PossuiBoleto(int id, CancellationToken cancellationToken)
        => Ok(await service.PossuiBoletoAsync(id, contexto.IdFilial, cancellationToken));

    // ---- Operações (OP-E4-01/02/10/12) — 1 transação por handler -------------------------------

    [HttpPost]
    public async Task<IActionResult> Incluir([FromBody] GravarDocumentoDto dto, [FromServices] IncluirDocumentoHandler handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var resultado = await handler.ExecutarAsync(
            new IncluirDocumentoCommand(DocumentoEdicaoMapper.ParaEntidade(dto.Documento, contexto.IdFilial), Ajuste(dto.Parcelas)),
            cancellationToken);
        if (!resultado.IsSuccess)
            return Falha(resultado.Errors);

        var gravado = resultado.Value!;
        return CreatedAtAction(nameof(ObterCompleto), new { id = gravado.IdDocumento }, DocumentoDtoMapper.ParaCompletoDto(gravado));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Alterar(int id, [FromBody] GravarDocumentoDto dto, [FromServices] AlterarDocumentoHandler handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dto);
        if (dto.Documento.IdDocumento != id)
            return Falha([new ValidationError("IdDocumento", string.Format(CultureInfo.InvariantCulture, MsgIdDivergente,
                dto.Documento.IdDocumento, id))]);

        var resultado = await handler.ExecutarAsync(
            new AlterarDocumentoCommand(DocumentoEdicaoMapper.ParaEntidade(dto.Documento, contexto.IdFilial), Ajuste(dto.Parcelas)),
            cancellationToken);
        return resultado.IsSuccess ? Ok(DocumentoDtoMapper.ParaCompletoDto(resultado.Value!)) : FalhaOuNaoEncontrado(resultado.Errors);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Excluir(int id, [FromServices] ExcluirDocumentoHandler handler, CancellationToken cancellationToken)
    {
        var resultado = await handler.ExecutarAsync(new ExcluirDocumentoCommand(id), cancellationToken);
        return resultado.IsSuccess ? NoContent() : FalhaOuNaoEncontrado(resultado.Errors);
    }

    [HttpPost("{id:int}/cancelar")]
    public async Task<IActionResult> Cancelar(int id, [FromBody] CancelarDocumentoDto dto, [FromServices] CancelarDocumentoHandler handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var resultado = await handler.ExecutarAsync(new CancelarDocumentoCommand(id, dto.Parcelas ?? [], dto.Motivo, dto.DataMovimento),
            cancellationToken);
        if (!resultado.IsSuccess)
            return FalhaOuNaoEncontrado(resultado.Errors);

        var c = resultado.Value!;
        return Ok(new DoctoCanceladoDto(c.IdDoctoCancelado, c.IdDocumento, c.DataMovto, c.Motivo,
            [.. c.Parcelas.Select(p => p.IdDocumentoParcela)]));
    }

    [HttpPut("{id:int}/manutencao")]
    public async Task<IActionResult> Manutencao(int id, [FromBody] ManutencaoDocumentoDto dto, [FromServices] ManutencaoDocumentoHandler handler,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var comando = new ManutencaoDocumento(id, dto.NumeroDocumento, dto.NumeroCedente, dto.Historico,
            dto.Parcelas?.Select(p => new ParcelaManutencao(p.IdDocumentoParcela, p.Boleto, p.Remessa, p.IdPortador, p.IdFormaCobranca,
                p.IdBanco, p.NumeroAgencia, p.DigitoAgencia, p.ContaCorrente, p.DigitoConta, p.Favorecido, p.TipoConta,
                p.CpfCnpjFavorecido, p.Complemento, p.AVista)).ToList(),
            dto.ItensFinanceiros?.Select(i => DocumentoEdicaoMapper.ParaEntidade(i, id, contexto.IdFilial)).ToList(),
            dto.AlterarRateio);
        var resultado = await handler.ExecutarAsync(comando, cancellationToken);
        return resultado.IsSuccess ? Ok(DocumentoDtoMapper.ParaCompletoDto(resultado.Value!)) : FalhaOuNaoEncontrado(resultado.Errors);
    }

    // ---- Edição: valores padrão da FDocumento (E4-T07a2), sem gravar ----------------------------

    [HttpPost("edicao/acao-padrao")]
    public Task<IActionResult> AcaoPadrao([FromBody] DocumentoEdicaoDto dto, [FromServices] DocumentoPersistencia p, CancellationToken ct)
        => Editar(dto, d => p.AplicarAcaoPadraoAsync(d, ct));

    [HttpPost("edicao/pagar-receber")]
    public Task<IActionResult> PagarReceber([FromBody] EdicaoPagarReceberDto dto, [FromServices] DocumentoPersistencia p, CancellationToken ct)
        => Editar(dto.Documento, d => p.DefinirPagarReceberAsync(d, dto.PagarReceber, ct));

    [HttpPost("edicao/entidade")]
    public Task<IActionResult> Entidade([FromBody] EdicaoIdDto dto, [FromServices] DocumentoPersistencia p, CancellationToken ct)
        => Editar(dto.Documento, d => p.DefinirEntidadeAsync(d, dto.Id, ct));

    [HttpPost("edicao/operacao")]
    public Task<IActionResult> Operacao([FromBody] EdicaoIdDto dto, [FromServices] DocumentoPersistencia p, CancellationToken ct)
        => Editar(dto.Documento, d => p.DefinirOperacaoAsync(d, dto.Id, ct));

    /// <summary>Aplica a condição de pagamento (gera as parcelas); reaplica mesmo sem troca de condição.</summary>
    [HttpPost("edicao/condicao-pagamento")]
    public Task<IActionResult> CondicaoPagamento([FromBody] EdicaoIdDto dto, [FromServices] DocumentoPersistencia p, CancellationToken ct)
        => Editar(dto.Documento, d => p.DefinirCondicaoPagamentoAsync(d, dto.Id, reaplicar: true, ct));

    [HttpPost("edicao/valor")]
    public Task<IActionResult> Valor([FromBody] EdicaoValorDto dto, [FromServices] DocumentoPersistencia p, CancellationToken ct)
        => Editar(dto.Documento, d => p.DefinirValorAsync(d, dto.Valor, ct));

    [HttpPost("edicao/tributo/adicionar")]
    public Task<IActionResult> AdicionarTributo([FromBody] EdicaoIdDto dto, [FromServices] DocumentoPersistencia p, CancellationToken ct)
        => Editar(dto.Documento, d => p.AdicionarTributoAsync(d, dto.Id, ct));

    [HttpPost("edicao/tributo/remover")]
    public Task<IActionResult> RemoverTributo([FromBody] EdicaoIdDto dto, [FromServices] DocumentoPersistencia p, CancellationToken ct)
        => Editar(dto.Documento, d => Tributo(d, dto.Id) is { } t ? p.RemoverTributoAsync(d, t, ct) : TributoAusente(dto.Id));

    [HttpPost("edicao/tributo/percentual")]
    public Task<IActionResult> PercentualTributo([FromBody] EdicaoTributoDto dto, [FromServices] DocumentoPersistencia p, CancellationToken ct)
        => Editar(dto.Documento, d => Tributo(d, dto.IdTributo) is { } t
            ? p.DefinirPercentualTributoAsync(d, t, dto.Valor, ct) : TributoAusente(dto.IdTributo));

    [HttpPost("edicao/tributo/valor")]
    public Task<IActionResult> ValorTributo([FromBody] EdicaoTributoDto dto, [FromServices] DocumentoPersistencia p, CancellationToken ct)
        => Editar(dto.Documento, d => Tributo(d, dto.IdTributo) is { } t
            ? p.DefinirValorTributoAsync(d, t, dto.Valor, ct) : TributoAusente(dto.IdTributo));

    /// <summary>
    /// E4-T09a2 — se o tipo de documento é sequencial (GLOTIPODOCUMENTO): a tela trava o número (UI-D04,
    /// HabilitaSequencial) e só exige o número quando não é (VAL-E4-02). Tipo inexistente → 404.
    /// </summary>
    [HttpGet("tipo-documento/{id:int}/sequencial")]
    public async Task<IActionResult> TipoDocumentoSequencial(int id, [FromServices] ICadastroDocumentoConsulta cadastro, CancellationToken ct)
        => await cadastro.ObterTipoDocumentoAsync(id, ct) is { } tipo ? Ok(tipo.Sequencial) : NotFound();

    [HttpPost("edicao/item-financeiro/adicionar")]
    public Task<IActionResult> AdicionarItemFinanceiro([FromBody] EdicaoIdDto dto, [FromServices] DocumentoPersistencia p, CancellationToken ct)
        => Editar(dto.Documento, d => p.AdicionarItemFinanceiroAsync(d, dto.Id, ct));

    [HttpPost("edicao/item-financeiro/remover")]
    public Task<IActionResult> RemoverItemFinanceiro([FromBody] EdicaoIdDto dto, [FromServices] DocumentoPersistencia p, CancellationToken ct)
        => Editar(dto.Documento, d => Task.FromResult(d.ItensFinanceiros.FirstOrDefault(i => i.IdItemFinanceiro == dto.Id) is { } item
            ? p.RemoverItemFinanceiro(d, item)
            : Result<Documento>.Fail(new ValidationError("ItensFinanceiros",
                string.Format(CultureInfo.InvariantCulture, MsgItemAusente, dto.Id)))));

    /// <summary>Taxa do cartão a partir do item financeiro (Id = IdItemFinanceiro do item alterado).</summary>
    [HttpPost("edicao/taxa-cartao")]
    public Task<IActionResult> TaxaCartao([FromBody] EdicaoIdDto dto, [FromServices] DocumentoPersistencia p, CancellationToken ct)
        => Editar(dto.Documento, d => d.ItensFinanceiros.FirstOrDefault(i => i.IdItemFinanceiro == dto.Id) is { } item
            ? p.SincronizarTaxaCartaoAsync(d, item, ct)
            : Task.FromResult(Result<Documento>.Fail(new ValidationError("ItensFinanceiros",
                string.Format(CultureInfo.InvariantCulture, MsgItemAusente, dto.Id)))));

    [HttpPost("edicao/valor-convertido")]
    public async Task<IActionResult> ValorConvertido([FromBody] DocumentoEdicaoDto dto, [FromServices] DocumentoPersistencia p,
        CancellationToken cancellationToken)
    {
        var resultado = await p.ConverterValorAsync(DocumentoEdicaoMapper.ParaEntidade(dto, contexto.IdFilial), cancellationToken);
        return resultado.IsSuccess ? Ok(new ValorConvertidoDto(resultado.Value)) : Falha(resultado.Errors);
    }

    // ---- Apoio ----------------------------------------------------------------------------------

    public const string MsgIdDivergente = "O documento do corpo ({0}) não é o da rota ({1}).";
    public const string MsgTributoAusente = "O tributo {0} não está no documento.";
    public const string MsgItemAusente = "O item financeiro {0} não está no documento.";

    private async Task<IActionResult> Editar(DocumentoEdicaoDto dto, Func<Documento, Task<Result<Documento>>> acao)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var resultado = await acao(DocumentoEdicaoMapper.ParaEntidade(dto, contexto.IdFilial));
        return resultado.IsSuccess ? Ok(DocumentoEdicaoMapper.ParaDto(resultado.Value!)) : Falha(resultado.Errors);
    }

    private static DocumentoTributo? Tributo(Documento documento, int idTributo)
        => documento.Tributos.FirstOrDefault(t => t.IdTributo == idTributo);

    private static Task<Result<Documento>> TributoAusente(int idTributo)
        => Task.FromResult(Result<Documento>.Fail(new ValidationError("Tributos",
            string.Format(CultureInfo.InvariantCulture, MsgTributoAusente, idTributo))));

    private static AjusteParcelas Ajuste(AjusteParcelasDto ajuste) => ajuste switch
    {
        AjusteParcelasDto.GerarPelaCondicao => AjusteParcelas.GerarPelaCondicao,
        AjusteParcelasDto.RecalcularValores => AjusteParcelas.RecalcularValores,
        _ => AjusteParcelas.Nenhum,
    };

    private IActionResult FalhaOuNaoEncontrado(IReadOnlyList<ValidationError> erros)
        => erros.Any(e => e.Mensagem == DocumentoPersistencia.MsgNaoEncontrado) ? NotFound() : Falha(erros);

    private BadRequestObjectResult Falha(IReadOnlyList<ValidationError> erros)
        => BadRequest(new { message = erros.Count > 0 ? erros[0].Mensagem : "Erro de validação.", errors = erros });
}
