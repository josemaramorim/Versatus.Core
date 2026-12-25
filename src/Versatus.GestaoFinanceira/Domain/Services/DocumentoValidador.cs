using System.Globalization;
using System.Text;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.Services;

// Origem: Documento.cs (Validate:144, ValidarExclusao:462-486), documentotributo.cs (IdTributo.set:184-199,
// Percentual.set:239, ValidarPerfilUnico:122-133), DoctoItemFinanceiro.cs (ValidarItemUnico:115-126),
// DocumentoCartao.cs (Taxa.set:130), DocumentoComissionado.cs (ValidarComissionadoUnico:65-76,
// IdComissionado.set:127-134, Percentual.set:161), DocumentoParcelaLista.cs (ValidateItems:60-123).
// Cobre (E4-T05a): VAL-E4-03, 10, 11, 12, 15, 17..23, 27, 30, 31; (E4-T07b) VAL-E4-25, 26 (matriz-rtv.md#E4-documento / #E4-parcela);
// VAL-E4-28/29 entram pela função de data de bloqueio do ValidarParcelas (porta no E4-T05b).
//
// Validações puras (sem I/O): o que depende de banco chega por parâmetro. O legado lança no 1º erro;
// cada método devolve um ValidationResult com uma mensagem só, na ordem do legado.
//
// Mensagens: texto exato que o legado mostra, com o prefixo da exceção que ele usa —
// ValorInvalidoException = "Valor inválido.\r\n" (ExceptionLanguage item 6) + descrição;
// ObjetoNegocioMensagem.DocumentoFinanceiroValidar = "Erro ao gerar documento financeiro:\r\n{0}";
// ObjetoNegocioMensagem.ValidacaoValidar = "{0}" (geral/ControleErro.cs).
public static class DocumentoValidador
{
    public const string PrefixoValorInvalido = "Valor inválido.\r\n";
    public const string PrefixoDocumentoFinanceiro = "Erro ao gerar documento financeiro:\r\n";

    public const string MsgValorForaFaixa = PrefixoValorInvalido + "Valor fora da faixa permitida.";                               // VAL-E4-17/20/23
    public const string MsgPercentualComissionados = PrefixoValorInvalido + "Verifique os percentuais informado para os comissionados."; // VAL-E4-03 (item 2)
    public const string MsgAlterarTributoSalvo = PrefixoValorInvalido + "NÃO é permitido alterar tributo após ter sido salvo.";      // VAL-E4-15
    public const string MsgAlterarComissionadoSalvo = PrefixoValorInvalido + "NÃO é permitido alterar comissionado após ter sido salvo."; // VAL-E4-21
    public const string MsgTributoJaInformado = "Este tributo já foi informado.";                                                   // VAL-E4-18 (DÚVIDA-E4-2)
    public const string MsgItemFinanceiroJaInformado = "Este item financeiro já foi informado.";                                    // VAL-E4-19
    public const string MsgComissionadoJaInformado = "Este comissionado já foi informado.";                                         // VAL-E4-22

    // ValidarExclusao (Documento.cs:462-486) — VAL-E4-10..12.
    public const string MsgExclusaoOrigem = "A origem do documento financeiro está diferente de 'Documento'.\r\n";
    public const string MsgExclusaoSituacao = "Somente é permitido documento 'Aberto' e a situação deste documento está '{0}'.\r\n";
    public const string MsgExclusaoMovimento = "Existem movimentos financeiros para este documento.";
    public const string MsgExclusao = "Este documento não pode ser excluído pelo(s) seguinte(s) motivo(s):\r\n{0}";

    /// <summary>
    /// Decisão do usuário (2026-12-24, E4-T07b): documento com cancelamento gravado — a FK
    /// FK_FINDOCTOCANCELADO_FINDOCUMENTO recusaria a exclusão também no legado (erro de banco). Texto novo.
    /// </summary>
    public const string MsgExclusaoCancelamento = "Existem cancelamentos para este documento.";

    // RemoverDocumento (Documento.cs:2077-2095) — VAL-E4-25/26. "Dococumento" é o texto do legado.
    public const string TipoRemocaoPagar = "Dococumento a pagar";
    public const string TipoRemocaoReceber = "Dococumento a receber";
    public const string TipoRemocaoCartao = "Dococumento cartão";
    public const string MsgRemocaoSituacao = "{4}: '{0}-{1}({2})'  Situação: {3}";
    public const string MsgRemocaoMovimento = "O {4}: '{0}-{1}({2})'  Situação: {3}, possui movimento de parcelas mas não é permitido cancelar as parcelas restantes deste documento.";

