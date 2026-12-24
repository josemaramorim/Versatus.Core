// Gerador dos golden values da geração de parcelas pela condição de pagamento (tarefa E4-T07a0)
// a partir do CÓDIGO LEGADO.
//
// Compilar e executar com o compilador do .NET Framework 4 (mesmo runtime do legado, C# 5):
//   C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /out:GeradorGoldenE4Condicao.exe GeradorGoldenE4Condicao.cs
//   GeradorGoldenE4Condicao.exe <pasta de saída>
//
// Cada método "Legado*" é cópia LITERAL do corpo do método legado indicado (projeto_tag_1906):
//   servidor/objeto de negócio/acesso.global/CondicaoPagamento.cs — GerarParcela:1593-1599,
//     GerarParceladas:448-490, CalcularVencimentoParcela:495-549, GetDiaUtil:554-582,
//     RetornarVencimentoUtil:416-430, GerarFaixaSemanal:698-710, RetornarVencimentoFaixa:715-734,
//     RetornarVencimentoSemanal:739-753, RetornarDiaSemana:758-794, GetValorParcelaTipoParcelada:1634-1640,
//     RetornarNovoVencimentoParcela:1604-1607;
//   servidor/objeto de negócio/acesso.global/CondicaoPagtoRegraParceladaLista.cs — GetNumeroDiasParcela:245-253;
//   servidor/objeto de negócio/gestao.financeira/ParcelaBaseLista.cs — RetornarDataVecto:843-860;
//   geral/Funcoes.cs — RetornarDataValida:1304-1344, Arredondar:712-734.
// Só o ACESSO A DADOS foi trocado por parâmetros (campos da condição, regras parceladas e de faixa,
// feriados, vencimentos anteriores da lista) — nenhuma fórmula foi alterada. Os CSV vão para
// tests/Versatus.GestaoFinanceira.Tests/E4/golden/ com origem=legado.
//
// Feriados = os mesmos do GeradorGoldenE3/E4 (GLOFERIADO do dev). VerificarDataFeriado não olha o fim de
// semana: o legado testa sábado/domingo à parte.
//
// Não gerado: condição semanal sem dia da semana — o laço do legado (RetornarVencimentoSemanal:744) nunca
// termina (DÚVIDA-E4-12).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

public static class GeradorGoldenE4Condicao
{
    // Valores dos enumerados do legado (geral/tipoenumerado.cs).
    const int Parcelada = 36, FaixaDias = 37, Semanal = 38;
    const int Normal = 59, AntecipaDiaUtil = 60, ProrrogaDiaUtil = 61;
    const int DiaFixo = 119, DiasEntreParcela = 120, DiasUteis = 693;
    const int Percentual = 603, Quantidade = 604;
    const int Primeira = 46, Ultima = 47;
    const int Domingo = 164, Segunda = 165, Terca = 166, Quarta = 167, Quinta = 168, Sexta = 169, Sabado = 170;

    static readonly List<string> FeriadosDiaMes = new List<string> { "01/01", "21/04", "01/05", "07/09", "12/10", "02/11", "15/11", "25/12" };
    static readonly List<DateTime> FeriadosData = new List<DateTime> { new DateTime(2026, 2, 17) };

    // ---- Estado da condição (os campos que o legado lê de this) --------------------------------------
    sealed class Condicao
    {
        public int IdTipoCondicaoPagto, IdTipoVencimento, IdParcelamentoTipo, TipoDivisaoParcelamento;
        public int DiasParcelamento, QuantidadeParcela, diasMinimoProximoMes, IdParcelaArredondamento, idDiaSemana;
        public bool UsarMesComercial;
        public List<int[]> Parceladas;   // {NumeroDias}; o PercentualDivisao fica em PercentuaisDivisao
        public List<double> PercentuaisDivisao;
        public List<int[]> Faixas;       // {DiaInicial, DiaFinal, NumeroDias}
        public int idTipoVencimento { get { return IdTipoVencimento; } }
        public int DiasMinimoProximoMes { get { return diasMinimoProximoMes; } }
    }

