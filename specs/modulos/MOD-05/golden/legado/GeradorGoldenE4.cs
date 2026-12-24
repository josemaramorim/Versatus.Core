// Gerador dos golden values do épico E4 (tarefa E4-T06) a partir do CÓDIGO LEGADO.
//
// Compilar e executar com o compilador do .NET Framework 4 (mesmo runtime do legado, C# 5):
//   C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /out:GeradorGoldenE4.exe GeradorGoldenE4.cs
//   GeradorGoldenE4.exe <pasta de saída>
//
// Cada método "Legado*" é cópia LITERAL do corpo do método legado indicado (projeto_tag_1906,
// servidor/objeto de negócio/gestao.financeira), com a matemática em double como no original.
// Só o ACESSO A DADOS / objetos do framework foram trocados por parâmetros (valores da parcela,
// do documento, do item financeiro, lista de feriados, valor já convertido pelo IndiceConversor)
// — nenhuma fórmula foi alterada. Os CSV vão para tests/Versatus.GestaoFinanceira.Tests/E4/golden/
// com origem=legado.
//
// Fora deste gerador: CALC-E4-12 (contratos, fora do MOD-05) e CALC-E4-20 (vencimento padrão —
// fórmula da CondicaoPagamento do MOD-02, ainda não migrada).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

public static class GeradorGoldenE4
{
    const int Aberto = 83, Liquidado = 85, LiquidadoParcial = 221, Cancelado = 281;

    // ---- geral/Funcoes.cs:712-734 — Funcoes.Arredondar (cópia literal) -------------------
    static public double Arredondar(double d, int i)
    {
        if (d == 0)
            return d;

        string s = new String('0', i);
        s = String.Format("1{0}", s);
        int dec = Convert.ToInt32(s);

        bool numNegativo = (d < 0);

        if (numNegativo)
            d = Math.Abs(d);

        double valor = ((d * dec) + 0.5);
        decimal conv = Convert.ToDecimal(valor);

        double result = (double)((Math.Truncate(conv)) / dec);
        if (numNegativo)
            result *= (-1);

        return result;
    }

    // ---- acesso.global/Feriado.cs:426-432 — DiaUtil (igual ao GeradorGoldenE3) ---------------
    static bool LegadoDiaUtil(DateTime d, ICollection<string> feriadosDiaMes, ICollection<DateTime> feriadosData)
    {
        if (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday)
            return false;

        string diaMes = String.Format("{0:dd}", d) + "/" + String.Format("{0:MM}", d);
        bool eFeriado = feriadosDiaMes.Contains(diaMes) || feriadosData.Contains(d.Date);
        return !eFeriado;
    }

    // ---- documentotributolista.cs:74-85 (Total) + Documento.cs:1369-1374 (ValorParcelado) — CALC-E4-01
    static double LegadoValorParcelado(double valor, double[] tributos)
    {
        double total = 0;
        foreach (double dt in tributos)
            total += dt;

        return Arredondar((valor - total), 2);
    }

    // ---- Documento.cs:1829-1833 (ValorPendente) — CALC-E4-02 / DocumentoParcela.cs:1345-1349 — CALC-E4-13
    static double LegadoValorPendente(double valorBase, double liquidado, double cancelado, double revertido)
    {
        return Arredondar((valorBase - liquidado - cancelado - revertido), 2);
    }

    // ---- Documento.cs:2546-2567 (RetornarSituacaoDocumento) — CALC-E4-03 ---------------------
    // DocumentoParcela.cs:1606-1625 (RetornarSituacaoParcela) — CALC-E4-16: mesmo corpo, com
    // "valorComparado" = ValorParcelado do documento ou Valor da parcela.
    static int LegadoSituacao(int idSituacao, double valorComparado, double liquidado, double cancelado, double revertido)
    {
        if (idSituacao == Cancelado)
            return idSituacao;

        if (liquidado.Equals((double)0) && revertido.Equals((double)0))
            return Aberto;

        double total = (liquidado + cancelado + revertido);

        double valorComparacao1 = Arredondar(total, 8);
        double valorComparacao2 = Arredondar(total, 2);

        double v = valorComparado;
        if (valorComparacao1.Equals(v) || valorComparacao2.Equals(v))
            return Liquidado;

        return LiquidadoParcial;
    }

    // ---- documentotributo.cs:61-73 (CalcularPercentual/CalcularValor) + setters 228-268 — CALC-E4-04
    static string LegadoTributo(string modo, double baseCalculo, double informado, double percentualAnterior, double valorAnterior)
    {
        double percentual = percentualAnterior;
        double valor = valorAnterior;
        if (modo == "percentual")
        {
            if (informado < 0 || informado > 100)
                return "ERRO:ValorForaFaixa;";
            percentual = informado;
            valor = (double)Arredondar(baseCalculo * (percentual / 100), 2);       // CalcularValor
        }
        else
        {
            valor = informado;
            if (baseCalculo != 0)                                                     // CalcularPercentual
                percentual = (double)Arredondar((valor / baseCalculo) * 100, 2);
        }
        return Fmt(valor) + ";" + Fmt(percentual);
    }

    // ---- Documento.cs:994 (RetornarRateioRegraOrigem) — CALC-E4-05 ---------------------------
    static double LegadoPercentualRateioParcela(int count, double valorParcela, double valorDocumento)
    {
        double p = (count == 1 ? 100 : (valorParcela / valorDocumento) * 100);
        return p;
    }

    // ---- Documento.cs:1011-1031 (GetValorDigitadoRateio, ramo com classes) — CALC-E4-06 -------
    static double LegadoValorDigitadoRateio(bool validarValor, bool pagar, double[] percentuais, double[] valores, bool[] devedora)
    {
        double total = 0;
        for (int k = 0; k < percentuais.Length; k++)
        {
            double valor = percentuais[k];
            if (validarValor)
                valor = valores[k];

            if ((devedora[k] && !pagar) ||
               (!devedora[k] && pagar))
                valor = valor * -1;

            total += valor;
        }

        return total;
    }

    // ---- Documento.cs:934-943 (RetornarValorRateio) — CALC-E4-07 ----------------------------
    static double LegadoValorRateio(bool cancelaDocumento, double valorRateioCancelado, bool tipoClasse, double valor, double valorParcelado)
    {
        if (cancelaDocumento && valorRateioCancelado > 0)
            return valorRateioCancelado;

        if (tipoClasse)
            return valor;

        return valorParcelado;
    }

