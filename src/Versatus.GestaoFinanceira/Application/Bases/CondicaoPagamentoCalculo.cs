using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Application.Bases;

// Origem: acesso.global/CondicaoPagamento.cs (MOD-02) — GerarParcela:1593-1599, GerarParceladas:448-490,
// CalcularVencimentoParcela:495-549, GetDiaUtil:554-582, RetornarVencimentoUtil:416-430,
// GerarFaixaSemanal:698-710, RetornarVencimentoFaixa:715-734, RetornarVencimentoSemanal:739-753,
// RetornarDiaSemana:758-794, GetValorParcelaTipoParcelada:1634-1640, RetornarNovoVencimentoParcela:1604-1607
// + acesso.global/CondicaoPagtoRegraParceladaLista.cs (GetNumeroDiasParcela:245-253)
// + gestao.financeira/ParcelaBaseLista.cs (RetornarDataVecto:843-860) + geral/Funcoes.cs (RetornarDataValida:1304-1344).
// Cobre (E4-T07a0): CALC-E4-20 (vencimento padrão da parcela) e CALC-E4-26 (parcelas geradas pela condição)
// — golden em tests/.../E4/golden/CALC-E4-20-*.csv e CALC-E4-26-*.csv, gerados executando o legado.
//
// Transcrição SEM refatorar (Regra 5). A geração é do MOD-02, migrada aqui por decisão do usuário (2026-12-24):
// o GestaoFinanceira lê a condição pelo adapter só-leitura e não altera o AcessoGlobal. Conta em double, como
// as demais fórmulas do E4 (decisão de 2026-12-23, ver ArredondamentoFinanceiro); a saída é decimal com
// Convert.ToDecimal, como o legado grava.
//
// Comportamentos do legado mantidos de propósito:
//  - dia fixo maior que o mês (ex.: 31 em fevereiro) na 1ª parcela → ArgumentOutOfRangeException (new DateTime);
//  - divisão por quantidade com QuantidadeParcela 0 → OverflowException (Convert.ToDecimal do infinito);
//  - tipo de vencimento nulo/0 se comporta como "antecipa dia útil" (só Normal e ProrrogaDiaUtil são testados);
//  - condição de tipo nulo cai na regra semanal; sem regras parceladas a geração devolve null;
//  - os valores das parcelas não são arredondados aqui (só a diferença vai para a 1ª/última) — o arredondamento
//    é do ArredondarParcela da lista (CALC-E4-17).
// Divergência deliberada: condição semanal sem dia da semana faz o laço do legado nunca terminar; aqui lança
// InvalidOperationException (DÚVIDA-E4-12).
public static class CondicaoPagamentoCalculo
{
    public const string MsgSemanalSemDia = "A condição de pagamento semanal não tem o dia da semana informado.";

    /// <summary>
    /// CondicaoPagamento.GerarParcela(valorBase, dataBase) — CALC-E4-26. Devolve null quando a condição
    /// parcelada não tem regras, como o legado.
    /// </summary>
    /// <param name="ehFeriado">AcessoGlobalFactory.VerificarDataFeriado — só o feriado, sem o fim de semana.</param>
    public static IReadOnlyList<ParcelaCondicao>? GerarParcela(CondicaoGeracao condicao, decimal valorBase, DateTime dataBase,
        Func<DateTime, bool> ehFeriado)
    {
        ArgumentNullException.ThrowIfNull(condicao);
        ArgumentNullException.ThrowIfNull(ehFeriado);

        var parcelas = condicao.Tipo == CondicaoPagtoTipo.Parcelada
            ? GerarParceladas(condicao, (double)valorBase, dataBase, ehFeriado)
            : GerarFaixaSemanal(condicao, (double)valorBase, dataBase, ehFeriado);

        return parcelas?.Select(p => new ParcelaCondicao(p.Vencimento, Convert.ToDecimal(p.Valor))).ToList();
    }

