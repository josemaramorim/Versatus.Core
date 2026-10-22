// Gerador dos golden values do épico E2 (tarefa E2-T08) a partir do CÓDIGO LEGADO.
//
// Compilar e executar com o compilador do .NET Framework 4 (mesmo runtime do legado, C# 5):
//   C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /out:GeradorGoldenE2.exe GeradorGoldenE2.cs
//   GeradorGoldenE2.exe <pasta de saída>
//
// Cada método "Legado*" é cópia LITERAL do corpo do método legado indicado (projeto_tag_1906), com a
// matemática em double como no original. Só o ACESSO A DADOS foi trocado por parâmetros (listas de formas,
// períodos e domínios) — nenhuma fórmula foi alterada. Os CSV vão para
// tests/Versatus.GestaoFinanceira.Tests/E2/golden/ com origem=legado.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

public static class GeradorGoldenE2
{
    // FormaPagtoTipo / StatusDominioFinanceiro / LanctoDominioPeriodoTipo (geral/tipoenumerado.cs, TipoEnumeradoObjeto.cs).
    const int Dinheiro = 122, ChequeEmpresa = 123, ChequeCliente = 124, CartaoCredito = 125, CartaoDebito = 126,
        ParcelamentoProprio = 127, ParcelamentoFinanceira = 128, Credito = 236, CreditoPortador = 237, Deposito = 256,
        Outros = 293, Abatimento = 483;
    const int StAbertura = 2, StAberturaPadrao = 3, StFechamento = 4, StFechamentoPadrao = 5, StSuprimentoDinheiro = 6, StSuprimentoCheque = 7;
    const int LcAbertura = 263, LcFechamento = 264, LcSuprimento = 290;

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

    // ---- gestao.financeira/DominioUtil.cs:18-26 — ListarFormasPagto ---------------------------
    static public bool ListarFormasPagto(int tipo)
    {
        if (tipo == Abatimento || tipo == Credito || tipo == CreditoPortador ||
            tipo == Outros || tipo == ParcelamentoProprio || tipo == ParcelamentoFinanceira ||
            tipo == Deposito)
            return false;

        return true;
    }

    // ---- acesso.global/Saldo/SaldoHelperBase.cs:355-378 — FormasPagtoPermitidaSaldo ---------------
    // dp == null → true; "d.IdDominio != idPadrao" chega como o bool dominioPadrao.
    static public bool FormasPagtoPermitidaSaldo(int tipo, bool temPeriodo, bool dominioPadrao)
    {
        if (tipo == Abatimento || tipo == Credito || tipo == CreditoPortador ||
            tipo == Outros || tipo == ParcelamentoProprio || tipo == ParcelamentoFinanceira ||
            tipo == Deposito || tipo == ChequeEmpresa)
            return false;

        if (!temPeriodo)
            return true;

        if (!dominioPadrao)
            return true;

        if (tipo == CartaoCredito || tipo == CartaoDebito)
            return false;

        return true;
    }

    // ---- CALC-E2-01 — DominioPeriodo.cs:972-989 CalcularTotalFormasPagto (retorno do Arredondar descartado) ----
    static void LegadoCalcularTotalFormasPagto(List<double[]> formas, ref double totalCalculado, ref double totalConferencia)
    {
        totalCalculado = 0;
        totalConferencia = 0;

        foreach (double[] fp in formas)
        {
            if ((int)fp[0] == ChequeEmpresa)
                continue;

            totalCalculado += fp[1];
            totalConferencia += fp[2];
        }

        Arredondar(totalCalculado, 2);
        Arredondar(totalConferencia, 2);
    }

    // ---- CALC-E2-02 — ResumoPeriodoFormaPagtoConsulta.cs: Saldo, ValorCalculado, ValorConferencia, GetValorInformado ----
    static double LegadoSaldoResumo(double credito, double debito)
    {
        return Arredondar((credito - debito), 2);
    }