    // ---- Documento.cs:2326-2352 + 2361-2362 (Assimilar da liquidação com cartão) — CALC-E4-08 -
    static string LegadoParcelasCartao(double Valor, int numeroParcelas, DateTime dataMovimento, int diaLancamento,
        bool diasUteis, double percTaxa, ICollection<string> fDiaMes, ICollection<DateTime> fData)
    {
        double valorParcela = Arredondar((Valor / numeroParcelas), 2);
        double valorSomado = 0;
        DateTime data = dataMovimento;

        List<string> vencimentos = new List<string>();
        List<string> valores = new List<string>();
        for (int nParc = 1; nParc <= numeroParcelas; nParc++)
        {
            data = data.AddDays(diaLancamento);

            if (diasUteis)
            {
                while (!LegadoDiaUtil(data, fDiaMes, fData))
                    data = data.AddDays(1);
            }

            if (nParc == numeroParcelas)
                valorParcela = Arredondar((Valor - valorSomado), 2);
            else
                valorSomado += valorParcela;

            vencimentos.Add(data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            valores.Add(Fmt(valorParcela));
        }

        double taxa = (percTaxa * 100);
        return String.Join("|", vencimentos.ToArray()) + ";" + String.Join("|", valores.ToArray()) + ";" + Fmt(taxa);
    }

    // ---- Documento.cs:2606-2650 (PersistirCancelamentoDocumento, cálculo) — CALC-E4-09 -------
    // Parcelas: valor, liquidado, cancelado, revertido, marcada. "pendenteTransicao" é o ValorPendente
    // que o DocumentoManutencao enxerga na linha 2648/2650 (dm.ValorPendente = documento recarregado —
    // DÚVIDA-E4-11): chega como parâmetro.
    static string LegadoCancelamento(double[][] parcelas, bool[] marcadas, double docValorCancelado, int docSituacao, double pendenteTransicao)
    {
        double totalCancelado = 0;
        List<string> canc = new List<string>();
        List<string> sit = new List<string>();
        for (int i = 0; i < parcelas.Length; i++)
        {
            if (!marcadas[i])
                continue;

            double[] dp = parcelas[i];
            double pendente = Arredondar((dp[0] - dp[1] - dp[2] - dp[3]), 2);   // dp.ValorPendente

            int s = Cancelado;
            if (dp[1] > 0)
                s = Liquidado;

            totalCancelado += pendente;
            double valorCancelado = Arredondar((dp[2] + pendente), 2);
            canc.Add(Fmt(valorCancelado));
            sit.Add(s.ToString(CultureInfo.InvariantCulture));
        }

        if (totalCancelado > 0)
            totalCancelado = Arredondar(totalCancelado, 2);

        double docCancelado = Arredondar((docValorCancelado + totalCancelado), 2);

        int docSit = docSituacao;
        if (docSituacao == Aberto)
            docSit = (pendenteTransicao == 0) ? Cancelado : Aberto;
        else if (docSituacao == LiquidadoParcial)
            docSit = (pendenteTransicao == 0) ? Liquidado : LiquidadoParcial;

        return String.Join("|", canc.ToArray()) + ";" + String.Join("|", sit.ToArray()) + ";" + Fmt(totalCancelado)
            + ";" + Fmt(docCancelado) + ";" + docSit.ToString(CultureInfo.InvariantCulture);
    }

    // ---- DoctoItemFinanceiro.cs:75-85 (RetornarValorBaseItemFinanceiro) — CALC-E4-10 ---------
    // ValorParceladoOriginal (DocumentoParcela.cs:1379-1383) devolve o Valor da parcela.
    static string LegadoValorBaseItem(double valorBaseCalculo, double parcelaPendente, double parcelaValor,
        bool aplicacaoValorParcelado, bool somarOuSubtrair)
    {
        double valor = (valorBaseCalculo == 0 ? parcelaPendente : valorBaseCalculo);

        if (aplicacaoValorParcelado && somarOuSubtrair)
            valor = ((valor / parcelaValor) * 100);

        try
        {
            return Fmt(Arredondar(valor, 2));
        }
        catch (OverflowException)
        {
            return "ERRO:Overflow";
        }
    }

    // ---- DoctoItemFinanceiroLista.cs:101-135 (TotalItemFinanceiroDoctoParcela) — CALC-E4-11 --
    // "valoresItens" = retorno de dif.CalcularItem (CALC-E1-01..06, já com golden no E1);
    // "aplica" = dif.AplicarItemFinanceiro(vencimento).
    static string LegadoTotalItensParcela(DateTime vencimento, DateTime dataBase, double[] valoresItens, bool[] aplica)
    {
        double valor = 0;
        double acrescimo = 0;
        double desconto = 0;

        if (valoresItens.Length == 0)
            return Fmt(valor) + ";";

        int dias = 0;
        for (int k = 0; k < valoresItens.Length; k++)
        {
            if (!aplica[k])
                continue;

            dias = Math.Abs(((TimeSpan)(vencimento - dataBase)).Days);
            valor = valoresItens[k];

            if (valor < 0)
                desconto = desconto + Arredondar(valor, 2);
            else
                acrescimo = acrescimo + Arredondar(valor, 2);
        }

        valor = Arredondar(Math.Abs(acrescimo) - Math.Abs(desconto), 2);
        return Fmt(valor) + ";" + dias.ToString(CultureInfo.InvariantCulture);
    }

    // ---- DocumentoParcela.cs:1356-1369 (ValorOriginal) — CALC-E4-14 --------------------------
    static double LegadoValorOriginal(bool semDocumento, double dValor, double dValorParcelado, double Valor)
    {
        if (semDocumento)
            return Valor;

        if (dValorParcelado == 0 || dValor.Equals(dValorParcelado))
            return Valor;

        double p = Valor / dValorParcelado;
        double v = dValor * p;
        return Arredondar(v, 2);
    }

    // ---- DocumentoParcela.cs:273-291 (SetValorConvertido) — CALC-E4-15 ------------------------
    static double LegadoValorConvertido(bool semDocumento, double dValorParcelado, double dValorConvertido, double Valor)
    {
        double valor = 0;

        try
        {
            if (semDocumento || dValorParcelado == 0)
                return valor;

            double p = (Valor / dValorParcelado);
            double v = dValorConvertido * p;

            valor = Arredondar(v, 2);
        }
        finally
        {
            // this.valorConvertido = valor;
        }
        return valor;
    }

    // ---- ParcelaBaseLista.cs:270-279 (TotalDigitado) ----------------------------------------
    static double LegadoTotalDigitado(List<double> parcelas)
    {
        double total = 0;
        foreach (double pb in parcelas)
            total += pb;

        return Arredondar(total, 8);
    }

    // ---- ParcelaBase.cs:318-323 (ValidarValor, parte que roda com validar = false) + SetValor 720-724
    static void LegadoSetValor(List<double> parcelas, int index, double valor)
    {
        if (valor < 0)
            throw new InvalidOperationException("ERRO:ValorNegativo");
        parcelas[index] = valor;
    }

    // ---- ParcelaBaseLista.cs:43-57 (ArredondarParcela) — CALC-E4-17 ---------------------------
    static void LegadoArredondarParcela(bool cpNula, bool arredondaUltima, double valorParcelado, List<double> parcelas)
    {
        if (cpNula)
            return;

        double totalParcela = LegadoTotalDigitado(parcelas);
        double diferenca = Arredondar((valorParcelado - totalParcela), 8);

        if (parcelas.Count == 0)
            return;

        int index = arredondaUltima ? (parcelas.Count - 1) : 0;
        double valor = parcelas[index] + diferenca;
        LegadoSetValor(parcelas, index, valor);
    }

    // ---- ParcelaBaseLista.cs:216 (Add, parcela nova não persistida) — CALC-E4-18 -------------
    static double LegadoValorParcelaNova(double valorParcelado, List<double> parcelas)
    {
        double valor = Arredondar(valorParcelado - LegadoTotalDigitado(parcelas), 2);
        return valor;
    }

    // ---- CondicaoPagamento.cs:1634-1640 (GetValorParcelaTipoParcelada, MOD-02) ---------------
    static double LegadoValorParcelaTipoParcelada(bool divisaoPercentual, int quantidadeParcela, double valorBase, double percentual)
    {
        if (divisaoPercentual)
            return ((valorBase * percentual) / 100);

        return (valorBase / quantidadeParcela);
    }

    // ---- ParcelaBaseLista.cs:711-763 (RecalcularValorParcela) — CALC-E4-19 --------------------
    static bool LegadoRecalcular(bool cpNula, bool alteraParcelas, bool tipoParcelada, bool divisaoPercentual,
        int quantidadeParcela, double[] percentuaisDivisao, bool arredondaUltima, double valorParcelado, List<double> parcelas)
    {
        if (parcelas.Count == 0 || cpNula)
            return false;

        if (valorParcelado <= 0)
            return false;

        double valorDigitado = LegadoTotalDigitado(parcelas);

        if (valorParcelado.Equals(valorDigitado))
            return false;

        double newValor = 0;
        for (int i = 0; i < parcelas.Count; i++)
        {
            double pbValor = parcelas[i];

            if (valorDigitado > 0)
            {
                newValor = (valorParcelado * (pbValor / valorDigitado));
                newValor = Arredondar(newValor, 2);
                LegadoSetValor(parcelas, i, newValor);
                continue;
            }

            if (alteraParcelas)
            {
                newValor = (valorParcelado / parcelas.Count);
                newValor = Arredondar(newValor, 2);
                LegadoSetValor(parcelas, i, newValor);
                continue;
            }

            if (!tipoParcelada)
            {
                LegadoSetValor(parcelas, i, valorParcelado);
                continue;
            }

            newValor = LegadoValorParcelaTipoParcelada(divisaoPercentual, quantidadeParcela, valorParcelado, percentuaisDivisao[i]);
            newValor = Arredondar(newValor, 2);
            LegadoSetValor(parcelas, i, newValor);
        }

        LegadoArredondarParcela(false, arredondaUltima, valorParcelado, parcelas);
        return true;
    }

    // ---- DocumentoMovto.cs:178-205 (RetornarTotalItemFinanceiro) — CALC-E4-22 ---------------
    // itens: [0] ValorCalculado, [1] valor convertido pelo IndiceConversor, [2] Desconto (1/0),
    // [3] natureza credora (1/0), [4] AplicarComissao (1/0).
    static double LegadoTotalItemFinanceiroMovto(double[][] itens, bool converter)
    {
        if (itens.Length == 0)
            return 0;

        double desconto = 0;
        double acrescimo = 0;
        double valor = 0;

        foreach (double[] dmif in itens)
        {
            valor = dmif[0];

            if (converter)
                valor = dmif[1];

            if (dmif[2] == 1)
                desconto += valor;
            else
                acrescimo += valor;
        }

        return (acrescimo - desconto);
    }

    // ---- DoctoMovtoItemFinanceiroLista.cs:50-63 (Total) — CALC-E4-22 --------------------------
    static double LegadoListaTotal(double[][] itens)
    {
        double total = 0;
        foreach (double[] item in itens)
        {
            if (item[3] == 1)
                total += item[0];
            else
                total -= item[0];
        }

        return total;
    }

    // ---- DoctoMovtoItemFinanceiroLista.cs:89-111 (TotalItensFinanceirosComissao) — CALC-E4-22 -
    static double LegadoTotalComissao(double[][] itens)
    {
        double total = 0;
        foreach (double[] dmif in itens)
        {
            if (dmif[4] != 1)
                continue;

            if (dmif[2] == 1)
                total -= dmif[0];
            else
                total += dmif[0];
        }

        return Arredondar(total, 2);
    }

    // ---- DocumentoMovto.cs:114-157 (AtualizarDocumentoParcela, cálculo) — CALC-E4-21 ---------
    static string LegadoAtualizacaoTitulo(double Valor, double valorCarregado, bool estorno, double[][] itens,
        double pLiquidado, double pItemFinanceiro, double pItemFinanceiroConvertido, double dLiquidado)
    {
        double v = (Valor - valorCarregado);
        double totalItemFinanceiroConv = LegadoTotalItemFinanceiroMovto(itens, false);
        double totalItemFinanceiro = LegadoTotalItemFinanceiroMovto(itens, true);

        if (estorno)
        {
            v = -v;
            totalItemFinanceiro = -totalItemFinanceiro;
            totalItemFinanceiroConv = -totalItemFinanceiroConv;
        }

        double liq = Arredondar((pLiquidado + v), 2);
        double itf = Arredondar((pItemFinanceiro + totalItemFinanceiro), 2);
        double itfc = Arredondar((pItemFinanceiroConvertido + totalItemFinanceiroConv), 2);
        double dliq = Arredondar((dLiquidado + v), 2);

        return Fmt(liq) + ";" + Fmt(itf) + ";" + Fmt(itfc) + ";" + Fmt(dliq);
    }

    // ---- DocumentoMovto.cs:676-705 (AssimilarLiquidacao) / 754-783 (AssimilarDevolucao) — CALC-E4-23
    // "valorConv"/"totalConv" = ic.ValorConvertido (IndiceConversor, CALC-E3-05) do valor/total.
    // Na devolução o legado converte "valor" duas vezes (valorMovimento = conversão do mesmo valor).
    static string LegadoConversaoMovto(bool devolucao, bool mesmoIndice, double sdValor, double sdTotal,
        double valorConv, double totalConv, double parcelaValor, double parcelaConvertido)
    {
        double valor, valorMovimento, valorConvertido, valorMovimentoConvertido, variacaoCambial;
        if (mesmoIndice)
        {
            valor = sdValor;
            valorMovimento = devolucao ? sdValor : sdTotal;
            valorConvertido = valor;
            valorMovimentoConvertido = valorMovimento;
            variacaoCambial = 0;
        }
        else
        {
            valor = valorConv;
            valorMovimento = devolucao ? valorConv : totalConv;
            valorConvertido = sdValor;
            valorMovimentoConvertido = devolucao ? sdValor : sdTotal;

            double p = valor / parcelaValor;
            p = parcelaConvertido * p;
            variacaoCambial = valorConvertido - p;
        }
        return Fmt(valor) + ";" + Fmt(valorMovimento) + ";" + Fmt(valorConvertido) + ";" + Fmt(valorMovimentoConvertido)
            + ";" + Fmt(variacaoCambial);
    }

    // ---- DocumentoMovtoLista.cs:109-123 (AplicarContraPartidaRateioDocumentos) — CALC-E4-24 ---
    static double LegadoContraPartida(double dValorParcelado, double valorContraPartida, double liquidacaoValorTotal)
    {
        double valor = dValorParcelado;
        if (valorContraPartida > 0)
            valor = dValorParcelado * (valorContraPartida / liquidacaoValorTotal);
        return valor;
    }

    // ---- DocumentoMovto.cs:528-533 (DiasAtraso) — CALC-E4-25 ----------------------------------
    static int LegadoDiasAtraso(DateTime dataMovimento, DateTime dataVencimentoParcela)
    {
        return ((TimeSpan)(dataMovimento - dataVencimentoParcela)).Days;
    }

    // ---- saída ----------------------------------------------------------------------------------
    static string Fmt(double v)
    {
        // Convertido para decimal com 15 dígitos significativos, como o próprio legado faz ao gravar
        // numeric via Convert.ToDecimal (igual ao GeradorGoldenE3).
        return Convert.ToDecimal(v).ToString(CultureInfo.InvariantCulture);
    }

    static double D(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }

    static DateTime Dt(string s) { return DateTime.ParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture); }

