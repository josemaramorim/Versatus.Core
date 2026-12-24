using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Application.Bases;

// Origem: servidor/objeto de negócio/gestao.financeira — Documento.cs, documentotributo.cs(+Lista),
// DocumentoParcela.cs, ParcelaBaseLista.cs, DocumentoMovto.cs, DocumentoMovtoLista.cs (legado).
// Transcrito SEM refatorar (Regra 5). Cobre CALC-E4-01..09, 13..19, 21, 23..25 (matriz-rot.md#E4).
// Golden: tests/Versatus.GestaoFinanceira.Tests/E4/golden/*.csv (origem=legado), gerados por
// specs/modulos/MOD-05/golden/legado/GeradorGoldenE4.cs. Igualdade exata de decimal.
//
// Matemática em double, como no legado (decisão do usuário em 2026-12-23 — ver ArredondamentoFinanceiro):
// a API recebe e devolve decimal; por dentro, cada fórmula converte as entradas para double, faz a
// conta como o original e devolve com Convert.ToDecimal (15 dígitos, como o legado ao gravar numeric).
//
// Cálculo puro: sem DbContext, sem I/O. O que o legado lia de objetos carregados (documento, parcela,
// item financeiro, condição de pagamento, feriados, IndiceConversor) chega por parâmetro.
// Fora daqui: CALC-E4-12 (contratos, fora do MOD-05) e CALC-E4-20 (vencimento padrão — fórmula da
// CondicaoPagamento do MOD-02, ainda não migrada).
public static class CalculoDocumentoFinanceiro
{
    private static double Arredondar(double valor, int casas) => ArredondamentoFinanceiro.Arredondar(valor, casas);

    private static decimal Dec(double valor) => Convert.ToDecimal(valor);

    /// <summary>CALC-E4-01 — Documento.ValorParcelado (1369) com DocumentoTributoLista.Total (74-85).</summary>
    public static decimal ValorParcelado(decimal valor, IEnumerable<decimal> valoresTributos)
    {
        double total = 0;
        foreach (decimal dt in valoresTributos)
            total += (double)dt;

        return Dec(Arredondar(((double)valor - total), 2));
    }

    /// <summary>
    /// CALC-E4-02 — Documento.ValorPendente (1829-1833), com <paramref name="valorBase"/> = ValorParcelado;
    /// CALC-E4-13 — DocumentoParcela.ValorPendente (1345-1349), com <paramref name="valorBase"/> = Valor da parcela.
    /// </summary>
    public static decimal ValorPendente(decimal valorBase, decimal liquidado, decimal cancelado, decimal revertido)
        => Dec(PendenteDouble((double)valorBase, (double)liquidado, (double)cancelado, (double)revertido));

    private static double PendenteDouble(double valorBase, double liquidado, double cancelado, double revertido)
        => Arredondar((valorBase - liquidado - cancelado - revertido), 2);

    /// <summary>
    /// CALC-E4-03 — Documento.RetornarSituacaoDocumento (2546-2567), com <paramref name="valorComparado"/> =
    /// ValorParcelado; CALC-E4-16 — DocumentoParcela.RetornarSituacaoParcela (1606-1625), com o Valor da parcela.
    /// Compara o total arredondado a 8 e a 2 casas ("para tentar evitar as diferenças da somatória").
    /// </summary>
    public static SituacaoDocumento Situacao(SituacaoDocumento situacaoAtual, decimal valorComparado,
        decimal liquidado, decimal cancelado, decimal revertido)
    {
        if (situacaoAtual == SituacaoDocumento.Cancelado)
            return situacaoAtual;

        double valorLiquidado = (double)liquidado;
        double valorRevertido = (double)revertido;
        if (valorLiquidado.Equals((double)0) && valorRevertido.Equals((double)0))
            return SituacaoDocumento.Aberto;

        double total = (valorLiquidado + (double)cancelado + valorRevertido);

        double valorComparacao1 = Arredondar(total, 8);
        double valorComparacao2 = Arredondar(total, 2);

        double v = (double)valorComparado;
        if (valorComparacao1.Equals(v) || valorComparacao2.Equals(v))
            return SituacaoDocumento.Liquidado;

        return SituacaoDocumento.LiquidadoParcial;
    }

    /// <summary>CALC-E4-04 — DocumentoTributo.CalcularValor (70-73): valor a partir do percentual.</summary>
    public static decimal ValorTributo(decimal baseCalculo, decimal percentual)
        => Dec(Arredondar((double)baseCalculo * ((double)percentual / 100), 2));