    static double LegadoValorCalculado(int tipo, double saldo, int folhasTalao)
    {
        if (tipo != ChequeEmpresa)
            return saldo;

        object total = folhasTalao;
        return Convert.ToDouble(total);
    }

    static double LegadoValorConferencia(int tipo, int quantidade, double valorInformado, double valorCalculado)
    {
        if (tipo == ChequeEmpresa)
            return quantidade;

        if (!ListarFormasPagto(tipo))
            return valorCalculado;

        return valorInformado;
    }

    // ---- CALC-E2-03 — FechamentoCaixaBase.cs:308-317 Diferenca -------------------------------------------
    static double LegadoDiferenca(double valorConferencia, double valorCalculado, ref int situacao)
    {
        double dif = (valorConferencia - valorCalculado);
        situacao = (dif != 0) ? 1 : 0;

        return Arredondar(dif, 2);
    }

    // ---- CALC-E2-04 — DominioPeriodoFechamentoDetalhe.cs:90-108 CalcularTotalFormaPagtoFechamento ----------
    // Cada linha: { tipo, moedaQtde, valorQtde } (MoedaQtde é object no legado: Convert.ToDouble).
    static void LegadoCalcularTotalFormaPagtoFechamento(ref int totalQtde, ref double totalValor, List<double[]> listaDetalhe)
    {
        double totalDinheiro = 0;

        foreach (double[] dfd in listaDetalhe)
        {
            if ((int)dfd[0] == ChequeCliente)
            {
                totalQtde++;
                totalValor += Convert.ToDouble(dfd[2]);

                continue;
            }

            object moedaQtde = dfd[1];
            totalQtde += Convert.ToInt32(dfd[2]);
            totalDinheiro = Convert.ToDouble(moedaQtde) * Convert.ToInt32(dfd[2]);
            totalValor += Arredondar(totalDinheiro, 2);
        }
    }

    // ---- CALC-E2-05 — SaldoDominioLactoHelper.cs (GetObjetoIds 230-253, AdicionarValores 153-179,
    //      SubtrairValores 198-214, PermiteAtualizarSaldo 78-93, GetSaldoProp 99-111) ------------------
    class PeriodoInfo { public int IdPeriodo; public int IdDominio; public object IdPeriodoAtual; public bool Padrao; }

    static string GetSaldoProp(int tipo)
    {
        if (tipo == Dinheiro)
            return "SaldoDinheiro";

        if (tipo == ChequeCliente)
            return "SaldoChequeRecebido";

        if (tipo == CartaoCredito || tipo == CartaoDebito)
            return "SaldoCartao";

        return null;
    }

    static bool PermiteAtualizarSaldo(PeriodoInfo dp, int status)
    {
        if (dp.IdPeriodoAtual == null)
            return true;

        //Verifica se o Id do dominio = id do periodo, pois não pode pegar dominios anteriores
        if (dp.IdPeriodoAtual.Equals(dp.IdPeriodo))
            return true;

        //Caso for diferentes, verificar se abertura do dominio ou dominio padrão
        if (status == StAbertura || status == StAberturaPadrao)
            return true;

        return false;
    }

    // Saída: lista "dominio:valor:coluna".
    static List<string> LegadoSaldoLancto(int tipoLancto, int tipo, double valor, int status, PeriodoInfo origem, PeriodoInfo destino, bool somar)
    {
        // GetObjetoIds — IdPeriodoDestino/IdPeriodoOrigem são object (Lookup.IdObject): != compara referência.
        object idDestino = destino == null ? null : (object)destino.IdPeriodo;
        object idOrigem = origem == null ? null : (object)origem.IdPeriodo;
        List<object[]> l = new List<object[]>();
        if (idDestino != null && idOrigem != null)
        {
            if (idDestino != idOrigem)
            {
                l.Add(new object[] { origem, true });
                l.Add(new object[] { destino, false });
            }
        }
        else
        {
            if (tipoLancto == LcAbertura)
                l.Add(new object[] { destino, false });

            if (tipoLancto == LcFechamento)
                l.Add(new object[] { origem, true });
        }

        List<string> saida = new List<string>();
        foreach (object[] info in l)
        {
            PeriodoInfo dp = (PeriodoInfo)info[0];
            bool infoOrigem = (bool)info[1];
            double saldo;
            if (somar)
            {
                // AdicionarValores
                saldo = 0;
                if (PermiteAtualizarSaldo(dp, status))
                {
                    saldo = (infoOrigem ? -valor : valor);
                    if (!FormasPagtoPermitidaSaldo(tipo, true, dp.Padrao))
                        saldo = 0;
                }
            }
            else
            {
                // SubtrairValores
                saldo = (infoOrigem ? valor : -valor);
            }

            string saldoProp = GetSaldoProp(tipo);
            saida.Add(String.Format("{0}:{1}:{2}", dp.IdDominio, Fmt(saldo), saldoProp ?? ""));
        }

        return saida;
    }

