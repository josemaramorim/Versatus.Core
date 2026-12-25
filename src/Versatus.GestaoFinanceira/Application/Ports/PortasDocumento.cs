using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Application.Ports;

// Portas do documento financeiro (E4-T05b — decisão de 2026-12-23, igual à D4 do E2):
// leitura simples do MOD-02 e dos cadastros do MOD-05 tem adapter SQL só-leitura; regra do
// MOD-02 ainda não migrada (rateio por classe, comissão fechada) tem implementação "pendente"
// que recusa com mensagem explícita só quando a regra se aplica (Artigo VIII).

/// <summary>
/// AcessoGlobalFactory.ValidarDataBloqueio(label, data) — AcessoGlobalFactory.cs:1372-1412.
/// Devolve a mensagem de erro do legado, ou null quando a data é aceita.
/// </summary>
public interface IDataBloqueioPorta
{
    Task<string?> ValidarAsync(string rotulo, DateTime data, CancellationToken cancellationToken = default);
}

/// <summary>Cadastros do MOD-02 e do MOD-05 lidos pelo documento (só leitura, referência por int).</summary>
public interface ICadastroDocumentoConsulta
{
    /// <summary>GLOOPERACAO — Operacao.Retornar.</summary>
    Task<OperacaoDocumentoInfo?> ObterOperacaoAsync(int idOperacao, CancellationToken cancellationToken = default);

    /// <summary>GLOENTIDADE — papéis Cliente / Fornecedor / Instituição financeira.</summary>
    Task<EntidadePapeis?> ObterEntidadeAsync(int idEntidade, CancellationToken cancellationToken = default);

    /// <summary>GLOTIPODOCUMENTO — Sequencial e Disponibilidade.</summary>
    Task<TipoDocumentoInfo?> ObterTipoDocumentoAsync(int idTipoDocumento, CancellationToken cancellationToken = default);

    /// <summary>GLOCONDICAOPAGAMENTO.IDDISPONIBILIDADE.</summary>
    Task<CondicaoPagamentoInfo?> ObterCondicaoPagamentoAsync(int idCondicaoPagamento, CancellationToken cancellationToken = default);

    /// <summary>
    /// GLOCONDICAOPAGAMENTO + GLOCONDICAOPAGTOREGRA: a condição no que a parcela usa (VAL-E1-13..22). As regras
    /// parceladas só vêm na condição do tipo Parcelada (CondicaoPagamento.RetornarParceladaLista:338-343).
    /// </summary>
    Task<CondicaoParcelamento?> ObterCondicaoParcelamentoAsync(int idCondicaoPagamento, CancellationToken cancellationToken = default);

    /// <summary>
    /// GLOCONDICAOPAGAMENTO + GLOCONDICAOPAGTOREGRA: a condição no que a geração das parcelas usa
    /// (CondicaoPagamento.GerarParcela / RetornarNovoVencimentoParcela — CALC-E4-20/26). As regras parceladas
    /// só vêm na condição Parcelada e as de faixa só na FaixaDias (RetornarParceladaLista/RetornarFaixaLista).
    /// </summary>
    Task<CondicaoGeracao?> ObterCondicaoGeracaoAsync(int idCondicaoPagamento, CancellationToken cancellationToken = default);

    /// <summary>GLOCLIENTE + GLOCLIENTEFILIAL da filial do contexto (Cliente.ClienteFilial).</summary>
    Task<ClienteFinanceiroInfo?> ObterClienteAsync(int idCliente, CancellationToken cancellationToken = default);

    /// <summary>
    /// GLOOPERACAOMOVIMENTOCARTAO → FINITEMFINANCEIRO: item financeiro da taxa do cartão da operação
    /// (IOperacaoMovimentoCartao.ItemFinanceiro). Null quando a operação não tem registro de cartão.
    /// </summary>
    Task<ItemFinanceiroInfo?> ObterItemTaxaCartaoAsync(int idOperacao, CancellationToken cancellationToken = default);

    /// <summary>FINITEMFINANCEIRO por id.</summary>
    Task<ItemFinanceiroInfo?> ObterItemFinanceiroAsync(int idItemFinanceiro, CancellationToken cancellationToken = default);

    /// <summary>FINITEMFINANCEIROOPERACAO.IDGLOOPERACAO do item (ItemFinanceiro.ItensOperacao — todas as filiais).</summary>
    Task<IReadOnlyList<int>> ListarOperacoesDoItemAsync(int idItemFinanceiro, CancellationToken cancellationToken = default);

