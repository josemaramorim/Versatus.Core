using System.Globalization;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Application.Services;

// Origem: cliente/aplicativo.gestao.financeira/FDocumentoManutencao.cs (PersistirDocumento:150-170,
// PersistirDocumentoFinanceiro:171-183, PersitirDocumentoParcela:184-206, PersistirDocumentoItemFinanceiro:207-246,
// travas da tela: binderControl_BinderEnableChanging:53-68, binderControlParcela_BinderEnableChanging:79-91,
// binderControlParcela_BeforeBizObjectUpdate:92-111, lookupDocumento_GetExtraFilter/ValidarDocumento) +
// servidor/gestao.financeira/DocumentoManutencao.cs (Assimilar, PersitirRateioDocumento) +
// DocumentoParcelaManutencao.cs (Assimilar:819-850). Nenhum dos três tem commit no repositório (snapshot original).
// Cobre (E4-T07c): OP-E4-12, 22 — decisões do usuário 2026-12-24: a transação inteira da tela (documento,
// parcelas, itens financeiros e imagem do boleto); rateio enviado é recusado até o MOD-02; as travas da tela
// viram validação no servidor.
//
// Sem estado entre chamadas (API): o comando traz o estado final do que a tela edita. O documento é regravado
// se número, cedente ou histórico mudaram (o updateDocto da tela); cada parcela enviada é uma parcela editada
// (ParcelaEditadaManutencao); a lista de itens, quando enviada, é a lista final (inclui, altera e exclui).

/// <summary>Dados da parcela que a tela de manutenção edita (DocumentoParcelaManutencao.Assimilar).</summary>
public sealed record ParcelaManutencao(int IdDocumentoParcela, bool Boleto, bool Remessa, int IdPortador, int IdFormaCobranca,
    int? IdBanco, string? NumeroAgencia, string? DigitoAgencia, string? ContaCorrente, string? DigitoConta, string? Favorecido,
    string? TipoConta, string? CpfCnpjFavorecido, string? Complemento, bool? AVista);

/// <param name="Parcelas">Só as parcelas editadas; vazio ou null = nenhuma.</param>
/// <param name="ItensFinanceiros">A lista final dos itens; null = a aba de itens não foi mexida.</param>
/// <param name="AlterarRateio">O rateio foi editado (até o MOD-02 migrar o rateio, é recusado).</param>
public sealed record ManutencaoDocumento(int IdDocumento, string NumeroDocumento, string NumeroCedente, string Historico,
    IReadOnlyCollection<ParcelaManutencao>? Parcelas = null, IReadOnlyCollection<DoctoItemFinanceiro>? ItensFinanceiros = null,
    bool AlterarRateio = false);

