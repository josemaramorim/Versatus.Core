using Microsoft.EntityFrameworkCore.Storage;
using Versatus.Framework.Repositories;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.Repositories;

/// <summary>
/// Repositório do agregado Documento (FINDOCUMENTO + filhos) e das consultas de parcela
/// (OP-E4-27). CQRS leve (Artigo VII.4): as consultas usam o ReadContext; a gravação (E4-T07a1) usa o
/// Context de escrita, dentro da transação aberta pelo handler.
/// </summary>
public interface IDocumentoRepository : IRepositorio<Documento>
{
    /// <summary>Uma transação = uma operação (Artigo VII.6); o handler confirma.</summary>
    Task<IDbContextTransaction> IniciarTransacaoAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// OP-E4-01 passo 3 (base.ExecutarPersistir: FINDOCUMENTO + listas) e OP-E4-17/28: grava o documento e os
    /// filhos; cada parcela num comando próprio, por causa da trigger TRGFINDOCUMENTOPARCELA (DÚVIDA-E4-6 —
    /// decisão do usuário 2026-12-24: um SaveChanges por parcela). Na alteração, os filhos que estavam em
    /// <paramref name="persistido"/> e não vêm mais são excluídos antes.
    /// </summary>
    Task GravarAsync(Documento documento, Documento? persistido, CancellationToken cancellationToken = default);

    /// <summary>
    /// OP-E4-02 — base.ExecutarExcluir (listas + FINDOCUMENTO): cada parcela num comando próprio (a trigger
    /// TRGFINDOCUMENTOPARCELA também trata o DELETE), depois os demais filhos e o documento.
    /// </summary>
    Task ExcluirAsync(Documento persistido, CancellationToken cancellationToken = default);

    /// <summary>
    /// OP-E4-10 — PersistirCancelamentoDocumento: DocumentoParcelaManutencao (uma parcela por comando) e
    /// DocumentoManutencao gravam só ValorCancelado e IdSituacao (as demais colunas mapeadas voltam com o valor
    /// carregado); depois FINDOCTOCANCELADO e FINDOCTOCANCELADOPARCELA.
    /// </summary>
    Task GravarCancelamentoAsync(Documento documento, IReadOnlyList<DocumentoParcela> parcelasCanceladas, DoctoCancelado cancelamento,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// OP-E4-12 — DocumentoManutencao.Persist: grava só NUMERODOCUMENTO, NUMEROCEDENTE e HISTORICO (as demais colunas
    /// mapeadas do legado voltam com o valor carregado). Sem auditoria, como no legado.
    /// </summary>
    Task AtualizarDocumentoManutencaoAsync(Documento documento, CancellationToken cancellationToken = default);

    /// <summary>
    /// OP-E4-22 — DocumentoParcelaManutencao.Persist depois do Assimilar: grava só as colunas de cobrança, boleto e
    /// remessa da parcela, num comando próprio (trigger TRGFINDOCUMENTOPARCELA).
    /// </summary>
    Task AtualizarParcelaManutencaoAsync(DocumentoParcela parcela, CancellationToken cancellationToken = default);

    /// <summary>
    /// FDocumentoManutencao.PersistirDocumentoItemFinanceiro:207-246 — grava os itens da lista (alterados se o id
    /// está em <paramref name="idsGravados"/>, incluídos se não) e exclui os que saíram da lista.
    /// </summary>
    Task GravarItensFinanceirosManutencaoAsync(IReadOnlyList<DoctoItemFinanceiro> gravar, IReadOnlyCollection<int> idsGravados,
        IReadOnlyList<DoctoItemFinanceiro> excluir, CancellationToken cancellationToken = default);

    /// <summary>Há FINDOCTOCANCELADO do documento (a FK recusaria a exclusão — decisão do usuário 2026-12-24).</summary>
    Task<bool> PossuiCancelamentoAsync(int idDocumento, int idFilial, CancellationToken cancellationToken = default);

    /// <summary>Materializa a consulta filtrada (Artigo VII.5 — o chamador pagina em memória).</summary>
    Task<IReadOnlyList<Documento>> ListarAsync(int idFilial, FiltroDocumentoDto filtro, CancellationToken cancellationToken = default);

    /// <summary>Só o cabeçalho.</summary>
    Task<Documento?> ObterAsync(int idDocumento, int idFilial, CancellationToken cancellationToken = default);

    /// <summary>Agregado inteiro: parcelas (com movimentos e itens), tributos, itens, comissionados e cartão.</summary>
    Task<Documento?> ObterCompletoAsync(int idDocumento, int idFilial, CancellationToken cancellationToken = default);

    /// <summary>Parcelas filtradas com o documento de cada uma (materializado).</summary>
    Task<IReadOnlyList<ParcelaComDocumento>> ListarParcelasAsync(int idFilial, FiltroParcelaDto filtro, CancellationToken cancellationToken = default);

    /// <summary>DocumentoParcela.Retornar(idFilial, idDocumentoParcela) — com os movimentos.</summary>
    Task<DocumentoParcela?> ObterParcelaAsync(int idFilial, int idDocumentoParcela, CancellationToken cancellationToken = default);

    /// <summary>DocumentoParcela.Retornar(idDocumento, numeroParcela, idFilial).</summary>
    Task<DocumentoParcela?> ObterParcelaPorNumeroAsync(int idDocumento, int numeroParcela, int idFilial, CancellationToken cancellationToken = default);

    /// <summary>DocumentoParcela.RetornarListaMovtoParcela — movimentos por (IdDocumentoParcela, IdFilial).</summary>
    Task<IReadOnlyList<DocumentoMovto>> ListarMovimentosDaParcelaAsync(int idFilial, int idDocumentoParcela, CancellationToken cancellationToken = default);

    /// <summary>DocumentoParcelaLista.ParcelaMovto — alguma parcela do documento tem movimento (VAL-E4-12).</summary>
    Task<bool> PossuiMovimentoAsync(int idDocumento, int idFilial, CancellationToken cancellationToken = default);

    /// <summary>DocumentoParcelaLista.ParcelaBoleto — alguma parcela do documento é boleto.</summary>
    Task<bool> PossuiBoletoAsync(int idDocumento, int idFilial, CancellationToken cancellationToken = default);

    /// <summary>Descrição do enumerado (GLOTIPOENUMERADO.DESCRICAO) — AcessoGlobalFactory.GetLabelEnum.</summary>
    Task<string?> ObterDescricaoEnumeradoAsync(int idEnumerado, CancellationToken cancellationToken = default);

    /// <summary>
    /// DocumentoFinanceiroBase.ValidarNumeroDocumento:356-366 — existe outro documento não cancelado com a
    /// mesma filial, entidade, tipo de documento, número e PagarReceber (VAL-E1-06).
    /// </summary>
    Task<bool> ExisteNumeroDocumentoAsync(int idFilial, int idEntidade, int idTipoDocumento, string numeroDocumento,
        PagarReceberTipo pagarReceber, int idDocumentoIgnorar, CancellationToken cancellationToken = default);
}

/// <summary>Parcela com os dados do documento usados na grade.</summary>
public sealed record ParcelaComDocumento(DocumentoParcela Parcela, string? NumeroDocumento, int IdEntidade,
    SharedKernel.Enums.PagarReceberTipo PagarReceber, int IdTipoDocumento = 0);