    /// <summary>
    /// CALC-E4-04 — DocumentoTributo.CalcularPercentual (61-65): percentual a partir do valor; com base 0
    /// o percentual não muda (<paramref name="percentualAtual"/>).
    /// </summary>
    public static decimal PercentualTributo(decimal baseCalculo, decimal valor, decimal percentualAtual)
    {
        double b = (double)baseCalculo;
        if (b != 0)
            return Dec(Arredondar(((double)valor / b) * 100, 2));

        return percentualAtual;
    }

    /// <summary>DocumentoTributo.Percentual (setter, 239-240): faixa válida do percentual (ValorForaFaixa).</summary>
    public static bool PercentualTributoNaFaixa(decimal percentual) => !(percentual < 0 || percentual > 100);

    /// <summary>
    /// CALC-E4-05 — Documento.RetornarRateioRegraOrigem (994): percentual da parcela no rateio. Sem
    /// arredondamento e dividindo pelo Valor BRUTO do documento (Q5).
    /// </summary>
    public static decimal PercentualRateioParcela(int quantidadeParcelas, decimal valorParcela, decimal valorDocumento)
    {
        double p = (quantidadeParcelas == 1 ? 100 : ((double)valorParcela / (double)valorDocumento) * 100);
        return Dec(p);
    }

    /// <summary>Item de rateio por classe usado na CALC-E4-06.</summary>
    public sealed record ItemRateioClasse(decimal Percentual, decimal Valor, bool NaturezaDevedora);

    /// <summary>
    /// CALC-E4-06 — Documento.GetValorDigitadoRateio (1011-1031), ramo com classes (sem classes o legado
    /// delega à base do rateio, RateioServiceBase).
    /// </summary>
    public static decimal ValorDigitadoRateioClasses(IEnumerable<ItemRateioClasse> classes, bool validarValor,
        PagarReceberTipo pagarReceber)
    {
        double total = 0;
        foreach (ItemRateioClasse ri in classes)
        {
            double valor = (double)ri.Percentual;
            if (validarValor)
                valor = (double)ri.Valor;

            if ((ri.NaturezaDevedora && pagarReceber != PagarReceberTipo.Pagar) ||
               (!ri.NaturezaDevedora && pagarReceber == PagarReceberTipo.Pagar))
                valor = valor * -1;

            total += valor;
        }

        return Dec(total);
    }

    /// <summary>CALC-E4-07 — Documento.RetornarValorRateio (934-943).</summary>
    public static decimal ValorRateio(bool cancelaDocumento, decimal valorRateioCancelado, TipoRateioItem tipo,
        decimal valor, decimal valorParcelado)
    {
        if (cancelaDocumento && valorRateioCancelado > 0)
            return valorRateioCancelado;

        if (tipo == TipoRateioItem.Classe)
            return valor;

        return valorParcelado;
    }

    /// <summary>Parcela gerada pela liquidação com cartão (CALC-E4-08).</summary>
    public sealed record ParcelaCartao(DateTime Vencimento, decimal Valor);

    /// <summary>
    /// CALC-E4-08 — Documento.Assimilar(ILiquidacaoEstornoFormaPagto) (2326-2352): valor ÷ N a 2 casas, a
    /// última absorve a diferença; o vencimento soma <paramref name="diaLancamento"/> de forma ACUMULADA a
    /// cada parcela (Q11) e, com <paramref name="diasUteis"/>, avança até um dia útil.
    /// </summary>
    public static IReadOnlyList<ParcelaCartao> ParcelasCartao(decimal valor, int numeroParcelas, DateTime dataMovimento,
        int diaLancamento, bool diasUteis, Func<DateTime, bool> ehDiaUtil)
    {
        double Valor = (double)valor;
        double valorParcela = Arredondar((Valor / numeroParcelas), 2);
        double valorSomado = 0;
        DateTime data = dataMovimento;

        var parcelas = new List<ParcelaCartao>(numeroParcelas);
        for (int nParc = 1; nParc <= numeroParcelas; nParc++)
        {
            data = data.AddDays(diaLancamento);

            if (diasUteis)
            {
                while (!ehDiaUtil(data))
                    data = data.AddDays(1);
            }

            if (nParc == numeroParcelas)
                valorParcela = Arredondar((Valor - valorSomado), 2);
            else
                valorSomado += valorParcela;

            parcelas.Add(new ParcelaCartao(data, Dec(valorParcela)));
        }

        return parcelas;
    }