    // ---- CALC-E2-06 — SaldoDominioFormaHelper.cs:141-160 GetValor (+ SubtrairValores = -GetValor) -------
    static double LegadoGetValor(int tipo, double credito, double debito, bool periodoAtual, bool padrao)
    {
        double valor = 0;

        if (!periodoAtual)
            return valor;

        if (!FormasPagtoPermitidaSaldo(tipo, true, padrao))
            return valor;

        if (credito > 0)
            valor += credito;

        if (debito > 0)
            valor -= debito;

        return valor;
    }

    // ---- CALC-E2-07 — SaldoDominioFormaHelper.cs:437-482 GetListaRecalculoSaldo + RecaculoSaldoDominio.SetSaldo ----
    class RecaculoSaldoDominio
    {
        public double saldoDinheiro, saldoChequeRecebido, saldoCartao, saldoGeral;

        public void SetSaldo(double saldo, int tipo)
        {
            this.saldoGeral += saldo;

            if (tipo == Dinheiro)
            {
                this.saldoDinheiro += saldo;
                return;
            }

            if (tipo == ChequeCliente)
            {
                this.saldoChequeRecebido += saldo;
                return;
            }

            //O saldo será de cartão (credito/debito)
            if (tipo == CartaoCredito)
            {
                this.saldoCartao += saldo;
                return;
            }
        }
    }

    // Cada linha: { idDominio, tipo (122/124/125), saldo } — já na ordem das 3 consultas.
    static SortedDictionary<int, RecaculoSaldoDominio> LegadoRecalculo(List<double[]> linhas, int idDominioPadrao)
    {
        SortedDictionary<int, RecaculoSaldoDominio> lSaldo = new SortedDictionary<int, RecaculoSaldoDominio>();
        foreach (double[] dr in linhas)
        {
            int idDominio = (int)dr[0];
            int tipo = (int)dr[1];

            //Caso dominio = padrão, cartão desconsidera
            if (idDominio == idDominioPadrao)
            {
                if (tipo == CartaoCredito)
                    continue;
            }

            double saldo = dr[2];

            RecaculoSaldoDominio rsd = null;
            if (lSaldo.ContainsKey(idDominio))
            {
                rsd = (RecaculoSaldoDominio)lSaldo[idDominio];
                rsd.SetSaldo(saldo, tipo);
                lSaldo[idDominio] = rsd;
                continue;
            }

            rsd = new RecaculoSaldoDominio();
            rsd.SetSaldo(saldo, tipo);
            lSaldo.Add(idDominio, rsd);
        }

        return lSaldo;
    }