public class DocumentoManutencaoService(
    IDocumentoRepository documentoRepository,
    ICadastroDocumentoConsulta cadastro,
    DocumentoPersistencia persistencia,
    IRateioDocumentoPorta rateioDocumento,
    IImagemBoletoParcelaPorta imagemBoleto,
    IGeradorSequencial geradorSequencial,
    IContextoExecucao contexto)
{
    // FDocumentoManutencao.binderControlParcela_BeforeBizObjectUpdate:98-104 (Mensagem.Informar, sem prefixo).
    public const string MsgBoletoNovamente = "NÃO é permitido marcar novamente o boleto, pois as informações referentes ao boleto já foram limpadas.\r\n"
        + "Caso queira restaurar as informações do boleto, cancelar e refazer novamente o processo de manutenção do documento.";

    // Travas da tela sem texto no legado (o lookup só listava esses documentos; os campos ficavam bloqueados).
    // O texto da recusa do documento fica no recurso de idioma (LanguageManager item 1), que não está no snapshot.
    public const string MsgSituacaoDocumento = "Somente é permitida a manutenção de documento 'Aberto' ou 'Liquidado parcial'.";
    public const string MsgNumeroSequencial = "O número do documento não pode ser alterado: o tipo de documento é sequencial.";
    public const string MsgSituacaoParcela = "A parcela {0} não está 'Aberta' ou 'Liquidada parcial': não é permitida a manutenção.";
    public const string MsgItemNaoEncontrado = "O item financeiro {0} não pertence a este documento.";

    /// <summary>
    /// OP-E4-12 + OP-E4-22 na ordem da tela: documento (Assimilar + Persist), rateio, cada parcela editada
    /// (Assimilar + Persist; sem boleto, apaga a imagem) e os itens financeiros. O handler abre e confirma a transação.
    /// </summary>
    public async Task<Result<Documento>> ExecutarAsync(ManutencaoDocumento comando, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var persistido = await documentoRepository.ObterCompletoAsync(comando.IdDocumento, contexto.IdFilial, cancellationToken);
        if (persistido is null)
            return Falha("IdDocumento", DocumentoPersistencia.MsgNaoEncontrado);

        if (!EmManutencao(persistido.IdSituacao))
            return Falha("IdSituacao", MsgSituacaoDocumento);

        var documentoAlterado = !string.Equals(persistido.NumeroDocumento, comando.NumeroDocumento, StringComparison.Ordinal)
            || !string.Equals(persistido.NumeroCedente, comando.NumeroCedente, StringComparison.Ordinal)
            || !string.Equals(persistido.Historico, comando.Historico, StringComparison.Ordinal);

        if (!string.Equals(persistido.NumeroDocumento, comando.NumeroDocumento, StringComparison.Ordinal)
            && (await cadastro.ObterTipoDocumentoAsync(persistido.IdTipoDocumento, cancellationToken))?.Sequencial == true)
            return Falha("NumeroDocumento", MsgNumeroSequencial);

        if (comando.AlterarRateio)
        {
            var rateio = await rateioDocumento.ValidarManutencaoAsync(persistido, cancellationToken);
            if (!rateio.IsValid)
                return Result<Documento>.Fail([.. rateio.Errors]);
        }

        var parcelas = new List<DocumentoParcela>();
        foreach (var editada in comando.Parcelas ?? [])
        {
            var parcela = persistido.Parcelas.FirstOrDefault(p => p.IdDocumentoParcela == editada.IdDocumentoParcela);
            if (parcela is null)
                return Falha("Parcelas", string.Format(CultureInfo.InvariantCulture, DocumentoPersistencia.MsgParcelaNaoEncontrada,
                    editada.IdDocumentoParcela));
            if (!EmManutencao(parcela.IdSituacao))
                return Falha("Parcelas", string.Format(CultureInfo.InvariantCulture, MsgSituacaoParcela, parcela.NumeroParcela));
            if (!parcela.Boleto && editada.Boleto)
                return Falha("Boleto", MsgBoletoNovamente);

            Assimilar(parcela, editada);
            parcelas.Add(parcela);
        }

        var itens = await PrepararItensAsync(persistido, comando.ItensFinanceiros, cancellationToken);
        if (!itens.IsSuccess)
            return Result<Documento>.Fail([.. itens.Errors]);

        // ---- Gravação (FDocumentoManutencao.PersistirDocumento) ----------------------------------------
        if (documentoAlterado)
        {
            persistido.NumeroDocumento = comando.NumeroDocumento;   // DocumentoManutencao.Assimilar
            persistido.NumeroCedente = comando.NumeroCedente;
            persistido.Historico = comando.Historico;
            await documentoRepository.AtualizarDocumentoManutencaoAsync(persistido, cancellationToken);
        }

        foreach (var parcela in parcelas)
        {
            await documentoRepository.AtualizarParcelaManutencaoAsync(parcela, cancellationToken);
            if (!parcela.Boleto)
                await imagemBoleto.ExcluirAsync(parcela.IdDocumentoParcela, parcela.IdFilial, cancellationToken);
        }

        if (itens.Value is { } plano)
            await documentoRepository.GravarItensFinanceirosManutencaoAsync(plano.Gravar, plano.IdsGravados, plano.Excluir, cancellationToken);

        var gravado = await documentoRepository.ObterCompletoAsync(comando.IdDocumento, contexto.IdFilial, cancellationToken);
        return Result<Documento>.Ok(gravado!);
    }

    /// <summary>
    /// DocumentoParcelaManutencao.Assimilar:819-850 — copia os dados de cobrança; sem remessa limpa nome, data e
    /// hora do arquivo (VAL-E4-35); sem boleto limpa conta, nosso número (+dígito, sequencial) e código de barras
    /// (VAL-E4-34).
    /// </summary>
    public static void Assimilar(DocumentoParcela parcela, ParcelaManutencao editada)
    {
        ArgumentNullException.ThrowIfNull(parcela);
        ArgumentNullException.ThrowIfNull(editada);

        parcela.Boleto = editada.Boleto;
        parcela.Remessa = editada.Remessa;
        parcela.IdPortador = editada.IdPortador;
        parcela.IdFormaCobrancaParcela = editada.IdFormaCobranca;
        parcela.IdBanco = editada.IdBanco;
        parcela.NumeroAgencia = editada.NumeroAgencia;
        parcela.DigitoAgencia = editada.DigitoAgencia;
        parcela.ContaCorrente = editada.ContaCorrente;
        parcela.DigitoConta = editada.DigitoConta;
        parcela.Favorecido = editada.Favorecido;
        parcela.TipoConta = editada.TipoConta;
        parcela.CpfCnpjFavorecido = editada.CpfCnpjFavorecido;
        parcela.Complemento = editada.Complemento;
        parcela.AVista = editada.AVista;

        if (!editada.Remessa)
        {
            parcela.NomeArquivoRemessa = null;
            parcela.DataArquivoRemessa = null;   // DateTime.MinValue no legado = NULL
            parcela.HoraArquivoRemessa = null;
        }

        if (!editada.Boleto)
        {
            parcela.IdCaixaBancoParcela = null;
            parcela.NossoNumero = null;
            parcela.NossoNumeroDigito = null;
            parcela.NossoNumeroSequencial = 0;
            parcela.CodigoBarras = null;
        }
    }

    private sealed record PlanoItens(IReadOnlyList<DoctoItemFinanceiro> Gravar, IReadOnlyCollection<int> IdsGravados,
        IReadOnlyList<DoctoItemFinanceiro> Excluir);

    /// <summary>
    /// PersistirDocumentoItemFinanceiro:207-246: os itens da lista com id gravado são alterados, os demais incluídos
    /// (sequencial DoctoItemFinanceiro); os gravados que saíram da lista são excluídos. Valida item repetido
    /// (VAL-E4-19) e item × operação (VAL-E4-14), as validações do DoctoItemFinanceiro.Persist.
    /// </summary>
    private async Task<Result<PlanoItens?>> PrepararItensAsync(Documento persistido, IReadOnlyCollection<DoctoItemFinanceiro>? itens,
        CancellationToken cancellationToken)
    {
        if (itens is null)
            return Result<PlanoItens?>.Ok(null);

        var gravados = persistido.ItensFinanceiros.Select(i => i.IdDoctoItemFinanceiro).ToHashSet();
        var desconhecido = itens.FirstOrDefault(i => i.IdDoctoItemFinanceiro != 0 && !gravados.Contains(i.IdDoctoItemFinanceiro));
        if (desconhecido is not null)
            return Result<PlanoItens?>.Fail(new ValidationError("ItensFinanceiros",
                string.Format(CultureInfo.InvariantCulture, MsgItemNaoEncontrado, desconhecido.IdDoctoItemFinanceiro)));

        var unicos = DocumentoValidador.ValidarItensFinanceirosUnicos(itens);
        if (!unicos.IsValid)
            return Result<PlanoItens?>.Fail([.. unicos.Errors]);

        var simulado = new Documento { PagarReceber = persistido.PagarReceber, IdOperacao = persistido.IdOperacao };
        foreach (var item in itens)
            simulado.AdicionarItemFinanceiro(new DoctoItemFinanceiro { IdItemFinanceiro = item.IdItemFinanceiro });
        var operacao = await persistencia.ValidarItensFinanceirosOperacaoAsync(simulado, cancellationToken);
        if (!operacao.IsValid)
            return Result<PlanoItens?>.Fail([.. operacao.Errors]);

        var gravar = new List<DoctoItemFinanceiro>();
        foreach (var item in itens)
        {
            item.IdDocumento = persistido.IdDocumento;
            item.IdFilial = persistido.IdFilial;
            if (item.IdDoctoItemFinanceiro == 0)
                item.IdDoctoItemFinanceiro = await geradorSequencial.ProximoAsync(DocumentoPersistencia.NomeSequencialItemFinanceiro,
                    SequencialTipo.Filial, cancellationToken);
            gravar.Add(item);
        }

        var mantidos = gravar.Select(i => i.IdDoctoItemFinanceiro).ToHashSet();
        var excluir = persistido.ItensFinanceiros.Where(i => !mantidos.Contains(i.IdDoctoItemFinanceiro)).ToList();
        return Result<PlanoItens?>.Ok(new PlanoItens(gravar, gravados, excluir));
    }

    // lookupDocumento_GetExtraFilter / ValidarDocumento e binderControlParcela_BinderEnableChanging.
    private static bool EmManutencao(SituacaoDocumento situacao)
        => situacao is SituacaoDocumento.Aberto or SituacaoDocumento.LiquidadoParcial;

    private static Result<Documento> Falha(string campo, string mensagem) => Result<Documento>.Fail(new ValidationError(campo, mensagem));
}
