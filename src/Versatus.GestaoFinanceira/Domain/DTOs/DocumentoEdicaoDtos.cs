using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.DTOs;

// Contrato: specs/modulos/MOD-05/contracts/documento.md §Operações e §Edição (E4-T08a).
// Entrada das operações do documento: o documento em edição (FDocumento) com o que a tela edita. Os valores que
// a gravação preserva do documento gravado (liquidado, cancelado, revertido, auditoria, liberação; na parcela,
// aprovação e boleto) não entram — a alteração os mantém (E4-T07a1). A resposta da edição volta neste mesmo
// formato, para a tela seguir editando (API sem estado).

/// <summary>Documento em edição (FDocumento): cabeçalho + listas.</summary>
public sealed record DocumentoEdicaoDto(
    int IdDocumento,
    int IdTipoDocumento,
    string? NumeroDocumento,
    int IdOperacao,
    int IdCondicaoPagamento,
    int IdIndiceEconomico,
    int IdIndiceConversao,
    int IdPortador,
    int IdFormaCobranca,
    int IdEntidade,
    PagarReceberTipo PagarReceber,
    DateTime DataEmissao,
    decimal Valor,
    decimal? ValorParcelado,
    decimal? ValorConvertido,
    string? Historico,
    string? NumeroCedente,
    ProcessoOrigem? IdProcessoOrigem,
    int? IdOrigem,
    SituacaoDocumento IdSituacao,
    IReadOnlyList<ParcelaEdicaoDto>? Parcelas = null,
    IReadOnlyList<DocumentoTributoDto>? Tributos = null,
    IReadOnlyList<ItemFinanceiroEdicaoDto>? ItensFinanceiros = null,
    IReadOnlyList<DocumentoComissionadoDto>? Comissionados = null,
    DocumentoCartaoDto? Cartao = null);

/// <summary>Parcela em edição (grade de parcelas da FDocumento).</summary>
public sealed record ParcelaEdicaoDto(
    int IdDocumentoParcela,
    int NumeroParcela,
    DateTime DataVencimento,
    decimal Valor,
    int IdPortador,
    int IdFormaCobranca,
    SituacaoDocumento IdSituacao = SituacaoDocumento.Aberto,
    bool Ativo = true,
    RegistroDocumentoTipo TipoRegistro = RegistroDocumentoTipo.Normal,
    int? IdCobrador = null,
    bool? AVista = null,
    int? IdBanco = null,
    string? NumeroAgencia = null,
    string? DigitoAgencia = null,
    string? ContaCorrente = null,
    string? DigitoConta = null,
    string? Favorecido = null,
    string? TipoConta = null,
    string? CpfCnpjFavorecido = null,
    string? Complemento = null,
    decimal? ValorConvertido = null,
    decimal? ItemFinanceiro = null,
    decimal? ItemFinanceiroConvertido = null);

/// <summary>Item financeiro em edição (FINDOCTOITEMFINANCEIRO, com o cálculo e o índice).</summary>
public sealed record ItemFinanceiroEdicaoDto(
    int IdDoctoItemFinanceiro,
    int IdItemFinanceiro,
    ItemFinanceiroAplicar IdAplicar,
    ItemFinanceiroAplicacao IdAplicacao,
    CalculoItemFinanceiro IdCalculo,
    decimal Valor,
    int? Dias = null,
    bool? AplicarComissao = null,
    int? IdIndiceEconomico = null);

/// <summary>POST/PUT do documento: o documento e o ajuste das parcelas antes de gravar.</summary>
public sealed record GravarDocumentoDto(DocumentoEdicaoDto Documento, AjusteParcelasDto Parcelas = AjusteParcelasDto.Nenhum);

/// <summary>Espelho de AjusteParcelas (Application) para o contrato.</summary>
public enum AjusteParcelasDto
{
    Nenhum,
    GerarPelaCondicao,
    RecalcularValores,
}

/// <summary>POST .../cancelar (OP-E4-10): as parcelas marcadas, o motivo e a data do movimento.</summary>
public sealed record CancelarDocumentoDto(IReadOnlyList<int> Parcelas, string Motivo, DateTime DataMovimento);

/// <summary>FINDOCTOCANCELADO gravado.</summary>
public sealed record DoctoCanceladoDto(int IdDoctoCancelado, int IdDocumento, DateTime DataMovto, string Motivo,
    IReadOnlyList<int> Parcelas);