    // ---- CALC-E2-08 — DominioPeriodo.cs:184-229 CarregarListaLancamentos + DominioPeriodoLacto.cs:782-819 Assimilar ----
    // formas: { tipo, valorCalculado, valorConferencia }. Saída "forma:valor:informado:caixa" (caixa = origem/destino/-).
    // Os cheques (CarregarChequesFechamento / CarregarChequesSuprimento) vêm de listas do banco — fora do golden.
    static List<string> LegadoLancamentos(int status, double valor, double saldoDinheiroOrigem, List<double[]> formas)
    {
        List<string> lancamentos = new List<string>();
        if (status != StFechamento && status != StSuprimentoCheque)
        {
            if (status == StFechamentoPadrao)
                valor = saldoDinheiroOrigem;

            if (valor == 0)
                return lancamentos;

            // Assimilar(valor, dOrigem, dDestino): idCaixaBanco = dDestino (ou dOrigem no FechamentoPadrao).
            string caixa = (status == StFechamentoPadrao) ? "origem" : "destino";
            lancamentos.Add(String.Format("{0}:{1}:{2}:{3}", Dinheiro, Fmt(valor), Fmt(valor), caixa));
            return lancamentos;
        }

        if (status == StSuprimentoCheque)
            return lancamentos;

        //Fechamento
        foreach (double[] rdf in formas)
        {
            int tipo = (int)rdf[0];
            if (tipo == ChequeEmpresa || tipo == ChequeCliente)
                continue;

            string caixa = (tipo == Dinheiro) ? "destino" : "-";
            lancamentos.Add(String.Format("{0}:{1}:{2}:{3}", tipo, Fmt(rdf[1]), Fmt(rdf[2]), caixa));
        }

        return lancamentos;
    }

    // ---- saída ----------------------------------------------------------------------------------
    static string Fmt(double v)
    {
        // Convertido para decimal com 15 dígitos significativos, como o legado grava numeric via Convert.ToDecimal.
        return Convert.ToDecimal(v).ToString(CultureInfo.InvariantCulture);
    }

    static double D(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }

    static List<double[]> Lista(string s)
    {
        List<double[]> l = new List<double[]>();
        if (String.IsNullOrEmpty(s))
            return l;
        foreach (string item in s.Split('|'))
        {
            string[] p = item.Split(':');
            double[] v = new double[p.Length];
            for (int i = 0; i < p.Length; i++)
                v[i] = D(p[i]);
            l.Add(v);
        }
        return l;
    }

    static PeriodoInfo Periodo(string s)
    {
        // "idPeriodo:idDominio:idPeriodoAtual(- = null):padrao(0/1)" ou "-" (sem período)
        if (s == "-")
            return null;
        string[] p = s.Split(':');
        PeriodoInfo info = new PeriodoInfo();
        info.IdPeriodo = int.Parse(p[0]);
        info.IdDominio = int.Parse(p[1]);
        info.IdPeriodoAtual = p[2] == "-" ? null : (object)int.Parse(p[2]);
        info.Padrao = p[3] == "1";
        return info;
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

        // CALC-E2-01 — total das formas do fechamento (sem ChequeEmpresa, sem arredondamento)
        string[][] totais = {
            new[] {"simples", "122:100.10:99.90|124:50.05:50.05"},
            new[] {"cheque_empresa_fora", "122:10:10|123:3:2"},
            new[] {"ruido_double", "122:0.1:0.1|125:0.2:0.2|124:0.3:0.3"},
            new[] {"sem_arredondar_meio_centavo", "122:10.005:10.004"},
            new[] {"tres_casas", "122:1.333:1.334|126:2.667:2.666"},
            new[] {"negativos", "122:-5.5:-5.5|125:1.25:1"},
            new[] {"vazio", ""},
            new[] {"so_cheque_empresa", "123:7:7"},
            new[] {"muitas_parcelas", "122:0.01:0.01|122:0.01:0.01|122:0.01:0.01|122:0.01:0.01|122:0.01:0.01|122:0.01:0.01|122:0.01:0.01|122:0.01:0.01|122:0.01:0.01|122:0.01:0.01"},
        };
        sb = new StringBuilder("caso;formas;totalCalculado;totalConferencia;origem\n");
        foreach (string[] c in totais)
        {
            double tc = 0, tf = 0;
            LegadoCalcularTotalFormasPagto(Lista(c[1]), ref tc, ref tf);
            sb.AppendFormat("{0};{1};{2};{3};legado\n", c[0], c[1], Fmt(tc), Fmt(tf));
        }
        Gravar(pasta, "CALC-E2-01-total-formas.csv", sb);

        // CALC-E2-02 — resumo da forma: saldo, valor calculado e valor de conferência
        string[][] resumos = {
            // caso, tipo, credito, debito, folhasTalao, quantidade, valorInformado
            new[] {"dinheiro", "122", "300", "50", "0", "0", "240"},
            new[] {"meio_centavo_2_675", "122", "2.675", "0", "0", "0", "2.68"},
            new[] {"meio_centavo_1_005", "124", "1.005", "0", "0", "0", "1"},
            new[] {"negativo", "122", "10", "20.555", "0", "0", "-10.55"},
            new[] {"cheque_empresa_quantidade", "123", "0", "0", "3", "2", "999"},
            new[] {"deposito_nao_listavel", "256", "40", "0", "0", "0", "10"},
            new[] {"credito_nao_listavel", "236", "15.5", "0.25", "0", "0", "0"},
            new[] {"cartao", "125", "99.995", "0", "0", "1", "100"},
            new[] {"zeros", "122", "0", "0", "0", "0", "0"},
        };
        sb = new StringBuilder("caso;tipo;credito;debito;folhasTalao;quantidade;valorInformado;saldo;valorCalculado;valorConferencia;origem\n");
        foreach (string[] c in resumos)
        {
            int tipo = int.Parse(c[1]);
            double saldo = LegadoSaldoResumo(D(c[2]), D(c[3]));
            double calc = LegadoValorCalculado(tipo, saldo, int.Parse(c[4]));
            double conf = LegadoValorConferencia(tipo, int.Parse(c[5]), D(c[6]), calc);
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};{6};{7};{8};{9};legado\n", c[0], c[1], c[2], c[3], c[4], c[5], c[6], Fmt(saldo), Fmt(calc), Fmt(conf));
        }
        Gravar(pasta, "CALC-E2-02-resumo-forma.csv", sb);

