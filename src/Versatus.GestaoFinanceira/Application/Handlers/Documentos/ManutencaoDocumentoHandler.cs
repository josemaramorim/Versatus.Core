using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.GestaoFinanceira.Domain.Repositories;

namespace Versatus.GestaoFinanceira.Application.Handlers.Documentos;

// Origem: FDocumentoManutencao.PersistirDocumento:150-170 — uma transação para documento, parcelas e itens;
// qualquer falha desfaz tudo (transacao.Rollback).
// Cobre (E4-T07c): OP-E4-12, 22 — 1 handler = 1 transação.

/// <summary>Manutenção do documento financeiro (OP-E4-12) e das parcelas (OP-E4-22).</summary>
public sealed class ManutencaoDocumentoHandler(DocumentoManutencaoService manutencao, IDocumentoRepository documentos)
{
    public async Task<Result<Documento>> ExecutarAsync(ManutencaoDocumento comando, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        await using var transacao = await documentos.IniciarTransacaoAsync(cancellationToken);
        var resultado = await manutencao.ExecutarAsync(comando, cancellationToken);
        if (!resultado.IsSuccess)
            return resultado;   // a transação é desfeita no Dispose sem o commit

        await transacao.CommitAsync(cancellationToken);
        return resultado;
    }
}