    sealed class CondicaoPagtoParcela
    {
        public double Valor;
        public DateTime Vencimento;
    }

    static bool VerificarDataFeriado(DateTime d)
    {
        string diaMes = String.Format("{0:dd}", d) + "/" + String.Format("{0:MM}", d);
        return FeriadosDiaMes.Contains(diaMes) || FeriadosData.Contains(d.Date);
    }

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

    // ---- geral/Funcoes.cs:1304-1344 — RetornarDataValida ---------------------------------
    static public DateTime RetornarDataValida(int dia, int mes, int ano, bool avancarMesAno, bool avancarDia)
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

    // ---- CondicaoPagamento.cs:1593-1599 — GerarParcela ------------------------------------
    static CondicaoPagtoParcela[] LegadoGerarParcela(Condicao c, double valorBase, DateTime dataBase)
    {
        if (c.IdTipoCondicaoPagto == Parcelada)
            return LegadoGerarParceladas(c, valorBase, dataBase);

        return LegadoGerarFaixaSemanal(c, valorBase, dataBase);
    }

    // ---- CondicaoPagamento.cs:448-490 — GerarParceladas -----------------------------------
    static CondicaoPagtoParcela[] LegadoGerarParceladas(Condicao c, double valorBase, DateTime dataBase)
    {
        if (c.Parceladas == null)
            return null;

        int count = c.Parceladas.Count;
        if (count == 0)
            return null;

        double total = 0;
        DateTime dBase = dataBase;
        DateTime dFirst = DateTime.MinValue;
        CondicaoPagtoParcela[] cpp = new CondicaoPagtoParcela[c.Parceladas.Count];
        for (int i = 0; i < count; i++)
        {
            int cpNumeroDias = c.Parceladas[i][0];
            double cpPercentualDivisao = c.PercentuaisDivisao[i];

            if (i > 0)
            {
                //Data base = data vencimento parc. anterior
                dBase = cpp[i - 1].Vencimento;

                if (i == 1)
                    dFirst = cpp[0].Vencimento;
            }

            cpp[i] = new CondicaoPagtoParcela();
            cpp[i].Valor = LegadoGetValorParcelaTipoParcelada(c, valorBase, cpPercentualDivisao);
            cpp[i].Vencimento = LegadoCalcularVencimentoParcela(c, i, cpNumeroDias, !c.UsarMesComercial, dBase, dFirst);

            total += cpp[i].Valor;
        }

        total = Arredondar(total, 2);
        double dif = Arredondar((valorBase - total), 2);
        if (dif == 0)
            return cpp;

        int index = (count == 1 || c.IdParcelaArredondamento == Primeira) ? 0 : (count - 1);
        cpp[index].Valor += dif;

        return cpp;
    }

    // ---- CondicaoPagamento.cs:495-549 — CalcularVencimentoParcela -------------------------
    static DateTime LegadoCalcularVencimentoParcela(Condicao c, int index, int numeroDias, bool diasCorrido, DateTime dataBase, DateTime primeiroVencimento)
    {
        if (c.IdTipoCondicaoPagto == FaixaDias)
            return LegadoRetornarVencimentoFaixa(c, dataBase);

        if (c.IdTipoCondicaoPagto == Semanal)
            return LegadoRetornarVencimentoSemanal(c, dataBase);

        if (c.IdParcelamentoTipo == DiasEntreParcela)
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

            return LegadoRetornarVencimentoUtil(c, d);
        }

        int dia = (c.IdParcelamentoTipo == DiasUteis) ? LegadoGetDiaUtil(c.DiasParcelamento, dataBase) : c.DiasParcelamento;

        if (index == 0)
        {
            //Montar a data de vencimento
            DateTime dataVecto = new DateTime(dataBase.Year, dataBase.Month, dia);

            //Calcular data limite
            DateTime dataLimite = dataBase.AddDays(c.diasMinimoProximoMes);

            //Caso data limite > data vencimento, incrementar 1 mês
            if (dataLimite > dataVecto)
            {
                DateTime d = dataVecto.AddMonths(1);
                if (c.IdParcelamentoTipo == DiaFixo)
                    return d;

                dia = LegadoGetDiaUtil(c.DiasParcelamento, d);
                return RetornarDataValida(dia, d.Month, d.Year, true, false);
            }

            return dataVecto;
        }