        // CALC-E2-03 — diferença e situação
        string[][] diferencas = {
            new[] {"igual", "100", "100"},
            new[] {"falta", "240", "250"},
            new[] {"sobra", "250.01", "250"},
            new[] {"meio_centavo", "10.005", "0"},
            new[] {"meio_centavo_negativo", "0", "10.005"},
            new[] {"ruido_1_1_menos_1", "1.1", "1"},
            new[] {"centesimo_de_centavo", "0.004", "0"},
            new[] {"tres_casas", "2.675", "1.333"},
        };
        sb = new StringBuilder("caso;valorConferencia;valorCalculado;diferenca;situacao;origem\n");
        foreach (string[] c in diferencas)
        {
            int situacao = 0;
            double dif = LegadoDiferenca(D(c[1]), D(c[2]), ref situacao);
            sb.AppendFormat("{0};{1};{2};{3};{4};legado\n", c[0], c[1], c[2], Fmt(dif), situacao);
        }
        Gravar(pasta, "CALC-E2-03-diferenca.csv", sb);

        // CALC-E2-04 — contagem do detalhe do fechamento (acumula sobre os totais recebidos)
        string[][] detalhes = {
            // caso, qtdeInicial, valorInicial, linhas tipo:moeda:qtde
            new[] {"notas_e_moedas", "0", "0", "122:100:3|122:0.05:7|122:0.25:4"},
            new[] {"quantidade_meia_par", "0", "0", "122:10:2.5"},
            new[] {"quantidade_meia_impar", "0", "0", "122:10:3.5"},
            new[] {"cheque_recebido", "0", "0", "124:0:150.75|124:0:20.1"},
            new[] {"acumula_inicial", "5", "10.5", "122:2:3|124:0:7.77"},
            new[] {"centavo_333", "0", "0", "122:0.01:333"},
            new[] {"moeda_tres_casas", "0", "0", "122:0.333:3"},
            new[] {"vazio", "2", "4.25", ""},
        };
        sb = new StringBuilder("caso;qtdeInicial;valorInicial;linhas;totalQtde;totalValor;origem\n");
        foreach (string[] c in detalhes)
        {
            int qtde = int.Parse(c[1]);
            double valor = D(c[2]);
            LegadoCalcularTotalFormaPagtoFechamento(ref qtde, ref valor, Lista(c[3]));
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};legado\n", c[0], c[1], c[2], c[3], qtde, Fmt(valor));
        }
        Gravar(pasta, "CALC-E2-04-detalhe.csv", sb);

        // CALC-E2-05 — saldo do domínio pelo lançamento do período
        string[][] lanctos = {
            // caso, tipoLancto, forma, valor, status, origem, destino, somar(1/0)
            new[] {"abertura_comum", "263", "122", "100", "2", "10:1:10:0", "100:2:-:0", "1"},
            new[] {"abertura_padrao_sem_origem", "263", "122", "1000", "3", "-", "100:1:-:1", "1"},
            new[] {"fechamento_comum", "264", "122", "300", "4", "20:2:20:0", "10:1:10:0", "1"},
            new[] {"fechamento_padrao_sem_destino", "264", "122", "400", "5", "10:1:10:1", "-", "1"},
            new[] {"suprimento", "290", "122", "50", "6", "20:2:20:0", "30:3:30:0", "1"},
            new[] {"suprimento_um_lado_so", "290", "122", "50", "6", "20:2:20:0", "-", "1"},
            new[] {"deposito_nao_conta", "264", "256", "40", "4", "20:2:20:0", "10:1:10:0", "1"},
            new[] {"cheque_empresa_nao_conta", "264", "123", "80", "4", "20:2:20:0", "10:1:10:0", "1"},
            new[] {"cartao_no_padrao", "264", "125", "70", "4", "20:2:20:0", "10:1:10:1", "1"},
            new[] {"cartao_debito_comum", "264", "126", "70", "4", "20:2:20:0", "10:1:10:0", "1"},
            new[] {"periodo_antigo_fechamento", "264", "122", "60", "4", "20:2:25:0", "10:1:10:0", "1"},
            new[] {"periodo_antigo_abertura", "263", "122", "60", "2", "10:1:15:0", "100:2:99:0", "1"},
            new[] {"mesmo_periodo_origem_destino", "290", "124", "12.5", "7", "20:2:20:0", "20:2:20:0", "1"},
            new[] {"subtrair_fechamento", "264", "122", "300", "4", "20:2:25:0", "10:1:10:0", "0"},
            new[] {"subtrair_abertura_padrao", "263", "125", "70", "3", "-", "100:1:100:1", "0"},
            new[] {"cheque_cliente_fracao", "290", "124", "0.105", "7", "20:2:20:0", "30:3:30:0", "1"},
        };
        sb = new StringBuilder("caso;tipoLancto;forma;valor;status;origem;destino;somar;ajustes;origemDados\n".Replace("origemDados", "origem"));
        foreach (string[] c in lanctos)
        {
            List<string> saida = LegadoSaldoLancto(int.Parse(c[1]), int.Parse(c[2]), D(c[3]), int.Parse(c[4]), Periodo(c[5]), Periodo(c[6]), c[7] == "1");
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};{6};{7};{8};legado\n", c[0], c[1], c[2], c[3], c[4], c[5], c[6], c[7], String.Join("|", saida.ToArray()));
        }
        Gravar(pasta, "CALC-E2-05-saldo-lancto.csv", sb);

        // CALC-E2-06 — saldo do domínio pela forma de pagamento do período
        string[][] formasPagto = {
            // caso, forma, credito, debito, periodoAtual(1/0), padrao(1/0), somar(1/0)
            new[] {"credito_dinheiro", "122", "75", "0", "1", "0", "1"},
            new[] {"debito_cheque", "124", "0", "30.5", "1", "0", "1"},
            new[] {"credito_e_debito", "122", "100", "40.25", "1", "0", "1"},
            new[] {"debito_negativo_ignorado", "122", "10", "-5", "1", "0", "1"},
            new[] {"periodo_antigo", "122", "75", "0", "0", "0", "1"},
            new[] {"forma_nao_conta", "236", "75", "0", "1", "0", "1"},
            new[] {"cartao_no_padrao", "126", "75", "0", "1", "1", "1"},
            new[] {"subtrair", "122", "75", "10", "1", "0", "0"},
            new[] {"fracao", "125", "0.1", "0.2", "1", "0", "1"},
        };
        sb = new StringBuilder("caso;forma;credito;debito;periodoAtual;padrao;somar;valor;coluna;origem\n");
        foreach (string[] c in formasPagto)
        {
            double valor = LegadoGetValor(int.Parse(c[1]), D(c[2]), D(c[3]), c[4] == "1", c[5] == "1");
            if (c[6] != "1")
                valor = -valor;
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};{6};{7};{8};legado\n", c[0], c[1], c[2], c[3], c[4], c[5], c[6], Fmt(valor), GetSaldoProp(int.Parse(c[1])) ?? "");
        }
        Gravar(pasta, "CALC-E2-06-saldo-forma.csv", sb);

        // CALC-E2-07 — recálculo do saldo do domínio
        string[][] recalculos = {
            // caso, padrao, linhas dominio:grupo:saldo (na ordem das consultas)
            new[] {"tres_grupos", "9", "1:122:300|1:124:50.5|1:125:20"},
            new[] {"padrao_ignora_cartao", "1", "1:122:300|1:125:20|2:125:15"},
            new[] {"varios_dominios", "0", "2:122:10.1|3:122:0.2|2:124:0.3|3:125:-4.75"},
            new[] {"ruido_double", "0", "1:122:0.1|1:124:0.2|1:125:0.3"},
            new[] {"so_cartao_no_padrao", "4", "4:125:99"},
        };
        sb = new StringBuilder("caso;padrao;linhas;saldos;origem\n");
        foreach (string[] c in recalculos)
        {
            SortedDictionary<int, RecaculoSaldoDominio> r = LegadoRecalculo(Lista(c[2]), int.Parse(c[1]));
            List<string> saida = new List<string>();
            foreach (KeyValuePair<int, RecaculoSaldoDominio> kv in r)
                saida.Add(String.Format("{0}:{1}:{2}:{3}:{4}", kv.Key, Fmt(kv.Value.saldoGeral), Fmt(kv.Value.saldoDinheiro),
                    Fmt(kv.Value.saldoChequeRecebido), Fmt(kv.Value.saldoCartao)));
            sb.AppendFormat("{0};{1};{2};{3};legado\n", c[0], c[1], c[2], String.Join("|", saida.ToArray()));
        }
        Gravar(pasta, "CALC-E2-07-recalculo.csv", sb);

        // CALC-E2-08 — valores dos lançamentos do período (sem cheques)
        string[][] valores = {
            // caso, status, valor, saldoDinheiroOrigem, formas tipo:calc:conf
            new[] {"abertura", "2", "100", "500", ""},
            new[] {"abertura_zero", "2", "0", "500", ""},
            new[] {"abertura_padrao", "3", "1000", "0", ""},
            new[] {"suprimento_dinheiro", "6", "50.25", "300", ""},
            new[] {"fechamento_padrao_usa_saldo", "5", "999", "400", ""},
            new[] {"fechamento_padrao_saldo_zero", "5", "999", "0", ""},
            new[] {"fechamento_formas", "4", "0", "0", "122:300:290|124:50:50|123:3:2|125:20:20|256:40:40"},
            new[] {"suprimento_cheque", "7", "0", "0", ""},
        };
        sb = new StringBuilder("caso;status;valor;saldoDinheiroOrigem;formas;lancamentos;origem\n");
        foreach (string[] c in valores)
        {
            List<string> saida = LegadoLancamentos(int.Parse(c[1]), D(c[2]), D(c[3]), Lista(c[4]));
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};legado\n", c[0], c[1], c[2], c[3], c[4], String.Join("|", saida.ToArray()));
        }
        Gravar(pasta, "CALC-E2-08-lancamentos.csv", sb);
    }
}
