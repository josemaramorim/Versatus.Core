using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Application.Bases;

// Origem: servidor/objeto de negócio/gestao.financeira — DoctoItemFinanceiro.cs(+Lista),
// DocumentoMovto.cs, DoctoMovtoItemFinanceiroLista.cs (legado). Transcrito SEM refatorar (Regra 5).
// Cobre CALC-E4-10, CALC-E4-11 e CALC-E4-22 (matriz-rot.md#E4). O cálculo de cada item (juros, multa,
// desconto, composto, conversão por índice) é o da base do E1 — CalculadoraItemFinanceiroBase,
// CALC-E1-01..06, com golden próprio; aqui ficam a base de cálculo do item do documento e os totais.
// Golden: tests/Versatus.GestaoFinanceira.Tests/E4/golden/*.csv (origem=legado).
// Matemática em double, como no legado (decisão do usuário em 2026-12-23 — ver ArredondamentoFinanceiro);
// entrada e saída em decimal, devolvidas com Convert.ToDecimal (15 dígitos).
public static class CalculadoraItemFinanceiro
{
    /// <summary>
    /// CALC-E4-10 — DoctoItemFinanceiro.RetornarValorBaseItemFinanceiro (75-85): base 0 → pendente da parcela;
    /// item aplicado sobre o ValorParcelado com cálculo Somar/Subtrair → percentual do valor sobre o
    /// ValorParceladoOriginal da parcela (que no legado é o próprio Valor da parcela, 1379-1383).
    /// Parcela com valor 0 nesse ramo: o legado estoura (OverflowException) — aqui também.
    /// </summary>
    public static decimal ValorBaseItemFinanceiro(decimal valorBaseCalculo, decimal parcelaValorPendente,
        decimal parcelaValorParceladoOriginal, ItemFinanceiroAplicacao aplicacao, CalculoItemFinanceiro calculo)
    {
        double valor = (valorBaseCalculo == 0 ? (double)parcelaValorPendente : (double)valorBaseCalculo);

        if (aplicacao == ItemFinanceiroAplicacao.ValorParcelado &&
           (calculo == CalculoItemFinanceiro.Somar ||
            calculo == CalculoItemFinanceiro.Subtrair))
            valor = ((valor / (double)parcelaValorParceladoOriginal) * 100);

        // Parcela com valor 0: Infinity → o Convert.ToDecimal do Arredondar lança OverflowException, como no legado.
        return Convert.ToDecimal(ArredondamentoFinanceiro.Arredondar(valor, 2));
    }

    /// <summary>Item do documento visto pelo total da parcela (CALC-E4-11).</summary>
    /// <param name="Aplica">Resultado de <c>AplicarItemFinanceiro(vencimento)</c>.</param>
    /// <param name="Calcular">
    /// <c>CalcularItem(dias, dataBase)</c> do item (CALC-E1-06). Recebe o índice do item aplicado e os
    /// acréscimos/descontos já acumulados, que o legado passa em <c>SetBaseCalculoItemFinanceiro</c>.
    /// </param>
    public sealed record ItemParcela(bool Aplica, Func<int, int, decimal, decimal, decimal> Calcular);

    /// <summary>
    /// CALC-E4-11 — DoctoItemFinanceiroLista.TotalItemFinanceiroDoctoParcela (101-135): dias = |vencimento −
    /// data base|; cada item é arredondado a 2 casas e somado no acréscimo (≥ 0) ou no desconto (&lt; 0);
    /// resultado = |acréscimo| − |desconto| a 2 casas.
    /// </summary>
    /// <param name="itens">Itens do documento, na ordem da lista.</param>
    /// <param name="vencimento">Vencimento da parcela.</param>
    /// <param name="dataBase">Data base do cálculo (data do sistema por padrão).</param>
    /// <returns>Total e os dias do último item aplicado (0 se nenhum).</returns>
    public static (decimal Total, int Dias) TotalItemFinanceiroParcela(IReadOnlyList<ItemParcela> itens,
        DateTime vencimento, DateTime dataBase)
    {
        double valor = 0;
        double acrescimo = 0;
        double desconto = 0;

        if (itens.Count == 0)
            return (Convert.ToDecimal(valor), 0);

        int index = 0;
        int dias = 0;
        foreach (ItemParcela dif in itens)
        {
            if (!dif.Aplica)
                continue;

            dias = Math.Abs((vencimento - dataBase).Days);

            valor = (double)dif.Calcular(index, dias, Convert.ToDecimal(Math.Abs(acrescimo)), Convert.ToDecimal(Math.Abs(desconto)));

            if (valor < 0)
                desconto = desconto + ArredondamentoFinanceiro.Arredondar(valor, 2);
            else
                acrescimo = acrescimo + ArredondamentoFinanceiro.Arredondar(valor, 2);

            index++;
        }

        valor = ArredondamentoFinanceiro.Arredondar(Math.Abs(acrescimo) - Math.Abs(desconto), 2);

        return (Convert.ToDecimal(valor), dias);
    }

