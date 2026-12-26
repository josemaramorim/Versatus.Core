using Microsoft.EntityFrameworkCore;
using Versatus.SharedKernel.Enums;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.GestaoFinanceira.Domain.Repositories;

namespace Versatus.GestaoFinanceira.Infrastructure.Repositories;

// Origem: servidor/objeto de negócio/gestao.financeira/MovimentoFinanceiro.cs (legado). Tabela: FINMOVIMENTO (E5-T04b1).
public class MovimentoFinanceiroRepository(GestaoFinanceiraDbContext context, GestaoFinanceiraReadDbContext readContext)
    : GestaoFinanceiraRepositorioBase<MovimentoFinanceiro>(context, readContext), IMovimentoFinanceiroRepository
{
    public Task<MovimentoFinanceiro?> ObterAsync(int idMovimentoFinanceiro, int idFilial, CancellationToken cancellationToken = default)
        => ReadDbSet.FirstOrDefaultAsync(x => x.IdMovimentoFinanceiro == idMovimentoFinanceiro && x.IdFilial == idFilial, cancellationToken);

    public Task<MovimentoFinanceiro?> ObterParaEdicaoAsync(int idMovimentoFinanceiro, int idFilial, CancellationToken cancellationToken = default)
        => DbSet.FirstOrDefaultAsync(x => x.IdMovimentoFinanceiro == idMovimentoFinanceiro && x.IdFilial == idFilial, cancellationToken);

    public async Task<IReadOnlyList<MovimentoFinanceiro>> ListarConciliadosAsync(int idFilial, int idCaixaBanco, DateTime dataConciliacao,
        CancellationToken cancellationToken = default)
    {
        var data = dataConciliacao.Date;
        return await ReadDbSet
            .Where(x => x.IdFilial == idFilial && x.IdCaixaBanco == idCaixaBanco && x.IdSituacao == SituacaoMovimento.Normal
                && x.Conciliado && x.DataConciliacao == data)
            .OrderBy(x => x.IdMovimentoFinanceiro)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MovimentoFinanceiro>> ListarAConciliarAsync(int idFilial, FiltroMovimentoAConciliarDto filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        var query = ReadDbSet.Where(x => x.IdFilial == idFilial && x.IdCaixaBanco == filtro.IdCaixaBanco
            && x.IdSituacao == SituacaoMovimento.Normal && !x.Conciliado);

        // 0 = cheque emitido, 1 = lançamento pendente, 2 = ambos. O NotEquals do legado vira "IDPROCESSOORIGEM <> 500" no
        // SQL, que deixa de fora a origem NULL: o filtro abaixo reproduz isso (o != do EF incluiria o NULL).
        if (filtro.Opcao == OpcaoMovimentoConciliacao.ChequeEmitido)
            query = query.Where(x => x.IdProcessoOrigem == ProcessoOrigem.MovimentoChequeEmitido);
        else if (filtro.Opcao == OpcaoMovimentoConciliacao.LancamentoPendente)
            query = query.Where(x => x.IdProcessoOrigem != null && x.IdProcessoOrigem != ProcessoOrigem.MovimentoChequeEmitido);

        if (!string.IsNullOrEmpty(filtro.Documento))
            query = query.Where(x => x.Documento == filtro.Documento);
        if (filtro.DataInicial is { } inicial)
            query = query.Where(x => x.DataMovimento >= inicial);
        if (filtro.DataFinal is { } final)
            query = query.Where(x => x.DataMovimento <= final);
        if (filtro.ValorInicial is > 0m)
            query = query.Where(x => x.Valor >= filtro.ValorInicial.Value);
        if (filtro.ValorFinal is > 0m)
            query = query.Where(x => x.Valor <= filtro.ValorFinal.Value);
        if (filtro.Natureza is { } natureza && natureza != 0)
            query = query.Where(x => x.IdNatureza == natureza);

        return await query.OrderBy(x => x.DataMovimento).ThenBy(x => x.IdMovimentoFinanceiro).ToListAsync(cancellationToken);
    }
}