        if (c.IdParcelamentoTipo == DiaFixo)
            return dataBase.AddMonths(1);

        dataBase = dataBase.AddMonths(1);
        dia = LegadoGetDiaUtil(c.DiasParcelamento, dataBase);

        return RetornarDataValida(dia, dataBase.Month, dataBase.Year, true, false);
    }

    // ---- CondicaoPagamento.cs:554-582 — GetDiaUtil ----------------------------------------
    static int LegadoGetDiaUtil(int dia, DateTime dataBase)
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
            if (diaUtil.DayOfWeek == DayOfWeek.Saturday || diaUtil.DayOfWeek == DayOfWeek.Sunday ||
                VerificarDataFeriado(diaUtil))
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

    // ---- CondicaoPagamento.cs:416-430 — RetornarVencimentoUtil ----------------------------
    static DateTime LegadoRetornarVencimentoUtil(Condicao c, DateTime vencimento)
    {
        if (vencimento == DateTime.MinValue || c.IdTipoVencimento == Normal)
            return vencimento;

        int numDias = 0;
        while (vencimento.DayOfWeek == DayOfWeek.Saturday || vencimento.DayOfWeek == DayOfWeek.Sunday ||
               VerificarDataFeriado(vencimento))
        {
            numDias = (c.idTipoVencimento == ProrrogaDiaUtil) ? 1 : -1;
            vencimento = vencimento.AddDays(numDias);
        }

        return vencimento;
    }

    // ---- CondicaoPagamento.cs:698-710 — GerarFaixaSemanal ---------------------------------
    static CondicaoPagtoParcela[] LegadoGerarFaixaSemanal(Condicao c, double valorBase, DateTime vectoBase)
    {
        CondicaoPagtoParcela[] cpp = new CondicaoPagtoParcela[1];
        cpp[0] = new CondicaoPagtoParcela();
        cpp[0].Valor = valorBase;

        if (c.IdTipoCondicaoPagto == FaixaDias)
            cpp[0].Vencimento = LegadoRetornarVencimentoFaixa(c, vectoBase);
        else
            cpp[0].Vencimento = LegadoRetornarVencimentoSemanal(c, vectoBase);

        return cpp;
    }

    // ---- CondicaoPagamento.cs:715-734 — RetornarVencimentoFaixa ---------------------------
    static DateTime LegadoRetornarVencimentoFaixa(Condicao c, DateTime dataBase)
    {
        foreach (int[] cf in c.Faixas)
        {
            int cfDiaInicial = cf[0], cfDiaFinal = cf[1], cfNumeroDias = cf[2];

            //Verifica se a data informada está em alguma faixa
            if (dataBase.Day >= cfDiaInicial && dataBase.Day <= cfDiaFinal)
            {
                //Caso o dia de vencimento esteja dentro do mês corrente, senão considera o dia para o mês seguinte
                if (cfNumeroDias < dataBase.Day)
                    dataBase = dataBase.AddMonths(1);

                dataBase = RetornarDataValida(cfNumeroDias, dataBase.Month, dataBase.Year, true, true);
                break;
            }
        }

        dataBase = LegadoRetornarVencimentoUtil(c, dataBase);

        return dataBase;
    }

    // ---- CondicaoPagamento.cs:739-753 — RetornarVencimentoSemanal -------------------------
    static DateTime LegadoRetornarVencimentoSemanal(Condicao c, DateTime dataBase)
    {
        dataBase = dataBase.AddDays(7);
        int ds = LegadoRetornarDiaSemana(dataBase);

        while (ds != c.idDiaSemana)
        {
            dataBase = dataBase.AddDays(1);
            ds = LegadoRetornarDiaSemana(dataBase);
        }

        dataBase = LegadoRetornarVencimentoUtil(c, dataBase);

        return dataBase;
    }

    // ---- CondicaoPagamento.cs:758-794 — RetornarDiaSemana ---------------------------------
    static int LegadoRetornarDiaSemana(DateTime data)
    {
        int ds = 0;

        switch (data.DayOfWeek)
        {
            case DayOfWeek.Sunday:
                ds = Domingo;
                break;

            case DayOfWeek.Monday:
                ds = Segunda;
                break;

            case DayOfWeek.Tuesday:
                ds = Terca;
                break;

            case DayOfWeek.Wednesday:
                ds = Quarta;
                break;

            case DayOfWeek.Thursday:
                ds = Quinta;
                break;

            case DayOfWeek.Friday:
                ds = Sexta;
                break;

            case DayOfWeek.Saturday:
                ds = Sabado;
                break;
        }

        return ds;
    }

    // ---- CondicaoPagamento.cs:1634-1640 — GetValorParcelaTipoParcelada --------------------
    static double LegadoGetValorParcelaTipoParcelada(Condicao c, double valorBase, double percentual)
    {
        if (c.TipoDivisaoParcelamento == Percentual)
            return ((valorBase * percentual) / 100);

        return (valorBase / c.QuantidadeParcela);
    }

    // ---- CondicaoPagtoRegraParceladaLista.cs:245-253 — GetNumeroDiasParcela ---------------
    static int LegadoGetNumeroDiasParcela(Condicao cp, int index)
    {
        int count = cp.Parceladas.Count;
        if (index >= count)
            return cp.DiasParcelamento;

        return cp.Parceladas[index][0];
    }

    // ---- ParcelaBaseLista.cs:843-860 — RetornarDataVecto ----------------------------------
    // GetCondicaoPagto() → cp; GetDataEmissao() → emissao; this[i].DataVencimento → vencimentos[i].
    static DateTime LegadoRetornarDataVecto(Condicao cp, int index, DateTime dataVecto, DateTime emissao, List<DateTime> vencimentos)
    {
        if (cp == null)
            return dataVecto;

        if (dataVecto != DateTime.MinValue)
            return dataVecto;

        DateTime dataBase = (index == 0) ? emissao : vencimentos[index - 1];
        DateTime primeiroVecto = (index == 0) ? DateTime.MinValue : vencimentos[0];
        int numDias = cp.DiasParcelamento;
        if (cp.IdParcelamentoTipo == DiasEntreParcela)
            numDias = LegadoGetNumeroDiasParcela(cp, index);

        // cp.RetornarNovoVencimentoParcela (CondicaoPagamento.cs:1604-1607) → CalcularVencimentoParcela
        dataVecto = LegadoCalcularVencimentoParcela(cp, index, numDias, !cp.UsarMesComercial, dataBase, primeiroVecto);
        return dataVecto;
    }

    // ---- Apoio do gerador ------------------------------------------------------------------

    // Condição: "tipo;tipoVencimento;tipoParcelamento;divisao;diasParcelamento;quantidade;diasMinimo;mesComercial;
    //            arredondamento;diaSemana;parceladas;faixas" — parceladas "dias:percentual|...", faixas "ini:fim:dias|...".
    static Condicao Cond(string[] f, int o)
    {
        Condicao c = new Condicao();
        c.IdTipoCondicaoPagto = int.Parse(f[o]);
        c.IdTipoVencimento = int.Parse(f[o + 1]);
        c.IdParcelamentoTipo = int.Parse(f[o + 2]);
        c.TipoDivisaoParcelamento = int.Parse(f[o + 3]);
        c.DiasParcelamento = int.Parse(f[o + 4]);
        c.QuantidadeParcela = int.Parse(f[o + 5]);
        c.diasMinimoProximoMes = int.Parse(f[o + 6]);
        c.UsarMesComercial = f[o + 7] == "true";
        c.IdParcelaArredondamento = int.Parse(f[o + 8]);
        c.idDiaSemana = int.Parse(f[o + 9]);
        c.Parceladas = new List<int[]>();
        c.PercentuaisDivisao = new List<double>();
        if (f[o + 10] != "")
            foreach (string p in f[o + 10].Split('|'))
            {
                string[] x = p.Split(':');
                c.Parceladas.Add(new[] { int.Parse(x[0]) });
                c.PercentuaisDivisao.Add(D(x[1]));
            }
        c.Faixas = new List<int[]>();
        if (f[o + 11] != "")
            foreach (string p in f[o + 11].Split('|'))
            {
                string[] x = p.Split(':');
                c.Faixas.Add(new[] { int.Parse(x[0]), int.Parse(x[1]), int.Parse(x[2]) });
            }
        return c;
    }

    static double D(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }
    static DateTime Dt(string s) { return DateTime.ParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture); }
    static string Fd(DateTime d) { return d == DateTime.MinValue ? "MIN" : d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

    // Saída do valor como o legado grava (Convert.ToDecimal do double — 15 dígitos significativos).
    static string Fmt(double d) { return Convert.ToDecimal(d).ToString(CultureInfo.InvariantCulture); }

    static string Join(string[] f, int ate)
    {
        string[] p = new string[ate];
        Array.Copy(f, p, ate);
        return String.Join(";", p);
    }

    static void Gravar(string pasta, string arquivo, StringBuilder sb)
    {
        File.WriteAllText(Path.Combine(pasta, arquivo), sb.ToString(), new UTF8Encoding(false));
        Console.WriteLine(arquivo);
    }

    const string CabecalhoCondicao = "tipo;tipoVencimento;tipoParcelamento;divisao;diasParcelamento;quantidade;diasMinimo;mesComercial;arredondamento;diaSemana;parceladas;faixas";

    public static void Main(string[] args)
    {
        string pasta = args.Length > 0 ? args[0] : ".";
        Directory.CreateDirectory(pasta);
        StringBuilder sb;

        // CALC-E4-26 — CondicaoPagamento.GerarParcela(valorBase, dataBase)
        // caso; <condição: 12 campos>; valorBase; dataBase
        string[][] c26 = {
            new[] {"parcelada_dias_entre_percentual", "36", "59", "120", "603", "0", "0", "0", "false", "47", "0", "30:33.33|30:33.33|30:33.34", "", "1000", "2026-09-01"},
            new[] {"parcelada_arredonda_ultima", "36", "59", "120", "603", "0", "0", "0", "false", "47", "0", "30:33.33|30:33.33|30:33.33", "", "100", "2026-09-01"},
            new[] {"parcelada_arredonda_primeira", "36", "59", "120", "603", "0", "0", "0", "false", "46", "0", "30:33.33|30:33.33|30:33.33", "", "100", "2026-09-01"},
            new[] {"parcelada_uma_regra_arredonda", "36", "59", "120", "603", "0", "0", "0", "false", "47", "0", "30:99.99", "", "100", "2026-09-01"},
            new[] {"parcelada_quantidade_dizima", "36", "59", "120", "604", "0", "3", "0", "false", "47", "0", "30:0|30:0|30:0", "", "100", "2026-09-01"},
            new[] {"parcelada_quantidade_centavos", "36", "59", "120", "604", "0", "3", "0", "false", "47", "0", "10:0|10:0|10:0", "", "0.10", "2026-09-01"},
            new[] {"parcelada_quantidade_zero", "36", "59", "120", "604", "0", "0", "0", "false", "47", "0", "30:0", "", "100", "2026-09-01"},
            new[] {"parcelada_a_vista_mais_30", "36", "59", "120", "603", "0", "0", "0", "false", "47", "0", "0:50|30:50", "", "200", "2026-09-05"},
            new[] {"parcelada_prorroga_fim_de_semana", "36", "61", "120", "603", "0", "0", "0", "false", "47", "0", "4:50|30:50", "", "200", "2026-09-01"},
            new[] {"parcelada_antecipa_fim_de_semana", "36", "60", "120", "603", "0", "0", "0", "false", "47", "0", "4:50|30:50", "", "200", "2026-09-01"},
            new[] {"parcelada_prorroga_feriado", "36", "61", "120", "603", "0", "0", "0", "false", "47", "0", "6:100", "", "200", "2026-09-01"},
            new[] {"parcelada_prorroga_feriado_data", "36", "61", "120", "603", "0", "0", "0", "false", "47", "0", "7:100", "", "200", "2026-02-10"},
            new[] {"parcelada_mes_comercial", "36", "59", "120", "603", "0", "0", "0", "true", "47", "0", "30:25|30:25|30:25|30:25", "", "400", "2026-01-31"},
            new[] {"parcelada_mes_comercial_dia_31", "36", "59", "120", "603", "0", "0", "0", "true", "47", "0", "0:50|30:50", "", "100", "2026-01-31"},
            new[] {"parcelada_dia_fixo", "36", "59", "119", "603", "10", "0", "0", "false", "47", "0", "0:50|0:50", "", "100", "2026-09-05"},
            new[] {"parcelada_dia_fixo_limite", "36", "59", "119", "603", "10", "0", "5", "false", "47", "0", "0:50|0:50", "", "100", "2026-09-08"},
            new[] {"parcelada_dia_fixo_31_fevereiro", "36", "59", "119", "603", "31", "0", "0", "false", "47", "0", "0:50|0:50", "", "100", "2026-02-10"},
            new[] {"parcelada_dias_uteis", "36", "59", "693", "603", "5", "0", "0", "false", "47", "0", "0:50|0:50", "", "100", "2026-09-01"},
            new[] {"parcelada_dias_uteis_limite", "36", "59", "693", "603", "5", "0", "10", "false", "47", "0", "0:50|0:50|0:0", "", "100", "2026-09-01"},
            new[] {"parcelada_dias_uteis_zero", "36", "59", "693", "603", "0", "0", "0", "false", "47", "0", "0:100", "", "100", "2026-09-15"},
            new[] {"parcelada_sem_regras", "36", "59", "120", "603", "0", "0", "0", "false", "47", "0", "", "", "100", "2026-09-01"},
            new[] {"faixa_mes_seguinte", "37", "59", "0", "0", "0", "0", "0", "false", "0", "0", "", "1:10:20|11:31:5", "150.5", "2026-09-15"},
            new[] {"faixa_mesmo_mes", "37", "59", "0", "0", "0", "0", "0", "false", "0", "0", "", "1:10:20|11:31:5", "150.5", "2026-09-03"},
            new[] {"faixa_dia_31_avanca", "37", "59", "0", "0", "0", "0", "0", "false", "0", "0", "", "1:31:31", "10", "2026-09-03"},
            new[] {"faixa_sem_faixa", "37", "59", "0", "0", "0", "0", "0", "false", "0", "0", "", "1:10:20", "10", "2026-09-15"},
            new[] {"faixa_prorroga", "37", "61", "0", "0", "0", "0", "0", "false", "0", "0", "", "1:31:12", "10", "2026-09-03"},
            new[] {"faixa_antecipa", "37", "60", "0", "0", "0", "0", "0", "false", "0", "0", "", "1:31:12", "10", "2026-09-03"},
            new[] {"semanal_sexta", "38", "59", "0", "0", "0", "0", "0", "false", "0", "169", "", "", "75.25", "2026-09-01"},
            new[] {"semanal_mesmo_dia", "38", "59", "0", "0", "0", "0", "0", "false", "0", "166", "", "", "75.25", "2026-09-01"},
            new[] {"semanal_feriado_prorroga", "38", "61", "0", "0", "0", "0", "0", "false", "0", "165", "", "", "10", "2026-08-31"},
            new[] {"tipo_nulo_antecipa", "0", "0", "0", "0", "0", "0", "0", "false", "0", "167", "", "", "10", "2026-08-31"},
        };
        sb = new StringBuilder("caso;" + CabecalhoCondicao + ";valorBase;dataBase;vencimentos;valores;origem\n");
        foreach (string[] c in c26)
        {
            string vencimentos, valores;
            try
            {
                CondicaoPagtoParcela[] r = LegadoGerarParcela(Cond(c, 1), D(c[13]), Dt(c[14]));
                if (r == null)
                {
                    vencimentos = "NULO";
                    valores = "NULO";
                }
                else
                {
                    string[] v = new string[r.Length], x = new string[r.Length];
                    for (int k = 0; k < r.Length; k++)
                    {
                        v[k] = Fd(r[k].Vencimento);
                        x[k] = Fmt(r[k].Valor);
                    }
                    vencimentos = String.Join("|", v);
                    valores = String.Join("|", x);
                }
            }
            catch (Exception e)
            {
                vencimentos = "ERRO:" + e.GetType().Name;
                valores = "ERRO:" + e.GetType().Name;
            }
            sb.AppendFormat("{0};{1};{2};legado\n", Join(c, 15), vencimentos, valores);
        }
        Gravar(pasta, "CALC-E4-26-gerar-parcela.csv", sb);

        // CALC-E4-20 — ParcelaBaseLista.RetornarDataVecto(index, dataVecto)
        // caso; condicaoNula; <condição: 12 campos>; index; dataVecto; emissao; vencimentos anteriores
        string[][] c20 = {
            new[] {"informado_mantem", "false", "36", "59", "120", "603", "30", "0", "0", "false", "47", "0", "30:50|30:50", "", "1", "2026-12-01", "2026-09-01", "2026-10-01"},
            new[] {"condicao_nula", "true", "0", "0", "0", "0", "0", "0", "0", "false", "0", "0", "", "", "0", "MIN", "2026-09-01", ""},
            new[] {"primeira_dias_entre", "false", "36", "59", "120", "603", "15", "0", "0", "false", "47", "0", "30:50|30:50", "", "0", "MIN", "2026-09-01", ""},
            new[] {"segunda_dias_entre", "false", "36", "59", "120", "603", "15", "0", "0", "false", "47", "0", "30:50|45:50", "", "1", "MIN", "2026-09-01", "2026-10-01"},
            new[] {"alem_das_regras", "false", "36", "59", "120", "603", "15", "0", "0", "false", "47", "0", "30:50|30:50", "", "2", "MIN", "2026-09-01", "2026-10-01|2026-10-31"},
            new[] {"mes_comercial_segunda", "false", "36", "59", "120", "603", "0", "0", "0", "true", "47", "0", "30:50|30:50", "", "1", "MIN", "2026-01-31", "2026-03-02"},
            new[] {"dia_fixo_segunda", "false", "36", "59", "119", "603", "10", "0", "0", "false", "47", "0", "0:50|0:50", "", "1", "MIN", "2026-09-05", "2026-09-10"},
            new[] {"dias_uteis_primeira", "false", "36", "61", "693", "603", "3", "0", "0", "false", "47", "0", "0:100", "", "0", "MIN", "2026-09-01", ""},
            new[] {"faixa", "false", "37", "59", "0", "0", "0", "0", "0", "false", "0", "0", "", "1:10:20|11:31:5", "0", "MIN", "2026-09-15", ""},
            new[] {"semanal", "false", "38", "59", "0", "0", "0", "0", "0", "false", "0", "169", "", "", "1", "MIN", "2026-09-01", "2026-09-11"},
        };
        sb = new StringBuilder("caso;condicaoNula;" + CabecalhoCondicao + ";index;dataVecto;emissao;vencimentosAnteriores;esperado;origem\n");
        foreach (string[] c in c20)
        {
            string esperado;
            try
            {
                Condicao cp = c[1] == "true" ? null : Cond(c, 2);
                List<DateTime> anteriores = new List<DateTime>();
                if (c[17] != "")
                    foreach (string p in c[17].Split('|'))
                        anteriores.Add(Dt(p));
                DateTime dataVecto = c[15] == "MIN" ? DateTime.MinValue : Dt(c[15]);
                esperado = Fd(LegadoRetornarDataVecto(cp, int.Parse(c[14]), dataVecto, Dt(c[16]), anteriores));
            }
            catch (Exception e)
            {
                esperado = "ERRO:" + e.GetType().Name;
            }
            sb.AppendFormat("{0};{1};legado\n", Join(c, 18), esperado);
        }
        Gravar(pasta, "CALC-E4-20-vencimento-padrao.csv", sb);
    }
}
