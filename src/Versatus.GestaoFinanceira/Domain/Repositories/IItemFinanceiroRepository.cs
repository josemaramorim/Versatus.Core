using Microsoft.EntityFrameworkCore.Storage;
using Versatus.Framework.Repositories;
using Versatus.GestaoFinanceira.Domain.ItensFinanceiros;

namespace Versatus.GestaoFinanceira.Domain.Repositories;

// Origem: servidor/objeto de negócio/gestao.financeira/ItemFinanceiro.cs (legado). Tabelas: FINITEMFINANCEIRO
// (cadastro global, sem filial) + FINITEMFINANCEIROOPERACAO (filhas, por filial) — E5-T04a.
public interface IItemFinanceiroRepository : IRepositorio<ItemFinanceiro>
{
    Task<IDbContextTransaction> IniciarTransacaoAsync(CancellationToken cancellationToken = default);

    /// <summary>Lista sem as operações (leitura).</summary>
    Task<IReadOnlyList<ItemFinanceiro>> ListarAsync(string? texto, bool? ativo, CancellationToken cancellationToken = default);

    /// <summary>Item com as operações de todas as filiais (leitura) — ItemFinanceiro.ItensOperacao.</summary>
    Task<ItemFinanceiro?> ObterAsync(int idItemFinanceiro, CancellationToken cancellationToken = default);

    /// <summary>Item com as operações, rastreado para gravar.</summary>
    Task<ItemFinanceiro?> ObterParaEdicaoAsync(int idItemFinanceiro, CancellationToken cancellationToken = default);
}