    /// <summary>FINITEMFINANCEIRO com PADRAO = 1 (Documento.CarregarItensFinanceiroPadrao:2586-2596).</summary>
    Task<IReadOnlyList<ItemFinanceiroInfo>> ListarItensFinanceirosPadraoAsync(CancellationToken cancellationToken = default);

    /// <summary>GLOTIPOENUMERADO.DESCRICAO — AcessoGlobalFactory.GetLabelEnum.</summary>
    Task<string?> ObterRotuloEnumeradoAsync(int idEnumerado, CancellationToken cancellationToken = default);

    /// <summary>
    /// GLOENTIDADE + GLOENTIDADEJURIDICA + GLOENTIDADEFISICA: o que Entidade.GetInfoEntidade usa para o
    /// histórico padrão (Nome, razão social, física/jurídica — Entidade.cs:2371-2420).
    /// </summary>
    Task<EntidadeHistoricoInfo?> ObterEntidadeHistoricoAsync(int idEntidade, CancellationToken cancellationToken = default);

    /// <summary>GLOFORMACOBRANCA.IDTIPOFORMACOBRANCA — FormaCobranca.TipoFormaCobranca.</summary>
    Task<FormaCobrancaTipo?> ObterTipoFormaCobrancaAsync(int idFormaCobranca, CancellationToken cancellationToken = default);

    /// <summary>GLOUSUARIO.REQUERLIBERACAO — Usuario.RequerLiberacao (liberação automática do documento a pagar).</summary>
    Task<bool?> UsuarioRequerLiberacaoAsync(int idUsuario, CancellationToken cancellationToken = default);

    // ---- E4-T07a2 — valores padrão da edição ----------------------------------------------------------

    /// <summary>
    /// Operacao.OperacaoPadrao do documento: GLOOPERACAOPAGAR / GLOOPERACAORECEBER / GLOOPERACAOMOVIMENTOCARTAO
    /// pelo tipo da operação (IOperacaoDocumentoFinanceiroBase: HistoricoPadrao, IdTipoDocumento;
    /// IOperacaoMovimentoCartao.IdItemFinanceiro). Null quando a operação não tem o registro do tipo.
    /// </summary>
    Task<OperacaoPadraoInfo?> ObterOperacaoPadraoAsync(int idOperacao, OperacaoTipo tipo, CancellationToken cancellationToken = default);

    /// <summary>GLOOPERACAOTRIBUTO.IDGLOTRIBUTO da operação (IOperacaoPagarReceber.Tributos).</summary>
    Task<IReadOnlyList<int>> ListarTributosOperacaoAsync(int idOperacao, CancellationToken cancellationToken = default);

    /// <summary>
    /// GLOTRIBUTO + GLOTRIBUTOCLASSE da filial do contexto (Tributo.TributoClasse) + alíquota da configuração
    /// ativa vigente na data (TRBCONFIGURACAOTRIBUTO — ConfiguracaoTributo.RetornarVigencia). Null sem tributo.
    /// </summary>
    Task<TributoInfo?> ObterTributoAsync(int idTributo, DateTime dataBase, CancellationToken cancellationToken = default);

    /// <summary>
    /// Comissionado padrão do cliente (vwCliente.IdGloComissionado da filial do contexto → GLOCOMISSIONADO da
    /// filial). Null quando o cliente não tem comissionado ou o comissionado não existe na filial.
    /// </summary>
    Task<ComissionadoPadraoInfo?> ObterComissionadoPadraoAsync(int idCliente, CancellationToken cancellationToken = default);

    /// <summary>
    /// Condição de pagamento padrão da entidade (DocumentoFinanceiroBase.CarregarCondicaoPagamentoDefault, original
    /// do projeto_tag_1906.rar): a pagar, GLOFORNECEDOR.IDGLOCONDICAOPAGAMENTO; a receber,
    /// GLOCLIENTEEMPRESA.IDGLOCONDICAOPAGAMENTO da empresa do contexto. Null quando o registro não existe.
    /// </summary>
    Task<CondicaoPadraoEntidadeInfo?> ObterCondicaoPagamentoPadraoAsync(int idEntidade, PagarReceberTipo tipo, CancellationToken cancellationToken = default);
}