    /// <summary>Item financeiro de um movimento da parcela (CALC-E4-21/22).</summary>
    /// <param name="ValorCalculado">ValorCalculado do item.</param>
    /// <param name="ValorConvertido">
    /// ValorCalculado convertido do índice da liquidação para o do documento (IndiceConversor, CALC-E3-05).
    /// </param>
    /// <param name="Desconto">Flag Desconto do item financeiro.</param>
    /// <param name="NaturezaCredora">Natureza do item financeiro = Credora.</param>
    /// <param name="AplicarComissao">Flag AplicarComissao do item do movimento.</param>
    public sealed record ItemMovimento(decimal ValorCalculado, decimal ValorConvertido, bool Desconto,
        bool NaturezaCredora, bool AplicarComissao);

    /// <summary>
    /// CALC-E4-22 — DocumentoMovto.RetornarTotalItemFinanceiro (178-205): acréscimo − desconto pela flag
    /// Desconto, com o valor convertido quando <paramref name="converter"/>. Sem arredondamento.
    /// </summary>
    public static decimal TotalItemFinanceiroMovimento(IReadOnlyList<ItemMovimento> itens, bool converter)
        => Convert.ToDecimal(TotalItemFinanceiroMovimentoDouble(itens, converter));

    internal static double TotalItemFinanceiroMovimentoDouble(IReadOnlyList<ItemMovimento> itens, bool converter)
    {
        if (itens.Count == 0)
            return 0;

        double desconto = 0;
        double acrescimo = 0;
        double valor;

        foreach (ItemMovimento dmif in itens)
        {
            valor = (double)dmif.ValorCalculado;

            if (converter)
                valor = (double)dmif.ValorConvertido;

            if (dmif.Desconto)
                desconto += valor;
            else
                acrescimo += valor;
        }

        return (acrescimo - desconto);
    }

    /// <summary>
    /// CALC-E4-22 — DoctoMovtoItemFinanceiroLista.Total (50-63): + ValorCalculado se a natureza é credora,
    /// senão − (critério diferente da flag Desconto — Q13).
    /// </summary>
    public static decimal TotalListaMovimento(IEnumerable<ItemMovimento> itens)
    {
        double total = 0;
        foreach (ItemMovimento item in itens)
        {
            if (item.NaturezaCredora)
                total += (double)item.ValorCalculado;
            else
                total -= (double)item.ValorCalculado;
        }

        return Convert.ToDecimal(total);
    }

    /// <summary>
    /// CALC-E4-22 — DoctoMovtoItemFinanceiroLista.TotalItensFinanceirosComissao (89-111): só itens com
    /// AplicarComissao, − se desconto; 2 casas e SEM valor absoluto (o sinal indica a natureza na comissão).
    /// </summary>
    public static decimal TotalItensFinanceirosComissao(IEnumerable<ItemMovimento> itens)
    {
        double total = 0;
        foreach (ItemMovimento dmif in itens)
        {
            if (!dmif.AplicarComissao)
                continue;

            if (dmif.Desconto)
                total -= (double)dmif.ValorCalculado;
            else
                total += (double)dmif.ValorCalculado;
        }

        return Convert.ToDecimal(ArredondamentoFinanceiro.Arredondar(total, 2));
    }
}