    /// <summary>CALC-E4-08 — Documento.Assimilar (2362): taxa do cartão = percentual × 100.</summary>
    public static decimal TaxaCartao(decimal percentualTaxa) => Dec(((double)percentualTaxa * 100));

    /// <summary>Parcela marcada para o cancelamento (CALC-E4-09).</summary>
    public sealed record ParcelaCancelamento(decimal Valor, decimal Liquidado, decimal Cancelado, decimal Revertido);

    /// <summary>Resultado do cancelamento de uma parcela (CALC-E4-09).</summary>
    public sealed record ParcelaCancelada(decimal ValorCancelado, SituacaoDocumento Situacao, decimal ValorPendente);

    /// <summary>Resultado do cancelamento do documento (CALC-E4-09).</summary>
    public sealed record ResultadoCancelamento(IReadOnlyList<ParcelaCancelada> Parcelas, decimal TotalCancelado,
        decimal ValorCanceladoDocumento);

    /// <summary>
    /// CALC-E4-09 — Documento.PersistirCancelamentoDocumento (2606-2645), parte de cálculo: para cada parcela
    /// marcada, situação Cancelado (Liquidado se já tinha liquidação) e cancelado += pendente; total
    /// cancelado arredondado só se positivo; cancelado do documento += total.
    /// </summary>
    public static ResultadoCancelamento Cancelamento(IEnumerable<ParcelaCancelamento> parcelasMarcadas,
        decimal valorCanceladoDocumento)
    {
        double totalCancelado = 0;
        var canceladas = new List<ParcelaCancelada>();
        foreach (ParcelaCancelamento dp in parcelasMarcadas)
        {
            double pendente = PendenteDouble((double)dp.Valor, (double)dp.Liquidado, (double)dp.Cancelado, (double)dp.Revertido);

            SituacaoDocumento situacao = SituacaoDocumento.Cancelado;
            if (dp.Liquidado > 0)
                situacao = SituacaoDocumento.Liquidado;

            totalCancelado += pendente;
            canceladas.Add(new ParcelaCancelada(Dec(Arredondar(((double)dp.Cancelado + pendente), 2)), situacao, Dec(pendente)));
        }

        if (totalCancelado > 0)
            totalCancelado = Arredondar(totalCancelado, 2);

        return new ResultadoCancelamento(canceladas, Dec(totalCancelado),
            Dec(Arredondar(((double)valorCanceladoDocumento + totalCancelado), 2)));
    }

    /// <summary>
    /// CALC-E4-09 — Documento.PersistirCancelamentoDocumento (2647-2650): transição da situação do documento.
    /// <paramref name="valorPendente"/> é o ValorPendente que o DocumentoManutencao enxerga (DÚVIDA-E4-11:
    /// o legado lê o documento recarregado — o handler da E4-T07 decide qual valor passar).
    /// </summary>
    public static SituacaoDocumento SituacaoAposCancelamento(SituacaoDocumento situacaoAtual, decimal valorPendente)
    {
        if (situacaoAtual == SituacaoDocumento.Aberto)
            return (valorPendente == 0) ? SituacaoDocumento.Cancelado : SituacaoDocumento.Aberto;

        if (situacaoAtual == SituacaoDocumento.LiquidadoParcial)
            return (valorPendente == 0) ? SituacaoDocumento.Liquidado : SituacaoDocumento.LiquidadoParcial;

        return situacaoAtual;
    }

    /// <summary>
    /// CALC-E4-14 — DocumentoParcela.ValorOriginal (1356-1369): valor da parcela na proporção do valor
    /// bruto do documento (antes dos tributos).
    /// </summary>
    public static decimal ValorOriginalParcela(decimal valor, bool semDocumento, decimal documentoValor,
        decimal documentoValorParcelado)
    {
        if (semDocumento)
            return valor;

        double dValor = (double)documentoValor;
        double dValorParcelado = (double)documentoValorParcelado;
        if (dValorParcelado == 0 || dValor.Equals(dValorParcelado))
            return valor;

        double p = (double)valor / dValorParcelado;
        double v = dValor * p;
        return Dec(Arredondar(v, 2));
    }