/// <param name="TextoHistoricoPadrao">GLOHISTORICOPADRAO.TEXTOPADRAO (null sem histórico padrão ou sem texto).</param>
/// <param name="IdItemFinanceiro">GLOOPERACAOMOVIMENTOCARTAO.IDFINITEMFINANCEIRO (só movimento de cartão).</param>
public sealed record OperacaoPadraoInfo(int? IdHistoricoPadrao, string? TextoHistoricoPadrao, int? IdTipoDocumento, int? IdItemFinanceiro = null);

/// <param name="IdClasse">GLOTRIBUTOCLASSE.IDFINCLASSE da filial (sem registro → null, como InstanciarTributoClasse).</param>
/// <param name="Aliquota">TRBCONFIGURACAOTRIBUTO.ALIQUOTA vigente (null sem configuração vigente).</param>
public sealed record TributoInfo(int IdTributo, bool PossuiRegra, int? IdClasse, decimal? Aliquota);

/// <param name="Percentual">GLOCOMISSIONADO.PERCENTUAL (anulável).</param>
public sealed record ComissionadoPadraoInfo(int IdComissionado, decimal? Percentual);

/// <param name="IdCondicaoPagamento">Coluna anulável do fornecedor / cliente-empresa.</param>
public sealed record CondicaoPadraoEntidadeInfo(int? IdCondicaoPagamento);

/// <param name="IdTipoOperacao">GLOOPERACAO.IDGLOTIPOOPERACAO (OperacaoTipo).</param>
public sealed record OperacaoDocumentoInfo(int IdOperacao, int IdTipoOperacao, string Descricao);

public sealed record EntidadePapeis(bool Cliente, bool Fornecedor, bool InstituicaoFinanceira);

/// <param name="Juridica">GLOENTIDADE.IDFISICAJURIDICA = Juridica (3).</param>
/// <param name="FisicaTipoJuridica">GLOENTIDADEFISICA.FISICATIPOJURIDICA (só pessoa física).</param>
/// <param name="RazaoSocial">GLOENTIDADEJURIDICA.RAZAOSOCIAL (null sem registro jurídico).</param>
public sealed record EntidadeHistoricoInfo(string Nome, bool Juridica, bool FisicaTipoJuridica, string? RazaoSocial);

public sealed record TipoDocumentoInfo(int IdTipoDocumento, string Descricao, bool Sequencial, DisponibilidadeTipoDocumento Disponibilidade);

/// <param name="Disponibilidade">Coluna anulável; null nunca casa com Pagamento/Recebimento.</param>
/// <param name="IdFormaCobranca">GLOCONDICAOPAGAMENTO.IDGLOFORMACOBRANCA — forma de cobrança padrão da condição.</param>
public sealed record CondicaoPagamentoInfo(int IdCondicaoPagamento, Disponibilidade? Disponibilidade, int? IdFormaCobranca = null);

/// <param name="ItemFinanceiroPadrao">GLOCLIENTE.ITEMFINANCEIROPADRAO (anulável → false).</param>
/// <param name="PossuiClienteFilial">Existe GLOCLIENTEFILIAL da filial do contexto.</param>
/// <param name="IdPortador">GLOCLIENTEFILIAL.IDGLOPORTADOR.</param>
public sealed record ClienteFinanceiroInfo(bool ItemFinanceiroPadrao, bool PossuiClienteFilial, int? IdPortador);

/// <summary>FINITEMFINANCEIRO — o que ItemFinanceiroBase.SetarInfoItemFinanceiro (233-244) e
/// DoctoItemFinanceiro.SetarInfoItemFinanceiro (62-70) copiam para o item do documento.</summary>
public sealed record ItemFinanceiroInfo(int IdItemFinanceiro, string Descricao, CalculoItemFinanceiro IdCalculo,
    ItemFinanceiroAplicar IdAplicar, ItemFinanceiroAplicacao IdAplicacao, int? Dias, decimal? Valor, bool? AplicarComissao);

/// <summary>
/// Rateio por classe dos tributos (VAL-E4-13 — Documento.AplicarRateioTributos:572-576; VAL-E4-16 —
/// DocumentoTributo.ValidarTributo:86-90). Regra do rateio do MOD-02, ainda não migrada.
/// </summary>
public interface IRateioTributoPorta
{
    Task<ValidationResult> ValidarClassesAsync(Documento documento, CancellationToken cancellationToken = default);
}

