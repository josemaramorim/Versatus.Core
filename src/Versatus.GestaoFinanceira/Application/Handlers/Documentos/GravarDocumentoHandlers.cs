using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.GestaoFinanceira.Domain.Repositories;

namespace Versatus.GestaoFinanceira.Application.Handlers.Documentos;

/// <summary>O que fazer com as parcelas antes de gravar — o que a tela do legado fazia ao editar o documento.</summary>
public enum AjusteParcelas
{
    /// <summary>Grava as parcelas como vieram.</summary>
    Nenhum,

    /// <summary>Refaz as parcelas pela condição de pagamento (IdCondicaoPagamento.set → AplicarCondicaoPagamento(true)).</summary>
    GerarPelaCondicao,

    /// <summary>Recalcula os valores das parcelas (troca de valor/emissão/índice → AplicarCondicaoPagamento(false)).</summary>
    RecalcularValores,
}

public sealed record IncluirDocumentoCommand(Documento Documento, AjusteParcelas Parcelas = AjusteParcelas.Nenhum);

public sealed record AlterarDocumentoCommand(Documento Documento, AjusteParcelas Parcelas = AjusteParcelas.Nenhum);

// Origem: Documento.cs (ExecutarPersistir:250-262 dentro da transação do Persist do ObjetoNegocio) e a tela
// FDocumento (troca da condição de pagamento / do valor antes de gravar).
// Cobre (E4-T07a1): OP-E4-01, 06, 17..21, 28 — 1 handler = 1 transação; falha antes do commit desfaz tudo.
public abstract class GravarDocumentoHandlerBase(DocumentoPersistencia persistencia, IDocumentoRepository documentos)
{
    public const string MsgDocumentoJaGravado = "O documento já está gravado: use a alteração.";

    protected async Task<Result<Documento>> GravarAsync(Documento documento, AjusteParcelas ajuste, CancellationToken cancellationToken)
    {
        var ajustado = ajuste switch
        {
            AjusteParcelas.GerarPelaCondicao => await persistencia.DefinirCondicaoPagamentoAsync(documento, documento.IdCondicaoPagamento,
                reaplicar: true, cancellationToken),
            AjusteParcelas.RecalcularValores => await persistencia.RecalcularCondicaoPagamentoAsync(documento, cancellationToken),
            _ => Result<Documento>.Ok(documento),
        };
        if (!ajustado.IsSuccess)
            return ajustado;

        await using var transacao = await documentos.IniciarTransacaoAsync(cancellationToken);
        var gravado = await persistencia.PersistirAsync(documento, cancellationToken);
        if (!gravado.IsSuccess)
            return gravado;   // a transação é desfeita no Dispose sem o commit

        await transacao.CommitAsync(cancellationToken);
        return gravado;
    }
}

/// <summary>Inclusão de um documento financeiro (OP-E4-01 com IdDocumento 0).</summary>
public sealed class IncluirDocumentoHandler(DocumentoPersistencia persistencia, IDocumentoRepository documentos)
    : GravarDocumentoHandlerBase(persistencia, documentos)
{
    public Task<Result<Documento>> ExecutarAsync(IncluirDocumentoCommand comando, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        ArgumentNullException.ThrowIfNull(comando.Documento);

        return comando.Documento.IdDocumento != 0
            ? Task.FromResult(Result<Documento>.Fail(new ValidationError("IdDocumento", MsgDocumentoJaGravado)))
            : GravarAsync(comando.Documento, comando.Parcelas, cancellationToken);
    }
}

/// <summary>Alteração de um documento financeiro gravado (OP-E4-01 com IdDocumento informado).</summary>
public sealed class AlterarDocumentoHandler(DocumentoPersistencia persistencia, IDocumentoRepository documentos)
    : GravarDocumentoHandlerBase(persistencia, documentos)
{
    public Task<Result<Documento>> ExecutarAsync(AlterarDocumentoCommand comando, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        ArgumentNullException.ThrowIfNull(comando.Documento);

        return comando.Documento.IdDocumento == 0
            ? Task.FromResult(Result<Documento>.Fail(new ValidationError("IdDocumento", DocumentoPersistencia.MsgNaoEncontrado)))
            : GravarAsync(comando.Documento, comando.Parcelas, cancellationToken);
    }
}