    /// <summary>
    /// ParcelaBaseLista.RetornarDataVecto(index, dataVecto) — CALC-E4-20: vencimento padrão da parcela da
    /// posição <paramref name="index"/>. <paramref name="vencimentos"/> são os vencimentos da lista
    /// (this[i].DataVencimento); só as posições anteriores a <paramref name="index"/> são lidas.
    /// </summary>
    public static DateTime RetornarDataVecto(CondicaoGeracao? cp, int index, DateTime dataVecto, DateTime dataEmissao,
        IReadOnlyList<DateTime> vencimentos, Func<DateTime, bool> ehFeriado)
    {
        ArgumentNullException.ThrowIfNull(vencimentos);
        ArgumentNullException.ThrowIfNull(ehFeriado);

        if (cp == null)
            return dataVecto;

        if (dataVecto != DateTime.MinValue)
            return dataVecto;

        DateTime dataBase = (index == 0) ? dataEmissao : vencimentos[index - 1];
        DateTime primeiroVecto = (index == 0) ? DateTime.MinValue : vencimentos[0];
        int numDias = cp.DiasParcelamento;
        if (cp.TipoParcelamento == ParcelamentoTipo.DiasEntreParcela)
            numDias = GetNumeroDiasParcela(cp, index);

        dataVecto = RetornarNovoVencimentoParcela(cp, index, numDias, !cp.UsarMesComercial, dataBase, primeiroVecto, ehFeriado);
        return dataVecto;
    }

    /// <summary>CondicaoPagamento.RetornarNovoVencimentoParcela:1604-1607.</summary>
    public static DateTime RetornarNovoVencimentoParcela(CondicaoGeracao cp, int index, int numDias, bool diasCorrido,
        DateTime dataBase, DateTime primeiroVencimento, Func<DateTime, bool> ehFeriado)
        => CalcularVencimentoParcela(cp, index, numDias, diasCorrido, dataBase, primeiroVencimento, ehFeriado);

    /// <summary>Funcoes.RetornarDataValida:1304-1344.</summary>
    public static DateTime RetornarDataValida(int dia, int mes, int ano, bool avancarMesAno, bool avancarDia)
    {
        if (ano < 0)
            ano = 1;

        if (mes < 0)
            mes = 1;

        if (mes > 12)
        {
            if (avancarMesAno)
            {
                mes = 1;
                ano++;
            }
            else
                mes = 12;
        }

        if (dia < 0)
            dia = 1;

        if (dia > DateTime.DaysInMonth(ano, mes))
        {
            if (avancarDia)
            {
                dia = 1;
                if (mes == 12)
                {
                    mes = 1;
                    ano++;
                }
                else
                    mes++;
            }
            else
                dia = DateTime.DaysInMonth(ano, mes);
        }

        return new DateTime(ano, mes, dia);
    }

    // ---- CondicaoPagamento.cs — métodos privados de geração ------------------------------------------

    private sealed class CondicaoPagtoParcela
    {
        public double Valor;
        public DateTime Vencimento;
    }

    /// <summary>GerarParceladas:448-490.</summary>
    private static CondicaoPagtoParcela[]? GerarParceladas(CondicaoGeracao c, double valorBase, DateTime dataBase, Func<DateTime, bool> ehFeriado)
    {
        if (c.Parceladas == null)
            return null;

        int count = c.Parceladas.Count;
        if (count == 0)
            return null;

        double total = 0;
        DateTime dBase = dataBase;
        DateTime dFirst = DateTime.MinValue;
        var cpp = new CondicaoPagtoParcela[c.Parceladas.Count];
        for (int i = 0; i < count; i++)
        {
            var cp = c.Parceladas[i];

            if (i > 0)
            {
                //Data base = data vencimento parc. anterior
                dBase = cpp[i - 1].Vencimento;

                if (i == 1)
                    dFirst = cpp[0].Vencimento;
            }

            cpp[i] = new CondicaoPagtoParcela();
            cpp[i].Valor = CalculoDocumentoFinanceiro.ValorParcelaTipoParceladaDouble(
                c.TipoDivisao == DivisaoParcelamentoTipo.Percentual, c.QuantidadeParcela, valorBase, (double)cp.PercentualDivisao);
            cpp[i].Vencimento = CalcularVencimentoParcela(c, i, cp.NumeroDias, !c.UsarMesComercial, dBase, dFirst, ehFeriado);

            total += cpp[i].Valor;
        }

        total = ArredondamentoFinanceiro.Arredondar(total, 2);
        double dif = ArredondamentoFinanceiro.Arredondar((valorBase - total), 2);
        if (dif == 0)
            return cpp;

        int index = (count == 1 || c.Arredondamento == ParcelamentoArredondamento.Primeira) ? 0 : (count - 1);
        cpp[index].Valor += dif;

        return cpp;
    }