    /// <summary>
    /// CALC-E4-15 — DocumentoParcela.SetValorConvertido (273-291): 0 sem documento ou com ValorParcelado 0
    /// (o <c>finally</c> do legado atribui 0 — Q19).
    /// </summary>
    public static decimal ValorConvertidoParcela(decimal valor, bool semDocumento, decimal documentoValorParcelado,
        decimal documentoValorConvertido)
    {
        double resultado = 0;

        double dValorParcelado = (double)documentoValorParcelado;
        if (semDocumento || dValorParcelado == 0)
            return Dec(resultado);

        double p = ((double)valor / dValorParcelado);
        double v = (double)documentoValorConvertido * p;

        resultado = Arredondar(v, 2);
        return Dec(resultado);
    }

    /// <summary>ParcelaBaseLista.TotalDigitado (270-279): soma dos valores a 8 casas.</summary>
    public static decimal TotalDigitado(IEnumerable<decimal> valores)
        => Dec(TotalDigitadoDouble(valores.Select(v => (double)v).ToList()));

    private static double TotalDigitadoDouble(IReadOnlyList<double> valores)
    {
        double total = 0;
        foreach (double pb in valores)
            total += pb;

        return Arredondar(total, 8);
    }

    /// <summary>
    /// ParcelaBase.ValidarValor (318-323): mesmo com a validação desligada (SetValor, 720-724) o legado
    /// recusa valor negativo com esta mensagem.
    /// </summary>
    public const string MensagemValorNegativo = "O valor da parcela deve ser maior que zero (0).";

    private static bool SetValor(IList<double> valores, int index, double valor)
    {
        if (valor < 0)
            return false;

        valores[index] = valor;
        return true;
    }

    private static void Devolver(IList<double> calculados, IList<decimal> valores)
    {
        for (int i = 0; i < valores.Count; i++)
            valores[i] = Dec(calculados[i]);
    }

    /// <summary>
    /// CALC-E4-17 — ParcelaBaseLista.ArredondarParcela (43-57): soma a diferença (8 casas) na última parcela
    /// se a condição arredonda na última, senão na primeira. Devolve false — sem alterar a lista — se a
    /// parcela ficaria negativa (o legado lança <see cref="MensagemValorNegativo"/>).
    /// </summary>
    public static bool ArredondarParcela(bool condicaoInformada, ParcelamentoArredondamento? arredondamento,
        decimal valorParcelado, IList<decimal> valores)
    {
        var calculados = valores.Select(v => (double)v).ToList();
        if (!ArredondarParcelaDouble(condicaoInformada, arredondamento, (double)valorParcelado, calculados))
            return false;

        Devolver(calculados, valores);
        return true;
    }

    private static bool ArredondarParcelaDouble(bool condicaoInformada, ParcelamentoArredondamento? arredondamento,
        double valorParcelado, IList<double> valores)
    {
        if (!condicaoInformada)
            return true;

        double totalParcela = TotalDigitadoDouble(valores.ToList());
        double diferenca = Arredondar((valorParcelado - totalParcela), 8);

        if (valores.Count == 0)
            return true;

        int index = (arredondamento == ParcelamentoArredondamento.Ultima) ? (valores.Count - 1) : 0;
        double valor = valores[index] + diferenca;
        return SetValor(valores, index, valor);
    }

    /// <summary>CALC-E4-18 — ParcelaBaseLista.Add (216): valor da parcela nova não persistida.</summary>
    public static decimal ValorParcelaNova(decimal valorParcelado, IEnumerable<decimal> valores)
        => Dec(Arredondar((double)valorParcelado - TotalDigitadoDouble(valores.Select(v => (double)v).ToList()), 2));

    /// <summary>Condição de pagamento vista pelo recálculo das parcelas (CALC-E4-19).</summary>
    public sealed record CondicaoRecalculo(bool AlteraParcelas, CondicaoPagtoTipo? Tipo, bool DivisaoPercentual,
        int QuantidadeParcela, IReadOnlyList<decimal> PercentuaisDivisao, ParcelamentoArredondamento? Arredondamento);

    /// <summary>
    /// CondicaoPagamento.GetValorParcelaTipoParcelada (MOD-02, 1634-1640): percentual do valor ou divisão
    /// pela quantidade de parcelas da condição.
    /// </summary>
    public static decimal ValorParcelaTipoParcelada(bool divisaoPercentual, int quantidadeParcela, decimal valorBase,
        decimal percentual)
        => Dec(ValorParcelaTipoParceladaDouble(divisaoPercentual, quantidadeParcela, (double)valorBase, (double)percentual));

