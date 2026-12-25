using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.GestaoFinanceira.Domain.Repositories;

namespace Versatus.GestaoFinanceira.Application.Handlers.Documentos;

public sealed record ExcluirDocumentoCommand(int IdDocumento);

/// <param name="Parcelas">As parcelas marcadas na tela de cancelamento (IdDocumentoParcela).</param>
/// <param name="DataMovimento">FINDOCTOCANCELADO.DATAMOVIMENTO.</param>
public sealed record CancelarDocumentoCommand(int IdDocumento, IReadOnlyCollection<int> Parcelas, string Motivo, DateTime DataMovimento);

// Origem: Documento.cs (ExecutarExcluir:442-455 dentro da transação do Remove do ObjetoNegocio;
// PersistirCancelamentoDocumento:2600-2655 na transação do chamador — a tela de cancelamento).
// Cobre (E4-T07b): OP-E4-02, 10, 13 — 1 handler = 1 transação; falha antes do commit desfaz tudo.

/// <summary>Exclusão de um documento financeiro (OP-E4-02).</summary>
public sealed class ExcluirDocumentoHandler(DocumentoPersistencia persistencia, IDocumentoRepository documentos)
{
    public async Task<Result<Documento>> ExecutarAsync(ExcluirDocumentoCommand comando, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        await using var transacao = await documentos.IniciarTransacaoAsync(cancellationToken);
        var excluido = await persistencia.ExcluirAsync(comando.IdDocumento, validarProcessoOrigem: true, cancellationToken);
        if (!excluido.IsSuccess)
            return excluido;   // a transação é desfeita no Dispose sem o commit

        await transacao.CommitAsync(cancellationToken);
        return excluido;
    }
}

/// <summary>Cancelamento das parcelas marcadas de um documento financeiro (OP-E4-10).</summary>
public sealed class CancelarDocumentoHandler(DocumentoPersistencia persistencia, IDocumentoRepository documentos)
{
    public async Task<Result<DoctoCancelado>> ExecutarAsync(CancelarDocumentoCommand comando, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        ArgumentNullException.ThrowIfNull(comando.Parcelas);

        await using var transacao = await documentos.IniciarTransacaoAsync(cancellationToken);
        var cancelado = await persistencia.CancelarAsync(comando.IdDocumento, comando.Parcelas, comando.Motivo, comando.DataMovimento,
            cancellationToken);
        if (!cancelado.IsSuccess)
            return cancelado;

        await transacao.CommitAsync(cancellationToken);
        return cancelado;
    }
}