    // DocumentoParcelaLista.ValidateItems — VAL-E4-27..31.
    public const string MsgTotalParcelas = "O total de parcela(s) ({0}) está diferente do total do documento '{1}'.";
    public const string MsgParcelaBloqueioVencimento = "Parc.: {0}   Erro data vencimento: {1}\r\n";
    public const string MsgParcelaBloqueioCobranca = "Parc.: {0}   Erro data cobrança: {1}\r\n";
    public const string MsgPrimeiroVencimento = "A data de vencimento para 1º parcela deve ser maior ou igual a data '{0}'.\r\n";
    public const string MsgVencimentoSequencia = "Parc.: {0}   Data de vencimento deve ser maior que a data '{1}'.\r\n";
    public const string MsgParcelas = "Para a(s) parcela(s) abaixo, verificar o(s) seguinte(s) erro(s):\r\n\r\n{0}";

    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    // ---- Documento -----------------------------------------------------------------------

    /// <summary>VAL-E4-03 — origem Documento com comissionados: Σ percentuais ≤ 100 (Documento.cs:144-147).</summary>
    public static ValidationResult ValidarPercentualComissionados(Documento documento)
    {
        ArgumentNullException.ThrowIfNull(documento);
        var total = documento.Comissionados.Sum(c => c.Percentual ?? 0m);
        return documento.IdProcessoOrigem == ProcessoOrigem.Documento && documento.Comissionados.Count > 0 && total > 100m
            ? Falha("Comissionados", MsgPercentualComissionados)
            : ValidationResult.Ok();
    }

    /// <summary>
    /// VAL-E4-10..12 — ValidarExclusao (Documento.cs:462-486). Acumula os motivos numa mensagem só.
    /// </summary>
    /// <param name="possuiMovimento">DocumentoParcelaLista.ParcelaMovto.</param>
    /// <param name="descricaoSituacao">Rótulo da situação (GetLabelEnum — GLOTIPOENUMERADO.DESCRICAO).</param>
    /// <param name="validarProcessoOrigem">Documento.ValidarProcessoOrigem (padrão true; o RemoverDocumento desliga).</param>
    /// <param name="mensagemOutroProcesso">
    /// Documento.MsgErroExclusaoOutroProcesso: true = sem o prefixo de DocumentoFinanceiroValidar.
    /// </param>
    /// <param name="possuiCancelamento">Há FINDOCTOCANCELADO do documento (<see cref="MsgExclusaoCancelamento"/>).</param>
    public static ValidationResult ValidarExclusao(Documento documento, bool possuiMovimento, string? descricaoSituacao,
        bool validarProcessoOrigem = true, bool mensagemOutroProcesso = false, bool possuiCancelamento = false)
    {
        ArgumentNullException.ThrowIfNull(documento);
        var motivos = new StringBuilder();

        if (validarProcessoOrigem && documento.IdProcessoOrigem != ProcessoOrigem.Documento)
            motivos.Append(MsgExclusaoOrigem);

        if (documento.IdSituacao != SituacaoDocumento.Aberto)
            motivos.Append(string.Format(PtBr, MsgExclusaoSituacao, descricaoSituacao));

        if (documento.IdSituacao == SituacaoDocumento.Aberto && possuiMovimento)
            motivos.Append(MsgExclusaoMovimento);

        if (possuiCancelamento)
            motivos.Append(motivos.Length == 0 ? MsgExclusaoCancelamento : "\r\n" + MsgExclusaoCancelamento);

        if (motivos.Length == 0)
            return ValidationResult.Ok();

        var mensagem = string.Format(PtBr, MsgExclusao, motivos);
        return Falha("Documento", mensagemOutroProcesso ? mensagem : PrefixoDocumentoFinanceiro + mensagem);
    }