/// <summary>PUT .../manutencao (OP-E4-12/22): o estado final do que a FDocumentoManutencao edita.</summary>
public sealed record ManutencaoDocumentoDto(
    string NumeroDocumento,
    string NumeroCedente,
    string Historico,
    IReadOnlyList<ParcelaManutencaoDto>? Parcelas = null,
    IReadOnlyList<ItemFinanceiroEdicaoDto>? ItensFinanceiros = null,
    bool AlterarRateio = false);

/// <summary>Dados da parcela na manutenção (DocumentoParcelaManutencao.Assimilar).</summary>
public sealed record ParcelaManutencaoDto(int IdDocumentoParcela, bool Boleto, bool Remessa, int IdPortador, int IdFormaCobranca,
    int? IdBanco = null, string? NumeroAgencia = null, string? DigitoAgencia = null, string? ContaCorrente = null,
    string? DigitoConta = null, string? Favorecido = null, string? TipoConta = null, string? CpfCnpjFavorecido = null,
    string? Complemento = null, bool? AVista = null);

// ---- Edição (valores padrão da FDocumento — E4-T07a2) -------------------------------------------------

/// <summary>Edição com um valor inteiro: entidade, operação, condição, tributo (id) ou item da taxa (id).</summary>
public sealed record EdicaoIdDto(DocumentoEdicaoDto Documento, int Id);

/// <summary>Edição com um valor decimal (valor do documento).</summary>
public sealed record EdicaoValorDto(DocumentoEdicaoDto Documento, decimal Valor);

/// <summary>Edição do tipo pagar/receber.</summary>
public sealed record EdicaoPagarReceberDto(DocumentoEdicaoDto Documento, PagarReceberTipo PagarReceber);

/// <summary>Edição de percentual ou valor de um tributo do documento.</summary>
public sealed record EdicaoTributoDto(DocumentoEdicaoDto Documento, int IdTributo, decimal Valor);

/// <summary>Resposta do valor convertido (OP-E1-09).</summary>
public sealed record ValorConvertidoDto(decimal? ValorConvertido);

/// <summary>DTO de edição ↔ entidade Documento (a entidade é montada nova a cada chamada).</summary>
public static class DocumentoEdicaoMapper
{
    public static Documento ParaEntidade(DocumentoEdicaoDto dto, int idFilial)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var documento = new Documento
        {
            IdDocumento = dto.IdDocumento,
            IdFilial = idFilial,
            IdTipoDocumento = dto.IdTipoDocumento,
            NumeroDocumento = dto.NumeroDocumento ?? string.Empty,
            IdOperacao = dto.IdOperacao,
            IdCondicaoPagamento = dto.IdCondicaoPagamento,
            IdIndiceEconomico = dto.IdIndiceEconomico,
            IdIndiceConversao = dto.IdIndiceConversao,
            IdPortador = dto.IdPortador,
            IdFormaCobranca = dto.IdFormaCobranca,
            IdEntidade = dto.IdEntidade,
            PagarReceber = dto.PagarReceber,
            DataEmissao = dto.DataEmissao,
            Valor = dto.Valor,
            ValorParcelado = dto.ValorParcelado,
            ValorConvertido = dto.ValorConvertido,
            Historico = dto.Historico ?? string.Empty,
            NumeroCedente = dto.NumeroCedente ?? string.Empty,
            IdProcessoOrigem = dto.IdProcessoOrigem,
            IdOrigem = dto.IdOrigem,
            IdSituacao = dto.IdSituacao,
        };

        foreach (var p in dto.Parcelas ?? [])
        {
            documento.AdicionarParcela(new DocumentoParcela
            {
                IdDocumentoParcela = p.IdDocumentoParcela,
                IdFilial = idFilial,
                IdDocumento = dto.IdDocumento,
                NumeroParcela = p.NumeroParcela,
                DataVencimento = p.DataVencimento,
                Valor = p.Valor,
                IdPortador = p.IdPortador,
                IdFormaCobrancaParcela = p.IdFormaCobranca,
                IdSituacao = p.IdSituacao,
                Ativo = p.Ativo,
                TipoRegistro = p.TipoRegistro,
                IdCobrador = p.IdCobrador,
                AVista = p.AVista,
                IdBanco = p.IdBanco,
                NumeroAgencia = p.NumeroAgencia,
                DigitoAgencia = p.DigitoAgencia,
                ContaCorrente = p.ContaCorrente,
                DigitoConta = p.DigitoConta,
                Favorecido = p.Favorecido,
                TipoConta = p.TipoConta,
                CpfCnpjFavorecido = p.CpfCnpjFavorecido,
                Complemento = p.Complemento,
                ValorConvertido = p.ValorConvertido,
                ItemFinanceiro = p.ItemFinanceiro,
                ItemFinanceiroConvertido = p.ItemFinanceiroConvertido,
            });
        }