    /// <summary>CalcularVencimentoParcela:495-549.</summary>
    private static DateTime CalcularVencimentoParcela(CondicaoGeracao c, int index, int numeroDias, bool diasCorrido, DateTime dataBase,
        DateTime primeiroVencimento, Func<DateTime, bool> ehFeriado)
    {
        if (c.Tipo == CondicaoPagtoTipo.FaixaDias)
            return RetornarVencimentoFaixa(c, dataBase, ehFeriado);

        if (c.Tipo == CondicaoPagtoTipo.Semanal)
            return RetornarVencimentoSemanal(c, dataBase, ehFeriado);

        if (c.TipoParcelamento == ParcelamentoTipo.DiasEntreParcela)
        {
            DateTime d = DateTime.MinValue;
            if (index == 0 || diasCorrido)
            {
                d = dataBase.AddDays(numeroDias);
                if (numeroDias == 0)
                    return d;
            }
            else
                d = RetornarDataValida(primeiroVencimento.Day, dataBase.Month + 1, dataBase.Year, true, false);

            return RetornarVencimentoUtil(c, d, ehFeriado);
        }

        int dia = (c.TipoParcelamento == ParcelamentoTipo.DiasUteis) ? GetDiaUtil(c.DiasParcelamento, dataBase, ehFeriado) : c.DiasParcelamento;

        if (index == 0)
        {
            //Montar a data de vencimento
            DateTime dataVecto = new DateTime(dataBase.Year, dataBase.Month, dia);

            //Calcular data limite
            DateTime dataLimite = dataBase.AddDays(c.DiasMinimoProximoMes);

            //Caso data limite > data vencimento, incrementar 1 mês
            if (dataLimite > dataVecto)
            {
                DateTime d = dataVecto.AddMonths(1);
                if (c.TipoParcelamento == ParcelamentoTipo.DiaFixo)
                    return d;

                dia = GetDiaUtil(c.DiasParcelamento, d, ehFeriado);
                return RetornarDataValida(dia, d.Month, d.Year, true, false);
            }

            return dataVecto;
        }

        if (c.TipoParcelamento == ParcelamentoTipo.DiaFixo)
            return dataBase.AddMonths(1);

        dataBase = dataBase.AddMonths(1);
        dia = GetDiaUtil(c.DiasParcelamento, dataBase, ehFeriado);

        return RetornarDataValida(dia, dataBase.Month, dataBase.Year, true, false);
    }

    /// <summary>GetDiaUtil:554-582.</summary>
    private static int GetDiaUtil(int dia, DateTime dataBase, Func<DateTime, bool> ehFeriado)
    {
        //Observa o campo diafixomes, pois p o tipo = dias uteis está se utilizando deste campo
        DateTime diaUtil = new DateTime(dataBase.Year, dataBase.Month, 1);

        int i = 0;

        while (i < dia)
        {
            // Incremenar apartir do 2o contole
            if (i > 0)
                diaUtil = diaUtil.AddDays(1);

            // Verifica se é sabado/domingo/ferido, caso sim entao pula um dia e volta p loop
            if (diaUtil.DayOfWeek == DayOfWeek.Saturday || diaUtil.DayOfWeek == DayOfWeek.Sunday || ehFeriado(diaUtil))
            {
                if (i == 0)
                    diaUtil = diaUtil.AddDays(1);

                continue;
            }

            // Como é dia normal entao incrementa um no controlado do loop e continua
            i++;
        }

        return diaUtil.Day;
    }

    /// <summary>RetornarVencimentoUtil:416-430.</summary>
    private static DateTime RetornarVencimentoUtil(CondicaoGeracao c, DateTime vencimento, Func<DateTime, bool> ehFeriado)
    {
        if (vencimento == DateTime.MinValue || c.TipoVencimento == VencimentoTipo.Normal)
            return vencimento;

        int numDias = 0;
        while (vencimento.DayOfWeek == DayOfWeek.Saturday || vencimento.DayOfWeek == DayOfWeek.Sunday || ehFeriado(vencimento))
        {
            numDias = (c.TipoVencimento == VencimentoTipo.ProrrogaDiaUtil) ? 1 : -1;
            vencimento = vencimento.AddDays(numDias);
        }

        return vencimento;
    }

    /// <summary>GerarFaixaSemanal:698-710.</summary>
    private static CondicaoPagtoParcela[] GerarFaixaSemanal(CondicaoGeracao c, double valorBase, DateTime vectoBase, Func<DateTime, bool> ehFeriado)
    {
        var cpp = new CondicaoPagtoParcela[1];
        cpp[0] = new CondicaoPagtoParcela();
        cpp[0].Valor = valorBase;

        if (c.Tipo == CondicaoPagtoTipo.FaixaDias)
            cpp[0].Vencimento = RetornarVencimentoFaixa(c, vectoBase, ehFeriado);
        else
            cpp[0].Vencimento = RetornarVencimentoSemanal(c, vectoBase, ehFeriado);

        return cpp;
    }

