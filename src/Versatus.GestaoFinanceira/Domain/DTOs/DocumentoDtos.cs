using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.DTOs;

// Campos = colunas mapeadas de FINDOCUMENTO e filhos — analysis/E4-documento.md §2 e E4-parcela.md §2.
// Consultas de contracts/documento.md (E4-T05a). Os DTOs de entrada das operações são do E4-T07.

/// <summary>Filtro da consulta paginada de documentos (contracts/documento.md).</summary>
public sealed record FiltroDocumentoDto(
    int? IdEntidade = null,
    PagarReceberTipo? PagarReceber = null,
    SituacaoDocumento? IdSituacao = null,
    int? IdOperacao = null,
    string? NumeroDocumento = null,
    DateTime? EmissaoDe = null,
    DateTime? EmissaoAte = null,
    DateTime? VencimentoDe = null,
    DateTime? VencimentoAte = null,
    int Page = 1,
    int Limit = 10);

/// <summary>Linha da grade de documentos.</summary>
public sealed record DocumentoListaDto(
    int IdDocumento,
    int IdFilial,
    string? NumeroDocumento,
    int IdEntidade,
    PagarReceberTipo PagarReceber,
    SituacaoDocumento IdSituacao,
    int IdOperacao,
    DateTime DataEmissao,
    decimal Valor,
    decimal? ValorParcelado,
    decimal? ValorLiquidado,
    decimal? ValorCancelado,
    string? NomeEntidade = null,
    string? DescricaoOperacao = null);

/// <summary>Cabeçalho do documento (FINDOCUMENTO, 32 colunas).</summary>
public sealed record DocumentoDto(
    int IdDocumento,
    int IdFilial,
    int IdTipoDocumento,
    string? NumeroDocumento,
    int IdOperacao,
    SituacaoDocumento IdSituacao,
    int IdCondicaoPagamento,
    int IdIndiceEconomico,
    DateTime DataEmissao,
    decimal Valor,
    decimal? ValorLiquidado,
    decimal? ValorRevertido,
    decimal? ValorParcelado,
    int IdEntidade,
    PagarReceberTipo PagarReceber,
    int IdIndiceConversao,
    decimal? ValorConvertido,
    ProcessoOrigem? IdProcessoOrigem,
    int? IdOrigem,
    string? Historico,
    decimal? ValorCancelado,
    int? IdUsuarioLiberacao,
    DateTime? DataLiberacao,
    DateTime? HoraLiberacao,
    bool DocumentoLiberado,
    string? NumeroCedente,
    int? IdUsuarioInclusao,
    DateTime? DataInclusao,
    DateTime? HoraInclusao,
    int? IdUsuarioAlteracao,
    DateTime? DataAlteracao,
    DateTime? HoraAlteracao);

/// <summary>Documento com o agregado inteiro (contracts/documento.md — /completo).</summary>
public sealed record DocumentoCompletoDto(
    DocumentoDto Documento,
    IReadOnlyList<DocumentoParcelaDto> Parcelas,
    IReadOnlyList<DocumentoTributoDto> Tributos,
    IReadOnlyList<DoctoItemFinanceiroDto> ItensFinanceiros,
    IReadOnlyList<DocumentoComissionadoDto> Comissionados,
    DocumentoCartaoDto? Cartao);

public sealed record DocumentoTributoDto(int IdTributo, int? IdClasse, decimal BaseCalculo, decimal Percentual, decimal Valor);

public sealed record DoctoItemFinanceiroDto(
    int IdDoctoItemFinanceiro,
    int IdItemFinanceiro,
    ItemFinanceiroAplicar IdAplicar,
    ItemFinanceiroAplicacao IdAplicacao,
    int? Dias,
    decimal Valor,
    bool? AplicarComissao);

public sealed record DocumentoComissionadoDto(int IdComissionado, decimal? Percentual);

public sealed record DocumentoCartaoDto(int IdBandeiraCartao, string? NumeroAutorizacao, TipoCartao TipoCartao, decimal? Taxa);

/// <summary>Filtro da consulta paginada de parcelas (contracts/documento.md).</summary>
public sealed record FiltroParcelaDto(
    int? IdEntidade = null,
    SituacaoDocumento? IdSituacao = null,
    int? IdPortador = null,
    DateTime? VencimentoDe = null,
    DateTime? VencimentoAte = null,
    bool? Boleto = null,
    int Page = 1,
    int Limit = 10,
    PagarReceberTipo? PagarReceber = null,
    DateTime? EmissaoDe = null,
    DateTime? EmissaoAte = null,
    string? NumeroDocumento = null);