    internal static double ValorParcelaTipoParceladaDouble(bool divisaoPercentual, int quantidadeParcela, double valorBase,
        double percentual)
    {
        if (divisaoPercentual)
            return ((valorBase * percentual) / 100);

        return (valorBase / quantidadeParcela);
    }

    /// <summary>Resultado do recálculo: <see cref="Recalculou"/> = retorno do legado; <see cref="ValorNegativo"/> = exceção.</summary>
    public sealed record ResultadoRecalculo(bool Recalculou, bool ValorNegativo);

    /// <summary>
    /// CALC-E4-19 — ParcelaBaseLista.RecalcularValorParcela (711-763): proporcional ao digitado; ou divisão
    /// igual (condição altera parcelas); ou o valor parcelado INTEIRO em cada parcela quando a condição não
    /// é parcelada (Q11 — o arredondamento seguinte deixa a última negativa e o legado lança); ou o valor
    /// da regra parcelada. Depois a CALC-E4-17. Com <see cref="ResultadoRecalculo.ValorNegativo"/> a lista
    /// não é alterada (o handler desfaz a operação, como a exceção do legado).
    /// </summary>
    public static ResultadoRecalculo RecalcularValorParcela(CondicaoRecalculo? condicao, decimal valorParcelado,
        IList<decimal> valores)
    {
        var pb = valores.Select(v => (double)v).ToList();
        var r = RecalcularDouble(condicao, (double)valorParcelado, pb);
        if (r.Recalculou)
            Devolver(pb, valores);
        return r;
    }

    private static ResultadoRecalculo RecalcularDouble(CondicaoRecalculo? cp, double valorParcelado, IList<double> valores)
    {
        if (valores.Count == 0 || cp is null)
            return new ResultadoRecalculo(false, false);

        if (valorParcelado <= 0)
            return new ResultadoRecalculo(false, false);

        double valorDigitado = TotalDigitadoDouble(valores.ToList());

        if (valorParcelado.Equals(valorDigitado))
            return new ResultadoRecalculo(false, false);

        double newValor;
        for (int i = 0; i < valores.Count; i++)
        {
            double pbValor = valores[i];

            if (valorDigitado > 0)
            {
                newValor = (valorParcelado * (pbValor / valorDigitado));
                newValor = Arredondar(newValor, 2);
                if (!SetValor(valores, i, newValor))
                    return new ResultadoRecalculo(false, true);
                continue;
            }

            if (cp.AlteraParcelas)
            {
                newValor = (valorParcelado / valores.Count);
                newValor = Arredondar(newValor, 2);
                if (!SetValor(valores, i, newValor))
                    return new ResultadoRecalculo(false, true);
                continue;
            }

            if (cp.Tipo != CondicaoPagtoTipo.Parcelada)
            {
                if (!SetValor(valores, i, valorParcelado))
                    return new ResultadoRecalculo(false, true);
                continue;
            }

            newValor = ValorParcelaTipoParceladaDouble(cp.DivisaoPercentual, cp.QuantidadeParcela, valorParcelado,
                (double)cp.PercentuaisDivisao[i]);
            newValor = Arredondar(newValor, 2);
            if (!SetValor(valores, i, newValor))
                return new ResultadoRecalculo(false, true);
        }

        if (!ArredondarParcelaDouble(true, cp.Arredondamento, valorParcelado, valores))
            return new ResultadoRecalculo(false, true);

        return new ResultadoRecalculo(true, false);
    }

    /// <summary>Valores da parcela e do documento depois do movimento (CALC-E4-21).</summary>
    public sealed record AtualizacaoTitulo(decimal ParcelaValorLiquidado, decimal ParcelaItemFinanceiro,
        decimal ParcelaItemFinanceiroConvertido, decimal DocumentoValorLiquidado);