    /// <summary>RetornarVencimentoFaixa:715-734.</summary>
    private static DateTime RetornarVencimentoFaixa(CondicaoGeracao c, DateTime dataBase, Func<DateTime, bool> ehFeriado)
    {
        foreach (var cf in c.Faixas)
        {
            //Verifica se a data informada está em alguma faixa
            if (dataBase.Day >= cf.DiaInicial && dataBase.Day <= cf.DiaFinal)
            {
                //Caso o dia de vencimento esteja dentro do mês corrente, senão considera o dia para o mês seguinte
                if (cf.NumeroDias < dataBase.Day)
                    dataBase = dataBase.AddMonths(1);

                dataBase = RetornarDataValida(cf.NumeroDias, dataBase.Month, dataBase.Year, true, true);
                break;
            }
        }

        dataBase = RetornarVencimentoUtil(c, dataBase, ehFeriado);

        return dataBase;
    }

    /// <summary>
    /// RetornarVencimentoSemanal:739-753. Sem dia da semana o laço do legado nunca termina: aqui lança
    /// (DÚVIDA-E4-12).
    /// </summary>
    private static DateTime RetornarVencimentoSemanal(CondicaoGeracao c, DateTime dataBase, Func<DateTime, bool> ehFeriado)
    {
        if (c.DiaSemana is not (>= DiaSemana.Domingo and <= DiaSemana.Sabado))
            throw new InvalidOperationException(MsgSemanalSemDia);

        dataBase = dataBase.AddDays(7);
        DiaSemana ds = RetornarDiaSemana(dataBase);

        while (ds != c.DiaSemana)
        {
            dataBase = dataBase.AddDays(1);
            ds = RetornarDiaSemana(dataBase);
        }

        dataBase = RetornarVencimentoUtil(c, dataBase, ehFeriado);

        return dataBase;
    }

    /// <summary>RetornarDiaSemana:758-794.</summary>
    private static DiaSemana RetornarDiaSemana(DateTime data) => data.DayOfWeek switch
    {
        DayOfWeek.Sunday => DiaSemana.Domingo,
        DayOfWeek.Monday => DiaSemana.Segunda,
        DayOfWeek.Tuesday => DiaSemana.Terca,
        DayOfWeek.Wednesday => DiaSemana.Quarta,
        DayOfWeek.Thursday => DiaSemana.Quinta,
        DayOfWeek.Friday => DiaSemana.Sexta,
        DayOfWeek.Saturday => DiaSemana.Sabado,
        _ => 0,
    };

    /// <summary>CondicaoPagtoRegraParceladaLista.GetNumeroDiasParcela:245-253.</summary>
    private static int GetNumeroDiasParcela(CondicaoGeracao cp, int index)
    {
        int count = cp.Parceladas.Count;
        if (index >= count)
            return cp.DiasParcelamento;

        return cp.Parceladas[index].NumeroDias;
    }
}

/// <summary>
/// Condição de pagamento (GLOCONDICAOPAGAMENTO + GLOCONDICAOPAGTOREGRA) no que a geração das parcelas lê.
/// Colunas anuláveis do banco: inteiro nulo = 0 e enumerado nulo = null, como o Gentle do legado carrega.
/// </summary>
/// <param name="Parceladas">Regras da condição parcelada; vazia nos outros tipos (RetornarParceladaLista:338-343).</param>
/// <param name="Faixas">Regras da condição por faixa de dias; vazia nos outros tipos (RetornarFaixaLista:348-353).</param>
public sealed record CondicaoGeracao(
    int IdCondicaoPagamento,
    CondicaoPagtoTipo? Tipo,
    VencimentoTipo? TipoVencimento,
    ParcelamentoTipo? TipoParcelamento,
    DivisaoParcelamentoTipo? TipoDivisao,
    int DiasParcelamento,
    int QuantidadeParcela,
    int DiasMinimoProximoMes,
    bool UsarMesComercial,
    ParcelamentoArredondamento? Arredondamento,
    DiaSemana? DiaSemana,
    IReadOnlyList<RegraGeracao> Parceladas,
    IReadOnlyList<RegraFaixa> Faixas);

/// <summary>CondicaoPagtoRegraParcelada: NUMERODIAS e PERCENTUALDIVISAO.</summary>
public sealed record RegraGeracao(int NumeroDias, decimal PercentualDivisao);

/// <summary>CondicaoPagtoRegraFaixa: DIAINICIAL, DIAFINAL e NUMERODIAS (dia do vencimento).</summary>
public sealed record RegraFaixa(int DiaInicial, int DiaFinal, int NumeroDias);

/// <summary>CondicaoPagtoParcela gerada: vencimento e valor (não arredondado).</summary>
public sealed record ParcelaCondicao(DateTime Vencimento, decimal Valor);
