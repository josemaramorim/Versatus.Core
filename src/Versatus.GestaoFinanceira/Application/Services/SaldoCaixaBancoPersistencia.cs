using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;

namespace Versatus.GestaoFinanceira.Application.Services;

// Origem: acesso.global/Saldo/SaldoManager.cs (SaldoTrans_Committing 173-180, RecalcularSaldoFinanceiro 338-358),
// SaldoTransacao.cs (PersistirSaldos 136-142, SaldoTransacaoItem.PersistirSaldos 399-405), SaldoItem.cs
// (PersistirSaldos 59-66, PersistirData 71-91, InserirSaldoItem 39-53) e Helpers/SaldoCaixaHelper.cs
// (ExecutarRecalculoSaldoFinanceiro 1198-1221). Cobre (E5-T06a): OP-E5-10, OP-E5-11, OP-E5-13.
//
// O cálculo (os itens, os valores e a linha nova) é o motor puro da E5-T05a; aqui só a ordem dos comandos.
// ConfiguracaoServidor.Cfg.DesativaCalculoSaldo (configuração do servidor legado que desligava todo o saldo) não
// existe no sistema novo: o saldo é sempre gravado.
public sealed class SaldoCaixaBancoPersistencia(ISaldoCaixaBancoGravacao gravacao)
{
    /// <summary>
    /// OP-E5-10/11 — o que o legado faz no evento Committing da transação: cada item acumulado, na ordem em que
    /// entrou, grava os valores da data (UPDATE; sem linha na data, INSERT da linha nova e de novo o UPDATE) e depois
    /// soma os saldos nas datas posteriores. Chamar dentro da transação do handler, antes do commit.
    /// </summary>
    public async Task PersistirAsync(AcumuladorSaldoCaixa acumulador, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(acumulador);

        foreach (var item in acumulador.Itens)
        {
            await PersistirDataAsync(item.Item, item.Valores, cancellationToken);

            // PersistirDatasPosteriores
            if (item.Saldos.Count > 0)
                await gravacao.SomarNasDatasPosterioresAsync(item.Item, item.Saldos, cancellationToken);
        }
    }

    // SaldoItem.PersistirData (71-91)
    private async Task PersistirDataAsync(ItemSaldoCaixa item, IReadOnlyDictionary<string, decimal> valores, CancellationToken cancellationToken)
    {
        if (valores.Count == 0)
            return;

        if (await gravacao.SomarNaDataAsync(item, valores, cancellationToken) > 0)
            return;

        // Se nenhuma linha foi alterada, não há registro para a data: InserirSaldoItem e o UPDATE de novo.
        // No legado só os dois itens de FINSALDOCAIXABANCO chegam aqui; FINCAIXABANCO e FINCONTABANCARIA sempre têm a
        // linha (FK do movimento). Se faltasse, o legado gravaria uma linha de FINSALDOCAIXABANCO e repetiria o UPDATE
        // sem fim — o novo para com erro de infraestrutura.
        if (!item.TemData)
            throw new InvalidOperationException($"Linha de {item.Tabela} não encontrada para o caixa/banco {item.IdCaixaBanco} da filial {item.IdFilial}.");

        var anterior = await gravacao.ObterLinhaAnteriorAsync(item.IdFilial, item.IdCaixaBanco, item.Data, cancellationToken);
        await gravacao.InserirLinhaAsync(SaldoCaixaBancoCalculo.NovaLinha(item, anterior), cancellationToken);

        if (await gravacao.SomarNaDataAsync(item, valores, cancellationToken) == 0)
            throw new InvalidOperationException($"A linha de FINSALDOCAIXABANCO de {item.Data:dd/MM/yyyy} não foi gravada para o caixa/banco {item.IdCaixaBanco}.");
    }

    /// <summary>
    /// OP-E5-13 — ExecutarRecalculoSaldoFinanceiro (1198-1221): saldos persistidos antes da data → zera → movimentos →
    /// passos do motor (CALC-E5-08) na ordem do legado. Chamar dentro da transação do handler.
    /// </summary>
    public async Task RecalcularAsync(int idFilial, FiltroRecalculoSaldo filtro, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        // Retornar lista de caixas/banco salvo no saldo
        var persistidos = await gravacao.ListarSaldosPersistidosAsync(idFilial, filtro, cancellationToken);

        // Zerar saldo caixa/banco, conta bancaria e saldo
        await gravacao.ZerarSaldoFinanceiroAsync(idFilial, filtro, cancellationToken);

        // Filtrar movimento financeiro para gerar saldo financeiro
        var linhas = await gravacao.ListarMovimentosRecalculoAsync(idFilial, filtro, cancellationToken);

        // Salvar/atualizar saldo financeiro
        foreach (var passo in RecalculoSaldoFinanceiroCalculo.Calcular(linhas, persistidos, idFilial))
        {
            switch (passo)
            {
                case InserirSaldoCaixaBanco inserir:
                    await gravacao.InserirLinhaAsync(inserir.Linha, cancellationToken);
                    break;
                case AtualizarCaixaBanco atualizar:
                    await gravacao.AtualizarCaixaBancoAsync(idFilial, atualizar, cancellationToken);
                    break;
            }
        }
    }
}