    /// <summary>
    /// VAL-E4-25/26 — RemoverDocumento (Documento.cs:2080-2095): a remoção pedida por outro processo devolve a
    /// mensagem como dado, sem lançar. Vazio = pode seguir (excluir, ou cancelar as parcelas restantes quando há
    /// movimento e <paramref name="cancelarParcelasMovimento"/>). A remoção completa (OP-E4-11) é do E7.
    /// </summary>
    /// <param name="sigla">TipoDocumento.SiglaDocumento.</param>
    /// <param name="descricaoSituacao">Rótulo da situação (GetLabelEnum — GLOTIPOENUMERADO.DESCRICAO).</param>
    /// <param name="possuiMovimento">DocumentoParcelaLista.ParcelaMovto.</param>
    public static string MensagemRemocao(Documento documento, string? sigla, string? descricaoSituacao, bool possuiMovimento,
        bool cancelarParcelasMovimento)
    {
        ArgumentNullException.ThrowIfNull(documento);
        var tipoDoc = documento.PagarReceber == PagarReceberTipo.Pagar ? TipoRemocaoPagar
            : documento.PagarReceber == PagarReceberTipo.Receber ? TipoRemocaoReceber : TipoRemocaoCartao;

        if (documento.IdSituacao != SituacaoDocumento.Aberto)
            return string.Format(PtBr, MsgRemocaoSituacao, sigla, documento.NumeroDocumento, documento.IdDocumento, descricaoSituacao, tipoDoc);

        if (possuiMovimento && !cancelarParcelasMovimento)
            return string.Format(PtBr, MsgRemocaoMovimento, sigla, documento.NumeroDocumento, documento.IdDocumento, descricaoSituacao, tipoDoc);

        return string.Empty;
    }

    // ---- Tributos ------------------------------------------------------------------------

    /// <summary>VAL-E4-15 — não troca o tributo depois de salvo (documentotributo.cs:184-191).</summary>
    public static ValidationResult ValidarTrocaTributo(int idTributoSalvo, int idTributoNovo, bool persistido)
        => idTributoSalvo != idTributoNovo && idTributoSalvo != 0 && persistido
            ? Falha("IdTributo", MsgAlterarTributoSalvo)
            : ValidationResult.Ok();

    /// <summary>VAL-E4-17 — percentual do tributo entre 0 e 100 (documentotributo.cs:239).</summary>
    public static ValidationResult ValidarPercentualTributo(decimal percentual) => Faixa("Percentual", percentual);

    /// <summary>VAL-E4-18 — tributo não repete no documento (ValidarPerfilUnico; DÚVIDA-E4-2: antes de gravar).</summary>
    public static ValidationResult ValidarTributosUnicos(IEnumerable<DocumentoTributo> tributos)
        => Repetido(tributos, t => t.IdTributo) ? Falha("IdTributo", MsgTributoJaInformado) : ValidationResult.Ok();

    // ---- Itens financeiros ---------------------------------------------------------------

    /// <summary>VAL-E4-19 — item financeiro não repete no documento (DoctoItemFinanceiro.cs:115-126).</summary>
    public static ValidationResult ValidarItensFinanceirosUnicos(IEnumerable<DoctoItemFinanceiro> itens)
        => Repetido(itens, i => i.IdItemFinanceiro) ? Falha("IdItemFinanceiro", MsgItemFinanceiroJaInformado) : ValidationResult.Ok();

    // ---- Cartão --------------------------------------------------------------------------

    /// <summary>VAL-E4-20 — taxa do cartão entre 0 e 100 (DocumentoCartao.cs:130).</summary>
    public static ValidationResult ValidarTaxaCartao(decimal taxa) => Faixa("Taxa", taxa);

    // ---- Comissionados -------------------------------------------------------------------

    /// <summary>VAL-E4-21 — não troca o comissionado depois de salvo (DocumentoComissionado.cs:127-134).</summary>
    public static ValidationResult ValidarTrocaComissionado(int idComissionadoSalvo, int idComissionadoNovo, bool persistido)
        => idComissionadoSalvo != idComissionadoNovo && idComissionadoSalvo != 0 && persistido
            ? Falha("IdComissionado", MsgAlterarComissionadoSalvo)
            : ValidationResult.Ok();

    /// <summary>VAL-E4-22 — comissionado não repete no documento (DocumentoComissionado.cs:65-76).</summary>
    public static ValidationResult ValidarComissionadosUnicos(IEnumerable<DocumentoComissionado> comissionados)
        => Repetido(comissionados, c => c.IdComissionado) ? Falha("IdComissionado", MsgComissionadoJaInformado) : ValidationResult.Ok();

    /// <summary>VAL-E4-23 — percentual do comissionado entre 0 e 100 (DocumentoComissionado.cs:161).</summary>
    public static ValidationResult ValidarPercentualComissionado(decimal percentual) => Faixa("Percentual", percentual);

    // ---- Parcelas ------------------------------------------------------------------------