    /// <summary>
    /// CALC-E4-21 — DocumentoMovto.AtualizarDocumentoParcela (114-157), parte de cálculo. Como no legado, o
    /// total SEM conversão vai para ItemFinanceiroConvertido e o total CONVERTIDO para ItemFinanceiro (Q5);
    /// <paramref name="valorCarregado"/> é 0 na inclusão (Q4). Estorno inverte os três valores.
    /// </summary>
    public static AtualizacaoTitulo AtualizarTitulo(decimal valor, decimal valorCarregado, TipoDocumentoMovimento tipo,
        IReadOnlyList<CalculadoraItemFinanceiro.ItemMovimento> itens, decimal parcelaValorLiquidado,
        decimal parcelaItemFinanceiro, decimal parcelaItemFinanceiroConvertido, decimal documentoValorLiquidado)
    {
        double v = ((double)valor - (double)valorCarregado);
        double totalItemFinanceiroConv = CalculadoraItemFinanceiro.TotalItemFinanceiroMovimentoDouble(itens, false);
        double totalItemFinanceiro = CalculadoraItemFinanceiro.TotalItemFinanceiroMovimentoDouble(itens, true);

        if (tipo == TipoDocumentoMovimento.Estorno)
        {
            v = -v;
            totalItemFinanceiro = -totalItemFinanceiro;
            totalItemFinanceiroConv = -totalItemFinanceiroConv;
        }

        return new AtualizacaoTitulo(
            Dec(Arredondar(((double)parcelaValorLiquidado + v), 2)),
            Dec(Arredondar(((double)parcelaItemFinanceiro + totalItemFinanceiro), 2)),
            Dec(Arredondar(((double)parcelaItemFinanceiroConvertido + totalItemFinanceiroConv), 2)),
            Dec(Arredondar(((double)documentoValorLiquidado + v), 2)));
    }

    /// <summary>Valores do movimento depois da conversão (CALC-E4-23).</summary>
    public sealed record ConversaoMovimento(decimal Valor, decimal ValorMovimento, decimal ValorConvertido,
        decimal ValorMovimentoConvertido, decimal VariacaoCambial);

    /// <summary>
    /// CALC-E4-23 — DocumentoMovto.AssimilarLiquidacao (676-705). Índices diferentes: Valor/ValorMovimento
    /// recebem o valor convertido do índice da liquidação para o do documento (IndiceConversor, CALC-E3-05 —
    /// chega pronto em <paramref name="valorConvertidoIndice"/>/<paramref name="totalConvertidoIndice"/>) e a
    /// variação cambial sai sem arredondamento.
    /// </summary>
    public static ConversaoMovimento ConverterLiquidacao(bool mesmoIndice, decimal valor, decimal total,
        decimal valorConvertidoIndice, decimal totalConvertidoIndice, decimal parcelaValor, decimal parcelaValorConvertido)
    {
        if (mesmoIndice)
            return new ConversaoMovimento(valor, total, valor, total, 0);

        return new ConversaoMovimento(valorConvertidoIndice, totalConvertidoIndice, valor, total,
            Variacao((double)valorConvertidoIndice, (double)valor, (double)parcelaValor, (double)parcelaValorConvertido));
    }

    /// <summary>
    /// CALC-E4-23 — DocumentoMovto.AssimilarDevolucao (754-783): igual à liquidação, mas o ValorMovimento é o
    /// próprio valor (o legado converte o mesmo valor duas vezes).
    /// </summary>
    public static ConversaoMovimento ConverterDevolucao(bool mesmoIndice, decimal valor, decimal valorConvertidoIndice,
        decimal parcelaValor, decimal parcelaValorConvertido)
    {
        if (mesmoIndice)
            return new ConversaoMovimento(valor, valor, valor, valor, 0);

        return new ConversaoMovimento(valorConvertidoIndice, valorConvertidoIndice, valor, valor,
            Variacao((double)valorConvertidoIndice, (double)valor, (double)parcelaValor, (double)parcelaValorConvertido));
    }

    private static decimal Variacao(double valorMovto, double valorConvertido, double parcelaValor, double parcelaConvertido)
    {
        double p = valorMovto / parcelaValor;
        p = parcelaConvertido * p;
        return Dec(valorConvertido - p);
    }

    /// <summary>
    /// CALC-E4-24 — DocumentoMovtoLista.AplicarContraPartidaRateioDocumentos (109-123): sem arredondamento.
    /// </summary>
    public static decimal ValorContraPartidaRateio(decimal documentoValorParcelado, decimal valorContraPartida,
        decimal liquidacaoValorTotal)
    {
        double dValorParcelado = (double)documentoValorParcelado;
        double contraPartida = (double)valorContraPartida;
        double valor = dValorParcelado;
        if (contraPartida > 0)
            valor = dValorParcelado * (contraPartida / (double)liquidacaoValorTotal);
        return Dec(valor);
    }

    /// <summary>CALC-E4-25 — DocumentoMovto.DiasAtraso (528-533): negativo se antecipado (TimeSpan.Days trunca).</summary>
    public static int DiasAtraso(DateTime dataMovimento, DateTime dataVencimentoParcela)
        => (dataMovimento - dataVencimentoParcela).Days;
}