/// <summary>
/// Comissão fechada (VAL-E4-24 — DocumentoComissionado.ComissaoFechada:256-287: VendaComissao →
/// lançamentos → MovtoFechado). Regra da comissão do MOD-02, ainda não migrada.
/// </summary>
public interface IComissaoDocumentoPorta
{
    Task<ValidationResult> ValidarAlteracaoPercentualAsync(Documento documento, DocumentoComissionado comissionado, CancellationToken cancellationToken = default);
}

/// <summary>
/// Rateio do documento por centro de custo/classe (Documento.PersistirRateioDocumento:308-316 e
/// ExcluirRateioDocumento:335-359 → RateioMovto do MOD-02, CLR-01). Regra do MOD-02 ainda não migrada:
/// decisão do usuário (2026-12-24) — recusa só quando o rateio se aplica.
/// </summary>
public interface IRateioDocumentoPorta
{
    /// <param name="persistido">O documento como está gravado (null na inclusão).</param>
    Task<ValidationResult> ValidarGravacaoAsync(Documento documento, Documento? persistido, CancellationToken cancellationToken = default);

    /// <summary>
    /// Exclusão (Documento.ExecutarExcluir:453 — base.ExcluirRateio). Decisão do usuário (2026-12-24, E4-T07b):
    /// recusa quando o documento tem rateio gravado.
    /// </summary>
    Task<ValidationResult> ValidarExclusaoAsync(Documento persistido, CancellationToken cancellationToken = default);

    /// <summary>
    /// Cancelamento (CancelarComissaoRateio → CancelarRateio:2722-2748 — contrapartida do rateio com a natureza
    /// invertida). Decisão do usuário (2026-12-24, E4-T07b): recusa quando o documento tem rateio gravado.
    /// </summary>
    Task<ValidationResult> ValidarCancelamentoAsync(Documento persistido, CancellationToken cancellationToken = default);

    /// <summary>
    /// Manutenção (DocumentoManutencao.PersitirRateioDocumento:450-463 — valida, limpa, aplica a regra, exclui o
    /// rateio das parcelas e grava). Decisão do usuário (2026-12-24, E4-T07c): recusa quando o rateio é enviado.
    /// </summary>
    Task<ValidationResult> ValidarManutencaoAsync(Documento persistido, CancellationToken cancellationToken = default);
}

/// <summary>
/// Imagem do código de barras do boleto da parcela (FINDOCUMENTOPARCELAIMAGEM, PK IDFINDOCUMENTOPARCELA +
/// IDGLOFILIAL). A entidade é do E14; a manutenção só precisa apagar a imagem quando o boleto é desmarcado
/// (FDocumentoManutencao.PersitirDocumentoParcela:194-204).
/// </summary>
public interface IImagemBoletoParcelaPorta
{
    /// <summary>Exclui a imagem da parcela, se houver; na transação do chamador.</summary>
    Task ExcluirAsync(int idDocumentoParcela, int idFilial, CancellationToken cancellationToken = default);
}

/// <summary>
/// Comissão do documento (Documento.PersistirComissao:279-286 / ExcluirComissao:383-405 →
/// CalculoComissao.SetComissao do MOD-02). Regra do MOD-02 ainda não migrada: decisão do usuário
/// (2026-12-24) — recusa só quando a comissão se aplica e há comissionado.
/// </summary>
public interface IComissaoGravacaoPorta
{
    /// <param name="persistido">O documento como está gravado (null na inclusão).</param>
    Task<ValidationResult> ValidarGravacaoAsync(Documento documento, Documento? persistido, CancellationToken cancellationToken = default);

    /// <summary>
    /// Exclusão (Documento.ExecutarExcluir:447-451 — SetComissao Excluir, com OP-E4-13). Decisão do usuário
    /// (2026-12-24, E4-T07b): recusa quando é a receber e tem comissionado.
    /// </summary>
    Task<ValidationResult> ValidarExclusaoAsync(Documento persistido, CancellationToken cancellationToken = default);

    /// <summary>
    /// Cancelamento (AtualizarComissaoCancelada:2762-2772, não roda em Pagar). Decisão do usuário
    /// (2026-12-24, E4-T07b): recusa quando não é a pagar e tem comissionado.
    /// </summary>
    Task<ValidationResult> ValidarCancelamentoAsync(Documento persistido, CancellationToken cancellationToken = default);
}