        foreach (var t in dto.Tributos ?? [])
        {
            documento.AdicionarTributo(new DocumentoTributo
            {
                IdDocumento = dto.IdDocumento, IdFilial = idFilial, IdTributo = t.IdTributo, IdClasse = t.IdClasse,
                BaseCalculo = t.BaseCalculo, Percentual = t.Percentual, Valor = t.Valor,
            });
        }

        foreach (var i in dto.ItensFinanceiros ?? [])
            documento.AdicionarItemFinanceiro(ParaEntidade(i, dto.IdDocumento, idFilial));

        foreach (var c in dto.Comissionados ?? [])
        {
            documento.AdicionarComissionado(new DocumentoComissionado
            {
                IdDocumento = dto.IdDocumento, IdFilial = idFilial, IdComissionado = c.IdComissionado, Percentual = c.Percentual,
            });
        }

        if (dto.Cartao is { } cartao)
        {
            documento.Cartao = new DocumentoCartao
            {
                IdDocumento = dto.IdDocumento, IdFilial = idFilial, IdBandeiraCartao = cartao.IdBandeiraCartao,
                NumeroAutorizacao = cartao.NumeroAutorizacao, TipoCartao = cartao.TipoCartao, Taxa = cartao.Taxa,
            };
        }

        return documento;
    }

    public static DoctoItemFinanceiro ParaEntidade(ItemFinanceiroEdicaoDto i, int idDocumento, int idFilial)
    {
        ArgumentNullException.ThrowIfNull(i);
        return new DoctoItemFinanceiro
        {
            IdDoctoItemFinanceiro = i.IdDoctoItemFinanceiro,
            IdFilial = idFilial,
            IdDocumento = idDocumento,
            IdItemFinanceiro = i.IdItemFinanceiro,
            IdAplicar = i.IdAplicar,
            IdAplicacao = i.IdAplicacao,
            IdCalculo = i.IdCalculo,
            Valor = i.Valor,
            Dias = i.Dias,
            AplicarComissao = i.AplicarComissao,
            IdIndiceEconomico = i.IdIndiceEconomico,
        };
    }

    public static DocumentoEdicaoDto ParaDto(Documento d)
    {
        ArgumentNullException.ThrowIfNull(d);
        return new DocumentoEdicaoDto(
            d.IdDocumento, d.IdTipoDocumento, d.NumeroDocumento, d.IdOperacao, d.IdCondicaoPagamento, d.IdIndiceEconomico,
            d.IdIndiceConversao, d.IdPortador, d.IdFormaCobranca, d.IdEntidade, d.PagarReceber, d.DataEmissao, d.Valor,
            d.ValorParcelado, d.ValorConvertido, d.Historico, d.NumeroCedente, d.IdProcessoOrigem, d.IdOrigem, d.IdSituacao,
            [.. d.Parcelas.OrderBy(p => p.NumeroParcela).Select(p => new ParcelaEdicaoDto(
                p.IdDocumentoParcela, p.NumeroParcela, p.DataVencimento, p.Valor, p.IdPortador, p.IdFormaCobrancaParcela, p.IdSituacao,
                p.Ativo, p.TipoRegistro, p.IdCobrador, p.AVista, p.IdBanco, p.NumeroAgencia, p.DigitoAgencia, p.ContaCorrente,
                p.DigitoConta, p.Favorecido, p.TipoConta, p.CpfCnpjFavorecido, p.Complemento, p.ValorConvertido, p.ItemFinanceiro,
                p.ItemFinanceiroConvertido))],
            [.. d.Tributos.Select(t => new DocumentoTributoDto(t.IdTributo, t.IdClasse, t.BaseCalculo, t.Percentual, t.Valor))],
            [.. d.ItensFinanceiros.Select(i => new ItemFinanceiroEdicaoDto(i.IdDoctoItemFinanceiro, i.IdItemFinanceiro, i.IdAplicar,
                i.IdAplicacao, i.IdCalculo, i.Valor, i.Dias, i.AplicarComissao, i.IdIndiceEconomico))],
            [.. d.Comissionados.Select(c => new DocumentoComissionadoDto(c.IdComissionado, c.Percentual))],
            d.Cartao is { } c2 ? new DocumentoCartaoDto(c2.IdBandeiraCartao, c2.NumeroAutorizacao, c2.TipoCartao, c2.Taxa) : null);
    }
}