    /// <summary>
    /// VAL-E4-27..31 — DocumentoParcelaLista.ValidateItems (60-123), na ordem do legado: total das
    /// parcelas (falha sozinho) e depois as datas de cada parcela, acumuladas numa mensagem só.
    /// </summary>
    /// <param name="parcelas">Parcelas na ordem da lista (a 1ª é a referência da sequência).</param>
    /// <param name="validarDataBloqueio">
    /// AcessoGlobalFactory.ValidarDataBloqueio(rótulo, data): devolve a mensagem de erro ou null
    /// (VAL-E4-28/29). Porta da data de bloqueio no E4-T05b; null = não validar.
    /// </param>
    public static ValidationResult ValidarParcelas(Documento documento, IReadOnlyList<DocumentoParcela> parcelas,
        Func<string, DateTime, string?>? validarDataBloqueio = null)
    {
        ArgumentNullException.ThrowIfNull(documento);
        ArgumentNullException.ThrowIfNull(parcelas);

        // VAL-E4-27 — TotalDigitado (Σ arredondada em 8) arredondado em 2 × ValorParcelado.
        var totalParcelas = ArredondamentoFinanceiro.Arredondar(
            ArredondamentoFinanceiro.Arredondar(parcelas.Sum(p => p.Valor), 8), 2);
        var valorDocumento = documento.ValorParcelado ?? 0m;
        if (totalParcelas != valorDocumento)
            return Falha("Parcelas", PrefixoDocumentoFinanceiro +
                string.Format(PtBr, MsgTotalParcelas, FormatarValor(totalParcelas), FormatarValor(valorDocumento)));

        var msg = new StringBuilder();
        var anterior = DateTime.MinValue;
        var validarSequencia = true;

        for (var i = 0; i < parcelas.Count; i++)
        {
            var parcela = parcelas[i];

            // VAL-E4-28
            var erro = validarDataBloqueio?.Invoke("vencimento", parcela.DataVencimento);
            if (!string.IsNullOrEmpty(erro))
                msg.Append(string.Format(PtBr, MsgParcelaBloqueioVencimento, parcela.NumeroParcela, erro));

            // VAL-E4-29 — só com data de cobrança informada.
            if (parcela.DataCobranca is { } cobranca && cobranca > DateTime.MinValue)
            {
                erro = validarDataBloqueio?.Invoke("cobrança", cobranca);
                if (!string.IsNullOrEmpty(erro))
                    msg.Append(string.Format(PtBr, MsgParcelaBloqueioCobranca, parcela.NumeroParcela, erro));
            }

            // VAL-E4-30 — 1ª parcela: vencimento informado e ≥ emissão; senão desliga a sequência.
            if (i == 0)
            {
                anterior = parcela.DataVencimento;
                if (anterior == DateTime.MinValue || anterior < documento.DataEmissao)
                {
                    validarSequencia = false;
                    msg.Append(string.Format(PtBr, MsgPrimeiroVencimento, DataCurta(documento.DataEmissao)));
                }

                continue;
            }

            if (!validarSequencia)
                continue;

            // VAL-E4-31 — cada parcela vence depois da anterior.
            if (parcela.DataVencimento <= anterior)
                msg.Append(string.Format(PtBr, MsgVencimentoSequencia, parcela.NumeroParcela, DataCurta(anterior)));

            anterior = parcela.DataVencimento;
        }

        return msg.Length == 0
            ? ValidationResult.Ok()
            : Falha("Parcelas", PrefixoDocumentoFinanceiro + string.Format(PtBr, MsgParcelas, msg));
    }

    // ---- Apoio ---------------------------------------------------------------------------

    /// <summary>Funcoes.FormatarValor — máscara "###,###,###,##0.00".</summary>
    public static string FormatarValor(decimal valor) => valor.ToString("###,###,###,##0.00", PtBr);

    /// <summary>DateTime.ToShortDateString em pt-BR.</summary>
    private static string DataCurta(DateTime data) => data.ToString("d", PtBr);

    private static ValidationResult Faixa(string campo, decimal valor)
        => valor < 0m || valor > 100m ? Falha(campo, MsgValorForaFaixa) : ValidationResult.Ok();

    private static bool Repetido<T>(IEnumerable<T> itens, Func<T, int> chave)
        => itens.GroupBy(chave).Any(g => g.Count() > 1);

    private static ValidationResult Falha(string campo, string mensagem) => ValidationResult.Fail(new ValidationError(campo, mensagem));
}