    static double[] Lista(string s)
    {
        if (s == "")
            return new double[0];
        string[] p = s.Split('|');
        double[] r = new double[p.Length];
        for (int k = 0; k < p.Length; k++) r[k] = D(p[k]);
        return r;
    }

    static string FmtLista(List<double> l)
    {
        List<string> s = new List<string>();
        foreach (double d in l) s.Add(Fmt(d));
        return String.Join("|", s.ToArray());
    }

    static void Gravar(string pasta, string arquivo, StringBuilder sb)
    {
        File.WriteAllText(Path.Combine(pasta, arquivo), sb.ToString(), new UTF8Encoding(false));
        Console.WriteLine(arquivo);
    }

    public static void Main(string[] args)
    {
        string pasta = args.Length > 0 ? args[0] : ".";
        Directory.CreateDirectory(pasta);
        StringBuilder sb;

        // CALC-E4-01 — ValorParcelado
        string[][] c01 = {
            new[] {"sem_tributo", "1000", ""},
            new[] {"um_tributo", "1000", "150.5"},
            new[] {"tres_tributos_dizima", "100", "10.111|20.222|0.004"},
            new[] {"tributo_maior_que_valor", "100", "150"},
            new[] {"meio_centavo", "10.005", "0"},
            new[] {"soma_0_1_0_2", "1", "0.1|0.2"},
        };
        sb = new StringBuilder("caso;valor;tributos;esperado;origem\n");
        foreach (string[] c in c01)
            sb.AppendFormat("{0};{1};{2};{3};legado\n", c[0], c[1], c[2], Fmt(LegadoValorParcelado(D(c[1]), Lista(c[2]))));
        Gravar(pasta, "CALC-E4-01-valor-parcelado.csv", sb);

        // CALC-E4-02 (documento) / CALC-E4-13 (parcela) — ValorPendente (mesma fórmula)
        string[][] c02 = {
            new[] {"zerado", "100", "0", "0", "0"},
            new[] {"parcial", "100", "30", "10", "0"},
            new[] {"quitado_exato", "100", "60", "40", "0"},
            new[] {"residuo_0_005", "100", "99.995", "0", "0"},
            new[] {"soma_0_1_0_2", "0.3", "0.1", "0.2", "0"},
            new[] {"revertido", "250.75", "100.25", "0", "50.5"},
            new[] {"negativo", "100", "120", "0", "0"},
        };
        sb = new StringBuilder("caso;valor;liquidado;cancelado;revertido;esperado;origem\n");
        foreach (string[] c in c02)
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};legado\n", c[0], c[1], c[2], c[3], c[4],
                Fmt(LegadoValorPendente(D(c[1]), D(c[2]), D(c[3]), D(c[4]))));
        Gravar(pasta, "CALC-E4-02-13-valor-pendente.csv", sb);

        // CALC-E4-03 (documento) / CALC-E4-16 (parcela) — situação
        string[][] c03 = {
            // caso, situação atual, valor comparado, liquidado, cancelado, revertido
            new[] {"cancelado_mantido", "281", "100", "100", "0", "0"},
            new[] {"so_cancelado_aberto", "83", "100", "0", "100", "0"},
            new[] {"nada_aberto", "221", "100", "0", "0", "0"},
            new[] {"liquidado_exato", "83", "100", "100", "0", "0"},
            new[] {"liquidado_com_cancelado", "83", "100", "60", "40", "0"},
            new[] {"igual_a_8_casas", "83", "0.3", "0.1", "0.2", "0"},
            new[] {"igual_so_a_2_casas", "83", "100", "99.996", "0", "0"},
            new[] {"menor_parcial", "83", "100", "99.99", "0", "0"},
            new[] {"maior_parcial", "83", "100", "100.01", "0", "0"},
            new[] {"revertido_liquida", "221", "100", "0", "50", "50"},
        };
        sb = new StringBuilder("caso;situacao;valorComparado;liquidado;cancelado;revertido;esperado;origem\n");
        foreach (string[] c in c03)
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};{6};legado\n", c[0], c[1], c[2], c[3], c[4], c[5],
                LegadoSituacao(int.Parse(c[1]), D(c[2]), D(c[3]), D(c[4]), D(c[5])));
        Gravar(pasta, "CALC-E4-03-16-situacao.csv", sb);

        // CALC-E4-04 — tributo (percentual → valor; valor → percentual)
        string[][] c04 = {
            // caso, modo, base, informado, percentual anterior, valor anterior
            new[] {"percentual_para_valor", "percentual", "1000", "1.5", "0", "0"},
            new[] {"percentual_8_casas", "percentual", "1234.56", "4.65123456", "0", "0"},
            new[] {"percentual_meio_centavo", "percentual", "100.5", "1", "0", "0"},
            new[] {"percentual_fora_faixa", "percentual", "1000", "100.01", "0", "0"},
            new[] {"percentual_negativo", "percentual", "1000", "-1", "0", "0"},
            new[] {"valor_para_percentual", "valor", "1000", "15", "0", "0"},
            new[] {"valor_percentual_dizima", "valor", "300", "10", "0", "0"},
            new[] {"valor_base_zero_mantem", "valor", "0", "15", "3.5", "0"},
            new[] {"percentual_base_zero", "percentual", "0", "3.5", "0", "10"},
        };
        sb = new StringBuilder("caso;modo;base;informado;percentualAnterior;valorAnterior;valor;percentual;origem\n");
        foreach (string[] c in c04)
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};{6};legado\n", c[0], c[1], c[2], c[3], c[4], c[5],
                LegadoTributo(c[1], D(c[2]), D(c[3]), D(c[4]), D(c[5])));
        Gravar(pasta, "CALC-E4-04-tributo.csv", sb);

        // CALC-E4-05 — percentual da parcela no rateio (sem arredondamento)
        string[][] c05 = {
            new[] {"uma_parcela", "1", "100", "100"},
            new[] {"uma_parcela_valor_diferente", "1", "40", "100"},
            new[] {"tres_dizima", "3", "33.33", "100"},
            new[] {"tres_ultima", "3", "33.34", "100"},
            new[] {"com_tributo_retido", "2", "45", "100"},
            new[] {"centavos", "3", "0.01", "0.03"},
        };
        sb = new StringBuilder("caso;quantidade;valorParcela;valorDocumento;esperado;origem\n");
        foreach (string[] c in c05)
            sb.AppendFormat("{0};{1};{2};{3};{4};legado\n", c[0], c[1], c[2], c[3],
                Fmt(LegadoPercentualRateioParcela(int.Parse(c[1]), D(c[2]), D(c[3]))));
        Gravar(pasta, "CALC-E4-05-percentual-rateio.csv", sb);

        // CALC-E4-06 — valor digitado do rateio por classe
        string[][] c06 = {
            // caso, validarValor, pagar, percentuais, valores, devedora(1/0)
            new[] {"pagar_devedora_percentual", "false", "true", "60|40", "600|400", "1|1"},
            new[] {"pagar_credora_percentual", "false", "true", "60|40", "600|400", "0|0"},
            new[] {"receber_credora_valor", "true", "false", "60|40", "600.10|399.90", "0|0"},
            new[] {"receber_misto_valor", "true", "false", "60|40", "600.10|399.90", "1|0"},
            new[] {"pagar_misto_dizima", "false", "true", "33.333|33.333|33.334", "0|0|0", "1|0|1"},
        };
        sb = new StringBuilder("caso;validarValor;pagar;percentuais;valores;devedora;esperado;origem\n");
        foreach (string[] c in c06)
        {
            double[] dev = Lista(c[5]);
            bool[] devB = new bool[dev.Length];
            for (int k = 0; k < dev.Length; k++) devB[k] = dev[k] == 1;
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};{6};legado\n", c[0], c[1], c[2], c[3], c[4], c[5],
                Fmt(LegadoValorDigitadoRateio(c[1] == "true", c[2] == "true", Lista(c[3]), Lista(c[4]), devB)));
        }
        Gravar(pasta, "CALC-E4-06-valor-digitado-rateio.csv", sb);

        // CALC-E4-07 — valor do rateio
        string[][] c07 = {
            // caso, cancela, valorRateioCancelado, classe, valor, valorParcelado
            new[] {"cancelamento", "true", "35.5", "false", "100", "90"},
            new[] {"cancelamento_sem_valor", "true", "0", "false", "100", "90"},
            new[] {"cancelamento_classe", "true", "35.5", "true", "100", "90"},
            new[] {"classe", "false", "35.5", "true", "100", "90"},
            new[] {"demais", "false", "0", "false", "100", "90"},
        };
        sb = new StringBuilder("caso;cancela;valorRateioCancelado;classe;valor;valorParcelado;esperado;origem\n");
        foreach (string[] c in c07)
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};{6};legado\n", c[0], c[1], c[2], c[3], c[4], c[5],
                Fmt(LegadoValorRateio(c[1] == "true", D(c[2]), c[3] == "true", D(c[4]), D(c[5]))));
        Gravar(pasta, "CALC-E4-07-valor-rateio.csv", sb);

        // CALC-E4-08 — parcelas do cartão. Feriados = os mesmos do GeradorGoldenE3 (GLOFERIADO do dev).
        List<string> fDiaMes = new List<string> { "01/01", "21/04", "01/05", "07/09", "12/10", "02/11", "15/11", "25/12" };
        List<DateTime> fData = new List<DateTime> { new DateTime(2026, 2, 17) };
        string[][] c08 = {
            // caso, valor, N, data movimento, dia lançamento, dias úteis, % taxa
            new[] {"uma_parcela", "100", "1", "2026-09-01", "30", "false", "0.025"},
            new[] {"tres_dizima", "100", "3", "2026-09-01", "30", "false", "0.0299"},
            new[] {"doze", "1000", "12", "2026-01-05", "30", "false", "0"},
            new[] {"dias_uteis_fim_de_semana", "100", "3", "2026-09-01", "25", "true", "0"},
            new[] {"dias_uteis_feriado", "50", "2", "2026-12-20", "5", "true", "0"},
            new[] {"centavos", "0.10", "3", "2026-09-01", "1", "false", "0"},
        };
        sb = new StringBuilder("caso;valor;parcelas;dataMovimento;diaLancamento;diasUteis;percentualTaxa;vencimentos;valores;taxa;origem\n");
        foreach (string[] c in c08)
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};{6};{7};legado\n", c[0], c[1], c[2], c[3], c[4], c[5], c[6],
                LegadoParcelasCartao(D(c[1]), int.Parse(c[2]), Dt(c[3]), int.Parse(c[4]), c[5] == "true", D(c[6]), fDiaMes, fData));
        Gravar(pasta, "CALC-E4-08-parcelas-cartao.csv", sb);

        // CALC-E4-09 — cancelamento. Parcelas "valor:liquidado:cancelado:revertido:marcada", separadas por "|".
        string[][] c09 = {
            // caso, parcelas, docCancelado, docSituacao, pendenteTransicao
            new[] {"todas_abertas", "50:0:0:0:1|50:0:0:0:1", "0", "83", "0"},
            new[] {"so_uma", "50:0:0:0:1|50:0:0:0:0", "0", "83", "50"},
            new[] {"liquidacao_parcial", "100:40:0:0:1", "0", "221", "0"},
            new[] {"liquidacao_parcial_resta", "100:40:0:0:1|100:0:0:0:0", "0", "221", "100"},
            new[] {"dizima", "33.33:0:0:0:1|33.33:0:0:0:1|33.34:0:0:0:1", "0", "83", "0"},
            new[] {"ja_cancelado_antes", "60:0:10:0:1", "10", "83", "0"},
            new[] {"liquidado_mantem", "100:0:0:0:1", "0", "85", "0"},
            new[] {"nenhuma_marcada", "50:0:0:0:0", "0", "83", "50"},
        };
        sb = new StringBuilder("caso;parcelas;docCancelado;docSituacao;pendenteTransicao;canceladoParcelas;situacaoParcelas;totalCancelado;docCanceladoNovo;docSituacaoNova;origem\n");
        foreach (string[] c in c09)
        {
            string[] ps = c[1].Split('|');
            double[][] parc = new double[ps.Length][];
            bool[] marc = new bool[ps.Length];
            for (int k = 0; k < ps.Length; k++)
            {
                string[] f = ps[k].Split(':');
                parc[k] = new[] { D(f[0]), D(f[1]), D(f[2]), D(f[3]) };
                marc[k] = f[4] == "1";
            }
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};legado\n", c[0], c[1], c[2], c[3], c[4],
                LegadoCancelamento(parc, marc, D(c[2]), int.Parse(c[3]), D(c[4])));
        }
        Gravar(pasta, "CALC-E4-09-cancelamento.csv", sb);

        // CALC-E4-10 — base do item financeiro
        string[][] c10 = {
            // caso, base informada, pendente da parcela, valor da parcela, aplicação ValorParcelado, Somar/Subtrair
            new[] {"base_zero_usa_pendente", "0", "80.555", "100", "false", "false"},
            new[] {"base_informada", "150.125", "80", "100", "false", "false"},
            new[] {"valor_parcelado_somar", "0", "50", "200", "true", "true"},
            new[] {"valor_parcelado_dizima", "100", "0", "300", "true", "true"},
            new[] {"valor_parcelado_outro_calculo", "100", "0", "300", "true", "false"},
            new[] {"outra_aplicacao_somar", "100", "0", "300", "false", "true"},
            new[] {"parcela_valor_zero", "100", "0", "0", "true", "true"},
        };
        sb = new StringBuilder("caso;valorBase;pendente;valorParcela;aplicacaoValorParcelado;somarOuSubtrair;esperado;origem\n");
        foreach (string[] c in c10)
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};{6};legado\n", c[0], c[1], c[2], c[3], c[4], c[5],
                LegadoValorBaseItem(D(c[1]), D(c[2]), D(c[3]), c[4] == "true", c[5] == "true"));
        Gravar(pasta, "CALC-E4-10-base-item.csv", sb);

        // CALC-E4-11 — total de itens da parcela. Itens "valor:aplica" separados por "|".
        string[][] c11 = {
            // caso, vencimento, data base, itens
            new[] {"so_acrescimo", "2026-09-10", "2026-09-20", "10.555:1|5.004:1"},
            new[] {"so_desconto", "2026-09-10", "2026-09-05", "-10.555:1|-5.004:1"},
            new[] {"ambos", "2026-09-10", "2026-09-20", "10.555:1|-5.004:1"},
            new[] {"desconto_maior", "2026-09-10", "2026-09-20", "1:1|-5:1"},
            new[] {"item_nao_aplica", "2026-09-10", "2026-09-20", "10:0|3:1"},
            new[] {"data_base_antes", "2026-09-10", "2026-08-01", "2:1"},
            new[] {"sem_itens", "2026-09-10", "2026-09-20", ""},
        };
        sb = new StringBuilder("caso;vencimento;dataBase;itens;esperado;dias;origem\n");
        foreach (string[] c in c11)
        {
            List<double> vals = new List<double>();
            List<bool> apl = new List<bool>();
            if (c[3] != "")
                foreach (string it in c[3].Split('|'))
                {
                    string[] f = it.Split(':');
                    vals.Add(D(f[0]));
                    apl.Add(f[1] == "1");
                }
            sb.AppendFormat("{0};{1};{2};{3};{4};legado\n", c[0], c[1], c[2], c[3],
                LegadoTotalItensParcela(Dt(c[1]), Dt(c[2]), vals.ToArray(), apl.ToArray()));
        }
        Gravar(pasta, "CALC-E4-11-total-itens-parcela.csv", sb);

        // CALC-E4-14 — valor original da parcela
        string[][] c14 = {
            // caso, sem documento, d.Valor, d.ValorParcelado, Valor
            new[] {"sem_documento", "true", "0", "0", "33.33"},
            new[] {"sem_tributo", "false", "100", "100", "33.33"},
            new[] {"com_tributo", "false", "100", "90", "30"},
            new[] {"com_tributo_dizima", "false", "100", "85", "28.33"},
            new[] {"parcelado_zero", "false", "100", "0", "30"},
        };
        sb = new StringBuilder("caso;semDocumento;documentoValor;documentoParcelado;valor;esperado;origem\n");
        foreach (string[] c in c14)
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};legado\n", c[0], c[1], c[2], c[3], c[4],
                Fmt(LegadoValorOriginal(c[1] == "true", D(c[2]), D(c[3]), D(c[4]))));
        Gravar(pasta, "CALC-E4-14-valor-original.csv", sb);

        // CALC-E4-15 — valor convertido da parcela
        string[][] c15 = {
            // caso, sem documento, d.ValorParcelado, d.ValorConvertido, Valor
            new[] {"indice_padrao", "false", "100", "100", "33.33"},
            new[] {"cotacao_4_casas", "false", "100", "523.4567", "33.33"},
            new[] {"parcelado_zero", "false", "0", "100", "33.33"},
            new[] {"sem_documento", "true", "100", "100", "33.33"},
            new[] {"meio_centavo", "false", "2", "0.01", "1"},
        };
        sb = new StringBuilder("caso;semDocumento;documentoParcelado;documentoConvertido;valor;esperado;origem\n");
        foreach (string[] c in c15)
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};legado\n", c[0], c[1], c[2], c[3], c[4],
                Fmt(LegadoValorConvertido(c[1] == "true", D(c[2]), D(c[3]), D(c[4]))));
        Gravar(pasta, "CALC-E4-15-valor-convertido.csv", sb);

        // CALC-E4-17 — arredondamento das parcelas
        string[][] c17 = {
            // caso, cp nula, última, parcelado, parcelas
            new[] {"100_3_ultima", "false", "true", "100", "33.33|33.33|33.33"},
            new[] {"100_3_primeira", "false", "false", "100", "33.33|33.33|33.33"},
            new[] {"diferenca_negativa", "false", "true", "100", "33.34|33.34|33.34"},
            new[] {"sete_dizima", "false", "true", "100", "14.29|14.29|14.29|14.29|14.29|14.29|14.29"},
            new[] {"cp_nula", "true", "true", "100", "33.33|33.33|33.33"},
            new[] {"sem_parcelas", "false", "true", "100", ""},
            new[] {"fica_negativa", "false", "true", "10", "8|5"},
        };
        sb = new StringBuilder("caso;cpNula;ultima;valorParcelado;parcelas;esperado;origem\n");
        foreach (string[] c in c17)
        {
            List<double> l = new List<double>(Lista(c[4]));
            string r;
            try { LegadoArredondarParcela(c[1] == "true", c[2] == "true", D(c[3]), l); r = FmtLista(l); }
            catch (InvalidOperationException e) { r = e.Message; }
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};legado\n", c[0], c[1], c[2], c[3], c[4], r);
        }
        Gravar(pasta, "CALC-E4-17-arredondar-parcelas.csv", sb);

        // CALC-E4-18 — valor da parcela nova
        string[][] c18 = {
            new[] {"resto_positivo", "100", "33.33|33.33"},
            new[] {"resto_zero", "100", "50|50"},
            new[] {"resto_negativo", "100", "60|50"},
            new[] {"primeira", "100", ""},
            new[] {"dizima", "100", "33.333|33.333"},
        };
        sb = new StringBuilder("caso;valorParcelado;parcelas;esperado;origem\n");
        foreach (string[] c in c18)
            sb.AppendFormat("{0};{1};{2};{3};legado\n", c[0], c[1], c[2],
                Fmt(LegadoValorParcelaNova(D(c[1]), new List<double>(Lista(c[2])))));
        Gravar(pasta, "CALC-E4-18-parcela-nova.csv", sb);

        // CALC-E4-19 — recálculo das parcelas
        string[][] c19 = {
            // caso, cp nula, altera parcelas, parcelada, divisão %, qtd parcela, % divisão, última, parcelado, parcelas
            new[] {"proporcional", "false", "false", "true", "true", "3", "", "true", "120", "33.33|33.33|33.34"},
            new[] {"proporcional_desigual", "false", "false", "true", "true", "3", "", "true", "100", "10|20|30"},
            new[] {"divisao_igual", "false", "true", "true", "true", "3", "", "true", "100", "0|0|0"},
            new[] {"divisao_igual_primeira", "false", "true", "true", "true", "3", "", "false", "100", "0|0|0"},
            new[] {"nao_parcelada", "false", "false", "false", "true", "3", "", "true", "100", "0|0|0"},
            new[] {"parcelada_percentual", "false", "false", "true", "true", "3", "50|30|20", "true", "99.99", "0|0|0"},
            new[] {"parcelada_quantidade", "false", "false", "true", "false", "3", "0|0|0", "true", "100", "0|0|0"},
            new[] {"igual_nao_recalcula", "false", "false", "true", "true", "2", "", "true", "100", "50|50"},
            new[] {"parcelado_zero", "false", "false", "true", "true", "2", "", "true", "0", "50|50"},
            new[] {"cp_nula", "true", "false", "true", "true", "2", "", "true", "100", "10|10"},
        };
        sb = new StringBuilder("caso;cpNula;alteraParcelas;parcelada;divisaoPercentual;quantidadeParcela;percentuaisDivisao;ultima;valorParcelado;parcelas;recalculou;esperado;origem\n");
        foreach (string[] c in c19)
        {
            List<double> l = new List<double>(Lista(c[9]));
            string r;
            try
            {
                bool ok = LegadoRecalcular(c[1] == "true", c[2] == "true", c[3] == "true", c[4] == "true", int.Parse(c[5]),
                    Lista(c[6]), c[7] == "true", D(c[8]), l);
                r = (ok ? "true" : "false") + ";" + FmtLista(l);
            }
            catch (InvalidOperationException e) { r = "erro;" + e.Message; }
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};{6};{7};{8};{9};{10};legado\n", c[0], c[1], c[2], c[3], c[4], c[5], c[6], c[7], c[8], c[9], r);
        }
        Gravar(pasta, "CALC-E4-19-recalcular-parcelas.csv", sb);

        // CALC-E4-21 / 22 — itens "valorCalculado:valorConvertido:desconto:credora:comissao" separados por "|".
        string[][] c22 = {
            new[] {"so_acrescimo", "10.5:21:0:1:1|4.25:8.5:0:1:0"},
            new[] {"so_desconto", "10.5:21:1:0:1|4.25:8.5:1:0:1"},
            new[] {"credor_marcado_desconto", "10.5:21:1:1:1|4.25:8.5:0:0:0"},
            new[] {"comissao_negativa", "3.333:6.666:1:0:1|1.111:2.222:0:1:1"},
            new[] {"sem_itens", ""},
        };
        sb = new StringBuilder("caso;itens;totalSemConversao;totalConvertido;listaTotal;totalComissao;origem\n");
        Dictionary<string, double[][]> itensPorCaso = new Dictionary<string, double[][]>();
        foreach (string[] c in c22)
        {
            double[][] itens = Itens(c[1]);
            itensPorCaso[c[0]] = itens;
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};legado\n", c[0], c[1],
                Fmt(LegadoTotalItemFinanceiroMovto(itens, false)), Fmt(LegadoTotalItemFinanceiroMovto(itens, true)),
                Fmt(LegadoListaTotal(itens)), Fmt(LegadoTotalComissao(itens)));
        }
        Gravar(pasta, "CALC-E4-22-totais-itens-movto.csv", sb);

        string[][] c21 = {
            // caso, valor, valorCarregado, estorno, itens, p.liquidado, p.itemFin, p.itemFinConv, d.liquidado
            new[] {"liquidacao_parcial", "40", "0", "false", "", "0", "0", "0", "0"},
            new[] {"liquidacao_total", "60", "0", "false", "", "40", "0", "0", "40"},
            new[] {"liquidacao_acumula", "60", "0", "false", "", "100", "0", "0", "100"},
            new[] {"estorno_real", "60", "0", "true", "", "100", "0", "0", "100"},
            new[] {"itens_desconto_acrescimo", "50.005", "0", "false", "10.5:21:0:1:1|4.25:8.5:1:0:0", "0", "1", "2", "10"},
            new[] {"estorno_com_itens", "50", "0", "true", "10.5:21:0:1:1|4.25:8.5:1:0:0", "50", "6.25", "12.5", "50"},
        };
        sb = new StringBuilder("caso;valor;valorCarregado;estorno;itens;parcelaLiquidado;parcelaItemFinanceiro;parcelaItemFinanceiroConvertido;documentoLiquidado;novoParcelaLiquidado;novoItemFinanceiro;novoItemFinanceiroConvertido;novoDocumentoLiquidado;origem\n");
        foreach (string[] c in c21)
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};{6};{7};{8};{9};legado\n", c[0], c[1], c[2], c[3], c[4], c[5], c[6], c[7], c[8],
                LegadoAtualizacaoTitulo(D(c[1]), D(c[2]), c[3] == "true", Itens(c[4]), D(c[5]), D(c[6]), D(c[7]), D(c[8])));
        Gravar(pasta, "CALC-E4-21-atualizacao-titulo.csv", sb);

        // CALC-E4-23 — conversão e variação cambial do movimento
        string[][] c23 = {
            // caso, devolução, mesmo índice, valor, total, valor convertido, total convertido, parcela valor, parcela convertido
            new[] {"mesmo_indice", "false", "true", "100", "105", "0", "0", "100", "100"},
            new[] {"indice_diferente_variacao_positiva", "false", "false", "100", "105", "20", "21", "50", "180"},
            new[] {"indice_diferente_variacao_negativa", "false", "false", "100", "105", "20", "21", "50", "300"},
            new[] {"indice_diferente_dizima", "false", "false", "100", "100", "33.333333", "33.333333", "100", "333.33"},
            new[] {"devolucao_mesmo_indice", "true", "true", "100", "105", "0", "0", "100", "100"},
            new[] {"devolucao_indice_diferente", "true", "false", "100", "105", "20", "21", "50", "180"},
        };
        sb = new StringBuilder("caso;devolucao;mesmoIndice;valor;total;valorConvertidoIndice;totalConvertidoIndice;parcelaValor;parcelaConvertido;novoValor;valorMovimento;valorConvertido;valorMovimentoConvertido;variacaoCambial;origem\n");
        foreach (string[] c in c23)
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};{6};{7};{8};{9};legado\n", c[0], c[1], c[2], c[3], c[4], c[5], c[6], c[7], c[8],
                LegadoConversaoMovto(c[1] == "true", c[2] == "true", D(c[3]), D(c[4]), D(c[5]), D(c[6]), D(c[7]), D(c[8])));
        Gravar(pasta, "CALC-E4-23-conversao-movto.csv", sb);

        // CALC-E4-24 — contra-partida de rateio
        string[][] c24 = {
            new[] {"sem_contrapartida", "100", "0", "500"},
            new[] {"contrapartida_parcial", "100", "150", "500"},
            new[] {"contrapartida_dizima", "100", "100", "300"},
        };
        sb = new StringBuilder("caso;valorParcelado;contraPartida;totalLiquidacao;esperado;origem\n");
        foreach (string[] c in c24)
            sb.AppendFormat("{0};{1};{2};{3};{4};legado\n", c[0], c[1], c[2], c[3], Fmt(LegadoContraPartida(D(c[1]), D(c[2]), D(c[3]))));
        Gravar(pasta, "CALC-E4-24-contrapartida.csv", sb);

        // CALC-E4-25 — dias de atraso
        string[][] c25 = {
            new[] {"antecipado", "2026-09-05", "2026-09-10"},
            new[] {"no_dia", "2026-09-10", "2026-09-10"},
            new[] {"atrasado", "2026-09-20", "2026-09-10"},
            new[] {"virada_de_ano", "2027-01-05", "2026-12-28"},
        };
        sb = new StringBuilder("caso;dataMovimento;vencimento;esperado;origem\n");
        foreach (string[] c in c25)
            sb.AppendFormat("{0};{1};{2};{3};legado\n", c[0], c[1], c[2], LegadoDiasAtraso(Dt(c[1]), Dt(c[2])));
        Gravar(pasta, "CALC-E4-25-dias-atraso.csv", sb);
    }

    static double[][] Itens(string s)
    {
        if (s == "")
            return new double[0][];
        string[] p = s.Split('|');
        double[][] r = new double[p.Length][];
        for (int k = 0; k < p.Length; k++)
        {
            string[] f = p[k].Split(':');
            r[k] = new[] { D(f[0]), D(f[1]), D(f[2]), D(f[3]), D(f[4]) };
        }
        return r;
    }
}