/// <summary>Linha da grade de parcelas (com os dados do documento).</summary>
public sealed record DocumentoParcelaListaDto(
    int IdDocumentoParcela,
    int IdFilial,
    int IdDocumento,
    string? NumeroDocumento,
    int IdEntidade,
    PagarReceberTipo PagarReceber,
    int NumeroParcela,
    SituacaoDocumento IdSituacao,
    int IdPortador,
    DateTime DataVencimento,
    decimal Valor,
    decimal? ValorLiquidado,
    decimal? ValorCancelado,
    bool Boleto,
    // E4-T09b (DÚVIDA-FC1): colunas da FConsultaParcelaFinanceiro. Sigla e nome só para os ids da página.
    string? Complemento = null,
    decimal ValorPendente = 0m,
    string? SiglaTipoDocumento = null,
    string? NomeEntidade = null);

/// <summary>Parcela (FINDOCUMENTOPARCELA, 54 colunas mapeadas).</summary>
public sealed record DocumentoParcelaDto(
    int IdDocumentoParcela,
    int IdFilial,
    int IdDocumento,
    int NumeroParcela,
    bool Ativo,
    SituacaoDocumento IdSituacao,
    RegistroDocumentoTipo TipoRegistro,
    int IdPortador,
    DateTime DataVencimento,
    decimal Valor,
    decimal? ValorLiquidado,
    decimal? ValorRevertido,
    decimal? ValorConvertido,
    DateTime? DataUltimaLiquidacao,
    decimal? ItemFinanceiroConvertido,
    decimal? ItemFinanceiro,
    bool? AVista,
    int IdFormaCobranca,
    int? IdCaixaBanco,
    DateTime? DataCobranca,
    DateTime? HoraCobranca,
    int? IdCobrador,
    decimal? ValorCancelado,
    int? IdUsuarioAprovacao,
    DateTime? DataAprovacao,
    DateTime? HoraAprovacao,
    bool DocumentoAprovado,
    int? IdBanco,
    string? NumeroAgencia,
    string? DigitoAgencia,
    string? ContaCorrente,
    string? DigitoConta,
    string? Favorecido,
    string? TipoConta,
    string? CpfCnpjFavorecido,
    string? Complemento,
    int? IdProgramacaoCobrancaUltimo,
    BoletoParcelaDto Boleto,
    IReadOnlyList<DocumentoMovtoDto> Movimentos);

/// <summary>[E14] Boleto / remessa da parcela — só leitura no E4.</summary>
public sealed record BoletoParcelaDto(
    bool Boleto,
    string? NossoNumero,
    string? NossoNumeroDigito,
    string? CodigoBarras,
    string? LinhaDigitavel,
    string? CodigoBarraFormatado,
    string? NossoNumeroFormatado,
    string? AgenciaCodigoCedenteFormatado,
    string? NomeArquivoRemessa,
    DateTime? DataArquivoRemessa,
    DateTime? HoraArquivoRemessa,
    DateTime? DataProcessamentoBoleto,
    string? InstrucaoComplementar,
    string? MensagemErroEnvioEmailBoleto,
    int? StatusEnvioEmailBoleto,
    decimal? NossoNumeroSequencial,
    bool? Remessa);

/// <summary>Movimento da parcela (FINDOCUMENTOMOVTO) com os itens financeiros.</summary>
public sealed record DocumentoMovtoDto(
    int IdDocumentoMovto,
    int IdFilialMovimento,
    int IdOperacao,
    TipoDocumentoMovimento TipoMovimento,
    int IdIndiceLiquidacao,
    DateTime DataMovimento,
    decimal Valor,
    decimal ValorMovimento,
    decimal? ValorMovimentoConvertido,
    decimal? VariacaoCambial,
    decimal? ValorConvertido,
    int IdPortador,
    ProcessoOrigem IdProcessoOrigem,
    int IdOrigem,
    int? IdCobrador,
    int? IdUsuarioAprovacao,
    DateTime? DataAprovacao,
    IReadOnlyList<DoctoMovtoItemFinanceiroDto> ItensFinanceiros);

public sealed record DoctoMovtoItemFinanceiroDto(
    int IdItemFinanceiro,
    ItemFinanceiroAplicar IdAplicar,
    ItemFinanceiroAplicacao IdAplicacao,
    int? Dias,
    decimal Valor,
    decimal ValorCalculado,
    decimal? ValorOriginal,
    decimal? ValorCalculadoOriginal,
    bool AplicarComissao);
