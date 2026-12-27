// Gerador dos golden values do épico E5 (tarefa E5-T05a) a partir do CÓDIGO LEGADO.
//
// Compilar e executar com o compilador do .NET Framework 4 (mesmo runtime do legado):
//   C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /out:GeradorGoldenE5.exe GeradorGoldenE5.cs
//   GeradorGoldenE5.exe <pasta de saída>
//
// Cada trecho "Legado*" é cópia LITERAL do corpo do método legado indicado (projeto_tag_1906,
// servidor/objeto de negócio), com a matemática em double como no original. Só o ACESSO A DADOS e os
// objetos do framework (SaldoManager, PersistenceBroker, Gentle, Remoting) foram trocados por parâmetros:
//   - o IDataReader do recálculo vem de um DataTable (DataTable.CreateDataReader), com as mesmas colunas
//     que o SQL do legado devolve; o SQL em si (GetFiltroRecalculoSaldo / GetSaldosPersistidos) não roda aqui;
//   - o UPDATE/INSERT do recálculo é trocado pelo registro dos valores que iriam ao SQL;
//   - o cheque pendente (GetValorChequePendenteContaBancaria, SQL) chega como parâmetro por caixa.
// Nenhuma fórmula foi alterada. A cultura é pt-BR, como no servidor de produção (GetValorDb / FormatValorSqlServer
// usam double.ToString() da cultura corrente). Os CSV vão para tests/Versatus.GestaoFinanceira.Tests/E5/golden/
// com origem=legado.
//
// Fora deste gerador: CALC-E5-12..18, 23 (E5-T05b) e CALC-E5-19..22 (saldo do rateio, adiado para a
// migração do rateio do MOD-02 — DÚVIDA-E5-8).

using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

public static class GeradorGoldenE5
{
    // NaturezaTipo (geral/tipoenumerado.cs:205-209), SituacaoMovimento (288/289), ContaTipo (175/176).
    public enum NaturezaTipo { Credora = 30, Devedora = 31 }
    public enum SituacaoMovimento { Normal = 288, Cancelado = 289 }
    public enum ContaTipo { Caixa = 175, Banco = 176 }
    public enum ModoEntrada { Normal, Troco, Folha }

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

    // ---- geral/Funcoes.cs:210-216 — FormatValorSqlServer (cópia literal) -------------------
    static public string FormatValorSqlServer(double valor)
    {
        string sValor = valor.ToString();
        sValor = sValor.Replace(",", ".");

        return sValor;
    }

    // ---- SaldoCaixaBanco.cs:273 — getter Saldo / SaldoConciliado (CALC-E3-01/02) -------------
    static double LegadoSaldo(double saldoAnterior, double totalCredito, double totalDebito)
    {
        return Arredondar((saldoAnterior + (totalCredito - totalDebito)), 2);
    }

    // ==== gestao.financeira/MovimentoFinanceiro.cs — só o estado de controle do saldo ===========
    public class MovimentoFinanceiro
    {
        public double Valor;
        public double valorCarregado;           // 34 — carregado na leitura (129); 0 no objeto novo
        public bool Conciliado;
        public bool conciliadoCarregado;        // 61 — carregado na leitura (130)
        public bool executarSaldoFinanceiro;    // 64
        public bool executarSaldoConciliado;    // 65
        public SituacaoMovimento IdSituacao = SituacaoMovimento.Normal;
        public NaturezaTipo IdNatureza;
        public DateTime DataMovimento;
        public DateTime DataConciliacao;
        public DateTime DataConciliacaoAnterior; // 69 — só PersistirConciliacao (2039) preenche
        public int IdFilial = 1;
        public int IdCaixaBanco = 10;
        public bool OperacaoBanco;               // mf.Operacao.IdTipoOperacao == (int)OperacaoTipo.Banco
        public bool Cheque;                      // ((IOperacaoBanco)mf.Operacao.OperacaoPadrao).Cheque
        public bool LancaConciliado;             // ((IOperacaoBanco)mf.Operacao.OperacaoPadrao).LancaConciliado

        public bool ExecutarSaldoFinanceiro { get { return executarSaldoFinanceiro; } }   // 1616
        public bool ExecutarSaldoConciliado { get { return executarSaldoConciliado; } }   // 1627

        // 1634-1639 — ValorCalculoSaldo (CALC-E5-01)
        public double ValorCalculoSaldo
        {
            get
            {
                return Arredondar(Valor - valorCarregado, 2);
            }
        }

        // 1704 — ValorMovtoConciliacao (CALC-E5-02)
        public double ValorMovtoConciliacao
        {
            get
            {
                return IdNatureza == NaturezaTipo.Devedora ? Valor * -1 : Valor;
            }
        }

        // 1958-1982 — ValidarControleSaldo (CALC-E5-03), cópia literal (sem o parâmetro transacao)
        public void ValidarControleSaldo(bool persistido, bool conciliadoCarregado)
        {
            // Caso registro novo ou movimento está cancelado gerar saldo financeiro
            if (!persistido || IdSituacao == SituacaoMovimento.Cancelado)
                executarSaldoFinanceiro = true;

            // Saldo conciliado
            if (Conciliado != conciliadoCarregado)
                // Se o conciliado que foi carregado é diferente do estado atual do indicador
                // de conciliado, então executa a conciliação
                executarSaldoConciliado = true;

            if (persistido && ValorCalculoSaldo > 0)
            {
                // Se o valor foi alterado, executa os dois cálculos
                executarSaldoFinanceiro = true;

                if (Conciliado)
                    executarSaldoConciliado = true;
            }

            // Garantindo que haja sempre um valor a ser calculado, caso ele esteja zerado
            if (ValorCalculoSaldo == 0 && (ExecutarSaldoFinanceiro || ExecutarSaldoConciliado))
                valorCarregado = 0;
        }

        // 483-497 — ExecutarExcluirSaldo, sem a chamada ao SaldoManager
        public void ExecutarExcluirSaldo()
        {
            // Sempre exclui dos valores financeiros o saldo
            executarSaldoFinanceiro = true;

            // Se ja foi conciliado, exclui os valores do conciliado
            if (Conciliado)
                executarSaldoConciliado = true;

            // Reinicia a variavel de valor carregado para que o valor considerado pelo saldo
            // (ValorCalculoSaldo) tenha o valor carregado
            valorCarregado = 0;
        }
    }

    // ==== acesso.global/Saldo/Helpers/SaldoCaixaHelper.cs ========================================
    public enum SaldoCaixaTipo { Caixa, ContaBanco, SaldoCaixa, Conciliacao }   // 31-37

    public class SaldoCaixaSaldoInfo   // 39-66 (+ SaldoItemInfo, SaldoItem.cs:253-300)
    {
        public string id; public int IdFilial; public SaldoCaixaTipo Tipo; public int IdCaixa; public DateTime Data;
        public SaldoCaixaSaldoInfo(string id, int idFilial, SaldoCaixaTipo tipo, int idCaixa, DateTime data)
        { this.id = id; this.IdFilial = idFilial; this.Tipo = tipo; this.IdCaixa = idCaixa; this.Data = data; }
        public string Id { get { return id + ";" + Data.ToString("dd/MM/yyyy"); } }
    }

    // 432-435
    static string GetItemId(MovimentoFinanceiro mf, SaldoCaixaTipo tipo)
    {
        return String.Format("{0};{1};{2}", (int)tipo, mf.IdFilial, mf.IdCaixaBanco);
    }

    // 463-528 (cópias literais)
    static string GetContaBancariaProp(MovimentoFinanceiro mf)
    {
        return (mf.IdNatureza == NaturezaTipo.Credora ? "CreditoPendente" : "DebitoPendente");
    }

    static double GetContaBancariaValor(MovimentoFinanceiro mf)
    {
        return (!mf.Conciliado ? mf.ValorCalculoSaldo : -mf.ValorCalculoSaldo);
    }

    static string GetSaldoProp(MovimentoFinanceiro mf)
    {
        return (mf.IdNatureza == NaturezaTipo.Credora ? "TotalCredito" : "TotalDebito");
    }

    static double GetSaldoValor(MovimentoFinanceiro mf)
    {
        double valor = (mf.IdSituacao == SituacaoMovimento.Normal ? mf.ValorCalculoSaldo : -mf.ValorCalculoSaldo);
        valor = valor * (mf.IdNatureza == NaturezaTipo.Credora ? 1 : -1);

        return valor;
    }

    static double GetCalculoValor(MovimentoFinanceiro mf)
    {
        return (mf.IdSituacao == SituacaoMovimento.Normal ? mf.ValorCalculoSaldo : -mf.ValorCalculoSaldo);
    }

    static string GetSaldoConciliadoProp(MovimentoFinanceiro mf)
    {
        return (mf.IdNatureza == NaturezaTipo.Credora ? "TotalCreditoConciliado" : "TotalDebitoConciliado");
    }

    static double GetSaldoConciliadoValor(MovimentoFinanceiro mf)
    {
        double valor = (mf.IdSituacao == SituacaoMovimento.Normal ? mf.ValorCalculoSaldo : -mf.ValorCalculoSaldo);
        valor = valor * (mf.IdNatureza == NaturezaTipo.Credora ? 1 : -1);
        return (mf.Conciliado ? valor : -valor);
    }

    static double GetCalculoConciliadoValor(MovimentoFinanceiro mf)
    {
        double valor = (mf.IdSituacao == SituacaoMovimento.Normal ? mf.ValorCalculoSaldo : -mf.ValorCalculoSaldo);
        return (mf.Conciliado ? valor : -valor);
    }

    // 535-573 — CalcularValores (CALC-E5-04), cópia literal; o item chega como o tipo
    static Hashtable CalcularValores(SaldoCaixaTipo tipo, MovimentoFinanceiro mf, double index)
    {
        Hashtable h = new Hashtable();

        if (tipo == SaldoCaixaTipo.Caixa)
        {
            h["Saldo"] = (mf.IdNatureza == NaturezaTipo.Credora ? mf.ValorCalculoSaldo : -mf.ValorCalculoSaldo) * index;
            return h;
        }

        if (tipo == SaldoCaixaTipo.ContaBanco)
        {
            double valor = GetContaBancariaValor(mf);

            h[GetContaBancariaProp(mf)] = (valor * index);

            if (mf.Cheque)
                h["ChequePendente"] = (valor * index);

            return h;
        }

        if (tipo == SaldoCaixaTipo.SaldoCaixa)
        {
            h[GetSaldoProp(mf)] = GetCalculoValor(mf) * index;
            return h;
        }

        if (tipo == SaldoCaixaTipo.Conciliacao)
            h[GetSaldoConciliadoProp(mf)] = GetCalculoConciliadoValor(mf) * index;

        return h;
    }

    // 579-601 — CalcularSaldos (CALC-E5-05), cópia literal
    static Hashtable CalcularSaldos(SaldoCaixaTipo tipo, MovimentoFinanceiro mf, double index)
    {
        if (tipo == SaldoCaixaTipo.SaldoCaixa)
        {
            Hashtable h = new Hashtable();
            h["SaldoAnterior"] = GetSaldoValor(mf) * index;

            return h;
        }

        if (tipo == SaldoCaixaTipo.Conciliacao)
        {
            Hashtable h = new Hashtable();
            h["SaldoAnteriorConciliado"] = GetSaldoConciliadoValor(mf) * index;

            return h;
        }

        return null;
    }

    // 708-755 — GetObjetoIds, cópia literal (as perguntas à operação vêm dos campos do movimento)
    static List<SaldoCaixaSaldoInfo> GetObjetoIds(MovimentoFinanceiro mf)
    {
        List<SaldoCaixaSaldoInfo> l = new List<SaldoCaixaSaldoInfo>();

        if (mf.ExecutarSaldoFinanceiro)
        {
            l.Add(new SaldoCaixaSaldoInfo(GetItemId(mf, SaldoCaixaTipo.Caixa), mf.IdFilial, SaldoCaixaTipo.Caixa, mf.IdCaixaBanco, mf.DataMovimento));

            l.Add(new SaldoCaixaSaldoInfo(GetItemId(mf, SaldoCaixaTipo.SaldoCaixa), mf.IdFilial, SaldoCaixaTipo.SaldoCaixa, mf.IdCaixaBanco, mf.DataMovimento));

            if (mf.OperacaoBanco)
            {
                if (!mf.ExecutarSaldoConciliado)
                    l.Add(new SaldoCaixaSaldoInfo(GetItemId(mf, SaldoCaixaTipo.ContaBanco), mf.IdFilial, SaldoCaixaTipo.ContaBanco, mf.IdCaixaBanco, mf.DataMovimento));
            }
        }

        if (mf.ExecutarSaldoConciliado)
        {
            DateTime dataConciliacao = (mf.Conciliado) ? mf.DataConciliacao : mf.DataConciliacaoAnterior;
            l.Add(new SaldoCaixaSaldoInfo(GetItemId(mf, SaldoCaixaTipo.Conciliacao), mf.IdFilial, SaldoCaixaTipo.Conciliacao, mf.IdCaixaBanco, dataConciliacao));

            if (mf.OperacaoBanco)
            {
                if (!mf.LancaConciliado)
                    l.Add(new SaldoCaixaSaldoInfo(GetItemId(mf, SaldoCaixaTipo.ContaBanco), mf.IdFilial, SaldoCaixaTipo.ContaBanco, mf.IdCaixaBanco, mf.DataMovimento));
            }
        }

        return l;
    }

    // 760-776 — InsertSaldo (CALC-E5-06): só os valores da linha nova (o Persist é SQL)
    static double[] LegadoInsertSaldo(bool temAnterior, double sa, double tc, double td, double sac, double tcc, double tdc)
    {
        double saldoAnterior = (!temAnterior ? 0 : LegadoSaldo(sa, tc, td));
        double saldoAnteriorConciliado = (!temAnterior ? 0 : LegadoSaldo(sac, tcc, tdc));
        return new double[] { saldoAnterior, saldoAnteriorConciliado };
    }

    // ==== SaldoTransacao.cs:295-332 (SaldoTransacaoItem.Adicionar/Subtrair) e SaldoItem.cs:111-145 ======
    static void Adicionar(Hashtable atual, Hashtable nova)
    {
        if (nova == null)
            return;

        foreach (string s in nova.Keys)
        {
            if (atual.ContainsKey(s))
                atual[s] = Arredondar(GetValor(atual[s]) + GetValor(nova[s]), 8);
            else
                atual[s] = nova[s];
        }
    }

    static void Subtrair(Hashtable atual, Hashtable nova)
    {
        if (nova == null)
            return;

        foreach (string s in nova.Keys)
        {
            if (atual.ContainsKey(s))
                atual[s] = Arredondar(GetValor(atual[s]) + GetValor(nova[s]), 8);
            else
                atual[s] = nova[s];
        }
    }

    static double GetValor(object p)
    {
        return Convert.ToDouble(p);
    }

    static string GetOperador(double value)
    {
        if (value < 0)
            return "";

        return "+";
    }

    static string GetValorDb(double p)
    {
        string s = p.ToString();
        return s.Replace(',', '.');
    }

    // SaldoItem.GetCamposValores (111-125); as chaves são ordenadas aqui só para o CSV sair estável
    static string GetCamposValores(Hashtable h)
    {
        string s = "";

        List<string> chaves = new List<string>();
        foreach (string k in h.Keys) chaves.Add(k);
        chaves.Sort(StringComparer.Ordinal);

        foreach (string s1 in chaves)
        {
            double value = (double)h[s1];
            s += String.Format("{0} = {0} {1} {2}, ", s1, GetOperador(value), GetValorDb(value));
        }

        if (s.EndsWith(", "))
            s = s.Substring(0, s.Length - 2);

        return s;
    }

    // ==== SaldoCaixaHelper.cs:72-423 — classes do recálculo (cópia literal) ======================
    private class SaldoRecalculoData
    {
        private double totalCredito;
        private double totalDebito;
        private double saldoAnterior;
        private double totalCreditoConciliado;
        private double totalDebitoConciliado;
        private double saldoAnteriorConciliado;
        private DateTime dataSaldo;

        private ContaTipo tipoConta;

        public double TotalCredito { get { return totalCredito; } }
        public double TotalDebito { get { return totalDebito; } }
        public double SaldoAnterior { get { return saldoAnterior; } }
        public double TotalCreditoConciliado { get { return totalCreditoConciliado; } }
        public double TotalDebitoConciliado { get { return totalDebitoConciliado; } }
        public double SaldoAnteriorConciliado { get { return saldoAnteriorConciliado; } }
        public DateTime DataSaldo { get { return dataSaldo; } }
        public ContaTipo TipoConta { get { return tipoConta; } }

        public void Assimilar(IDataReader dr, SaldoRecalculoData srd, SaldoRecalculoData srdPersist)
        {
            this.dataSaldo = Convert.ToDateTime(dr["DATAMOVIMENTO"]);

            double valor = Convert.ToDouble(dr["VALOR"]);
            NaturezaTipo natureza = (NaturezaTipo)dr["IDNATUREZA"];
            bool conciliado = Convert.ToBoolean(dr["CONCILIADO"]);

            //Saldos anteriores serão feitos independete for conciliado ou não
            this.saldoAnteriorConciliado = 0;
            this.saldoAnterior = 0;

            //Caso este caixa/banco já tenha saldo salvo
            if (srdPersist != null)
            {
                this.saldoAnteriorConciliado = srdPersist.saldoAnteriorConciliado;
                this.saldoAnterior = srdPersist.SaldoAnterior;
            }
            else if (srd != null)
            {
                this.saldoAnteriorConciliado = (srd.SaldoAnteriorConciliado + (srd.TotalCreditoConciliado - srd.TotalDebitoConciliado));
                this.saldoAnterior = (srd.SaldoAnterior + (srd.TotalCredito - srd.TotalDebito));
            }

            if (conciliado)
            {
                this.totalCreditoConciliado = (natureza == NaturezaTipo.Credora) ? valor : 0;
                this.totalDebitoConciliado = (natureza == NaturezaTipo.Devedora) ? valor : 0;
                return;
            }

            this.totalCredito = (natureza == NaturezaTipo.Credora) ? valor : 0;
            this.totalDebito = (natureza == NaturezaTipo.Devedora) ? valor : 0;
        }

        public void UpdateValores(IDataReader dr)
        {
            bool conciliado = Convert.ToBoolean(dr["CONCILIADO"]);
            double valor = Convert.ToDouble(dr["VALOR"]);
            NaturezaTipo natureza = (NaturezaTipo)dr["IDNATUREZA"];

            if (natureza == NaturezaTipo.Credora)
            {
                if (conciliado)
                    this.totalCreditoConciliado += valor;
                else
                    this.totalCredito += valor;

                return;
            }

            if (conciliado)
            {
                this.totalDebitoConciliado += valor;
                return;
            }

            this.totalDebito += valor;
        }

        public void AddSaldoPersistido(IDataReader dr)
        {
            this.saldoAnterior = Convert.ToDouble(dr["SALDOANTERIOR"]);
            this.saldoAnteriorConciliado = Convert.ToDouble(dr["SALDOANTERIORCONCILIADO"]);
            this.totalCredito = Convert.ToDouble(dr["TOTALCREDITOPENDENTE"]);
            this.totalDebito = Convert.ToDouble(dr["TOTALDEBITOPENDENTE"]);
            this.tipoConta = (ContaTipo)Convert.ToInt32(dr["IDTIPOCONTA"]);
        }
    }

    private class SaldoRecalculoFinanceiro
    {
        private double saldoCaixa;
        private double creditoPendente;
        private double debitoPendente;
        private ContaTipo tipoConta;
        private Dictionary<DateTime, SaldoRecalculoData> lSaldoFinanceiro = null;

        public double SaldoCaixa { get { return saldoCaixa; } }
        public double CreditoPendente { get { return creditoPendente; } }
        public double DebitoPendente { get { return debitoPendente; } }
        public ContaTipo TipoConta { get { return tipoConta; } }

        public Dictionary<DateTime, SaldoRecalculoData> SaldoFinanceiros
        {
            get
            {
                if (lSaldoFinanceiro == null)
                    lSaldoFinanceiro = new Dictionary<DateTime, SaldoRecalculoData>();

                return lSaldoFinanceiro;
            }
        }

        public SaldoRecalculoData Assimilar(IDataReader dr, SaldoRecalculoData srdPersist)
        {
            DateTime data = Convert.ToDateTime(dr["DATAMOVIMENTO"]);
            this.tipoConta = (ContaTipo)dr["IDTIPOCONTA"];

            //Inserir um nova data
            SaldoRecalculoData srd = new SaldoRecalculoData();
            srd.Assimilar(dr, null, srdPersist);
            this.SaldoFinanceiros.Add(data, srd);

            //Caso tenha saldo persistido para caixa, setar valores iniciais
            //para em seguida atualizar com valores encontrado no movimento financeiro
            if (srdPersist != null)
            {
                this.saldoCaixa = srdPersist.SaldoAnterior;
                this.creditoPendente = srdPersist.TotalCredito;
                this.debitoPendente = srdPersist.TotalDebito;
            }

            UpdateValoresSaldoCaixaBanco(dr);
            return srd;
        }

        private void UpdateValoresSaldoCaixaBanco(IDataReader dr)
        {
            NaturezaTipo natureza = (NaturezaTipo)dr["IDNATUREZA"];
            int fator = (natureza == NaturezaTipo.Credora) ? 1 : -1;
            double valorMovto = Convert.ToDouble(dr["VALOR"]);
            double saldoMovto = (valorMovto * fator);
            bool conciliado = Convert.ToBoolean(dr["CONCILIADO"]);

            //Saldo do caixa/banco
            double v = 0;
            if (this.tipoConta == ContaTipo.Caixa)
                v = saldoMovto;
            else
            {
                if (!conciliado)
                    v = saldoMovto;
            }

            this.saldoCaixa += v;

            if (this.tipoConta == ContaTipo.Caixa)
                return;

            //Caso for conciliado, descontar o valor dos acumuladores de saldo da conta bancaria conforme a natureza
            double valorConta = (conciliado) ? (valorMovto * -1) : valorMovto;

            //Conta bancaria
            this.creditoPendente += (natureza == NaturezaTipo.Credora) ? valorConta : 0;
            this.debitoPendente += (natureza == NaturezaTipo.Devedora) ? valorConta : 0;
        }

        public SaldoRecalculoData AddSaldoDataMovimentoFinanceiro(IDataReader dr, SaldoRecalculoData srdAnt)
        {
            //Atualizar os saldos para FinCaixaBanco/FinContaBancaria conforme o idFinCaixaBanco
            UpdateValoresSaldoCaixaBanco(dr);

            DateTime data = Convert.ToDateTime(dr["DATAMOVIMENTO"]);

            SaldoRecalculoData srd = null;
            if (this.SaldoFinanceiros.ContainsKey(data))
            {
                srd = (SaldoRecalculoData)this.SaldoFinanceiros[data];
                srd.UpdateValores(dr);
                this.SaldoFinanceiros[data] = srd;

                return srd;
            }

            //Add novo saldo por data
            srd = new SaldoRecalculoData();
            srd.Assimilar(dr, srdAnt, null);
            this.SaldoFinanceiros.Add(data, srd);

            return srd;
        }
    }

    // 1015-1054 — GetListaRecalculoSaldo, cópia literal (o reader vem do DataTable)
    private static Dictionary<int, SaldoRecalculoFinanceiro> GetListaRecalculoSaldo(IDataReader dr, Dictionary<int, SaldoRecalculoData> lSaldoPersist)
    {
        Dictionary<int, SaldoRecalculoFinanceiro> lSaldo = new Dictionary<int, SaldoRecalculoFinanceiro>();
        SaldoRecalculoData srdAnt = null;

        while (dr.Read())
        {
            int idCaixaBanco = Convert.ToInt32(dr["IDFINCAIXABANCO"]);
            SaldoRecalculoFinanceiro srf = null;

            if (lSaldo.ContainsKey(idCaixaBanco))
            {
                srf = (SaldoRecalculoFinanceiro)lSaldo[idCaixaBanco];
                srdAnt = srf.AddSaldoDataMovimentoFinanceiro(dr, srdAnt);
                lSaldo[idCaixaBanco] = srf;

                continue;
            }

            SaldoRecalculoData srd = null;
            if (lSaldoPersist.ContainsKey(idCaixaBanco))
                srd = (SaldoRecalculoData)lSaldoPersist[idCaixaBanco];

            //Add novo caixa/banco
            srf = new SaldoRecalculoFinanceiro();
            srdAnt = srf.Assimilar(dr, srd);
            lSaldo.Add(idCaixaBanco, srf);

            if (srd == null)
                continue;

            //Excluir caixa que foi encontrado
            lSaldoPersist.Remove(idCaixaBanco);
        }

        dr.Close();

        return lSaldo;
    }

    // 825-875 — UpdateSaldoMovimentoFinanceiro, com o SQL trocado pelo registro dos valores:
    //   L = linha de FINSALDOCAIXABANCO (AddSaldoCaixaBanco 935-948)
    //   U = FINCAIXABANCO.SALDO / FINCONTABANCARIA (UpdateSaldoCaixaBanco 880-908)
    private static List<string> UpdateSaldoMovimentoFinanceiro(Dictionary<int, SaldoRecalculoFinanceiro> lSaldoFinanceiro,
        Dictionary<int, SaldoRecalculoData> lSaldoPersist, Dictionary<int, double> cheques)
    {
        List<string> saida = new List<string>();
        Hashtable htValores = null;

        if (lSaldoPersist.Count > 0)
        {
            foreach (KeyValuePair<int, SaldoRecalculoData> l in lSaldoPersist)
            {
                int idCaixaBanco = l.Key;
                SaldoRecalculoData srd = (SaldoRecalculoData)lSaldoPersist[idCaixaBanco];

                htValores = new Hashtable();
                htValores.Add("IdCaixaBanco", idCaixaBanco);
                htValores.Add("SaldoCaixa", srd.SaldoAnterior);
                htValores.Add("CreditoPendente", srd.TotalCredito);
                htValores.Add("DebitoPendente", srd.TotalDebito);
                htValores.Add("TipoConta", srd.TipoConta);

                saida.Add(UpdateSaldoCaixaBanco(htValores, cheques));
            }
        }

        if (lSaldoFinanceiro.Count == 0)
            return saida;

        foreach (KeyValuePair<int, SaldoRecalculoFinanceiro> l in lSaldoFinanceiro)
        {
            int idCaixaBanco = l.Key;
            SaldoRecalculoFinanceiro srf = (SaldoRecalculoFinanceiro)lSaldoFinanceiro[idCaixaBanco];

            //Saldo por data do caixa/banco
            foreach (KeyValuePair<DateTime, SaldoRecalculoData> lData in srf.SaldoFinanceiros)
            {
                DateTime dataSaldo = lData.Key;
                SaldoRecalculoData srd = (SaldoRecalculoData)srf.SaldoFinanceiros[dataSaldo];

                //Inserir saldo do caixabanco
                saida.Add(AddSaldoCaixaBanco(idCaixaBanco, srd));
            }

            htValores = new Hashtable();
            htValores.Add("IdCaixaBanco", idCaixaBanco);
            htValores.Add("SaldoCaixa", srf.SaldoCaixa);
            htValores.Add("CreditoPendente", srf.CreditoPendente);
            htValores.Add("DebitoPendente", srf.DebitoPendente);
            htValores.Add("TipoConta", srf.TipoConta);

            saida.Add(UpdateSaldoCaixaBanco(htValores, cheques));
        }

        return saida;
    }

    // 880-908: "U:caixa:tipo:saldo[:credito:debito:cheque]" — o tipo Caixa não atualiza FINCONTABANCARIA
    private static string UpdateSaldoCaixaBanco(Hashtable htValores, Dictionary<int, double> cheques)
    {
        double v = Convert.ToDouble(htValores["SaldoCaixa"]);
        int idCaixaBanco = Convert.ToInt32(htValores["IdCaixaBanco"]);

        string s = String.Format("U:{0}:{1}:{2}", idCaixaBanco, (int)(ContaTipo)htValores["TipoConta"], Fmt(v));

        ContaTipo tipo = (ContaTipo)htValores["TipoConta"];
        if (tipo == ContaTipo.Caixa)
            return s;

        double cheque = cheques.ContainsKey(idCaixaBanco) ? cheques[idCaixaBanco] : 0;
        return String.Format("{0}:{1}:{2}:{3}", s, Fmt(Convert.ToDouble(htValores["CreditoPendente"])),
            Fmt(Convert.ToDouble(htValores["DebitoPendente"])), Fmt(cheque));
    }

    // 935-948: "L:caixa:data:SA:TC:TD:SAC:TCC:TDC"
    private static string AddSaldoCaixaBanco(int idCaixaBanco, SaldoRecalculoData srd)
    {
        return String.Format("L:{0}:{1:yyyy-MM-dd}:{2}:{3}:{4}:{5}:{6}:{7}", idCaixaBanco, srd.DataSaldo,
            Fmt(srd.SaldoAnterior), Fmt(srd.TotalCredito), Fmt(srd.TotalDebito),
            Fmt(srd.SaldoAnteriorConciliado), Fmt(srd.TotalCreditoConciliado), Fmt(srd.TotalDebitoConciliado));
    }

    // ==== FConciliacaoBancaria.cs:427-453 — UpdateTotalConciliacao (CALC-E5-24), sem os controles ======
    public class LinhaConciliacao { public bool Marcado; public double ValorMovtoConciliacao; }

    static double[] LegadoUpdateTotalConciliacao(List<LinhaConciliacao> lFiltro, double saldoAnterior)
    {
        int qtdeMarcada = 0;
        double totalMarcado = 0;
        double novoSaldo = 0;

        qtdeMarcada = lFiltro.Where(p => p.Marcado == true).Count();
        totalMarcado = lFiltro.Where(p => p.Marcado).Sum(p => p.ValorMovtoConciliacao);
        novoSaldo = saldoAnterior + totalMarcado;

        totalMarcado = Funcoes_Arredondar(totalMarcado, 2);
        novoSaldo = Funcoes_Arredondar(novoSaldo, 2);
        saldoAnterior = Funcoes_Arredondar(saldoAnterior, 2);

        return new double[] { saldoAnterior, qtdeMarcada, totalMarcado, novoSaldo };
    }

    static double Funcoes_Arredondar(double d, int i) { return Arredondar(d, i); }

    // ==== gestao.financeira/Forma*/TrocoDinheiro — CALC-E5-09..11 ===============================
    // TrocoDinheiro.cs:58-74 — Valor (o controlador e as listas chegam como parâmetros)
    static double LegadoValorTroco(bool controladorLiquidacao, double totalFormas, double totalLiquidacao, double totalTroco)
    {
        double v = 0;
        if (controladorLiquidacao)
        {
            v = Arredondar(totalFormas - totalLiquidacao, 2);
        }

        if (v <= 0)
            return 0;

        return Arredondar(v - totalTroco, 2);
    }

    // FormaMovInfoAbatimento.cs:35-44 — SetValorDisponivel
    static double LegadoDisponivelAbatimento(bool temDocumento, double valor, double liquidado, double cancelado)
    {
        if (!temDocumento)
            return 0;

        return Arredondar(valor - liquidado - cancelado, 2);
    }

    // FormaMovInfo.cs:130-142 — DefinirValor (+ FormaMovInfoCredito.cs:132-136 quando credito)
    static double LegadoDefinirValor(bool credito, ModoEntrada tipoEntrada, bool limitar, double disponivel, double valor)
    {
        bool LimitarValorDisponivel = limitar;
        if (credito)
            LimitarValorDisponivel = (tipoEntrada == ModoEntrada.Troco) ? false : LimitarValorDisponivel;

        if (LimitarValorDisponivel)
        {
            if (disponivel <= 0)
                return 0;

            if (valor > disponivel)
                valor = disponivel;
        }

        return valor;
    }

    // ==== saída =================================================================================
    static string Fmt(double v)
    {
        // Convertido para decimal com 15 dígitos significativos, como o próprio legado faz ao gravar
        // numeric (igual aos GeradorGoldenE3/E4). Formatado em cultura invariante só para o CSV.
        return Convert.ToDecimal(v).ToString(CultureInfo.InvariantCulture);
    }

    static double D(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }

    static DateTime Dt(string s) { return s == "" ? DateTime.MinValue : DateTime.ParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture); }

    static bool B(string s) { return s == "true"; }

    static string Fb(bool b) { return b ? "true" : "false"; }

    static NaturezaTipo Nat(string s) { return s == "Credora" ? NaturezaTipo.Credora : NaturezaTipo.Devedora; }

    static SituacaoMovimento Sit(string s) { return s == "Cancelado" ? SituacaoMovimento.Cancelado : SituacaoMovimento.Normal; }

    // Hashtable → "CHAVE=valor|..." (chaves em maiúsculas = nome da coluna; ordem alfabética)
    static string FmtHash(Hashtable h)
    {
        if (h == null)
            return "null";

        List<string> chaves = new List<string>();
        foreach (string k in h.Keys) chaves.Add(k);
        chaves.Sort(StringComparer.Ordinal);

        List<string> p = new List<string>();
        foreach (string k in chaves) p.Add(k.ToUpperInvariant() + "=" + Fmt(Convert.ToDouble(h[k])));
        return String.Join("|", p.ToArray());
    }

    static Hashtable Hash(string s)
    {
        Hashtable h = new Hashtable();
        if (s == "")
            return h;
        foreach (string par in s.Split('|'))
        {
            string[] kv = par.Split('=');
            h[kv[0]] = D(kv[1]);
        }
        return h;
    }

    static void Gravar(string pasta, string arquivo, StringBuilder sb)
    {
        File.WriteAllText(Path.Combine(pasta, arquivo), sb.ToString(), new UTF8Encoding(false));
        Console.WriteLine(arquivo);
    }

    public static void Main(string[] args)
    {
        // Servidor de produção em pt-BR: double.ToString() usa vírgula (GetValorDb troca por ponto).
        Thread.CurrentThread.CurrentCulture = new CultureInfo("pt-BR");

        string pasta = args.Length > 0 ? args[0] : ".";
        Directory.CreateDirectory(pasta);
        StringBuilder sb;

        // CALC-E5-01 — ValorCalculoSaldo
        string[][] c01 = {
            new[] {"novo", "150.75", "0"},
            new[] {"aumento", "200", "150.5"},
            new[] {"reducao_negativo", "100", "150"},
            new[] {"igual", "100", "100"},
            new[] {"dizima_99_995", "100", "99.995"},
            new[] {"meio_centavo_10_005", "10.005", "0"},
            new[] {"soma_0_1_0_2", "0.3", "0.1"},
            new[] {"reducao_meio_centavo", "99.995", "100"},
        };
        sb = new StringBuilder("caso;valor;valorCarregado;esperado;origem\n");
        foreach (string[] c in c01)
        {
            MovimentoFinanceiro mf = new MovimentoFinanceiro();
            mf.Valor = D(c[1]); mf.valorCarregado = D(c[2]);
            sb.AppendFormat("{0};{1};{2};{3};legado\n", c[0], c[1], c[2], Fmt(mf.ValorCalculoSaldo));
        }
        Gravar(pasta, "CALC-E5-01-valor-calculo-saldo.csv", sb);

        // CALC-E5-02 — ValorMovtoConciliacao
        string[][] c02 = {
            new[] {"credora", "Credora", "150.75"},
            new[] {"devedora", "Devedora", "150.75"},
            new[] {"devedora_zero", "Devedora", "0"},
        };
        sb = new StringBuilder("caso;natureza;valor;esperado;origem\n");
        foreach (string[] c in c02)
        {
            MovimentoFinanceiro mf = new MovimentoFinanceiro();
            mf.IdNatureza = Nat(c[1]); mf.Valor = D(c[2]);
            sb.AppendFormat("{0};{1};{2};{3};legado\n", c[0], c[1], c[2], Fmt(mf.ValorMovtoConciliacao));
        }
        Gravar(pasta, "CALC-E5-02-valor-movto-conciliacao.csv", sb);

        // CALC-E5-03 — marcas de controle do saldo (gravar / excluir)
        string[][] c03 = {
            // caso, operacao, persistido, situacao, conciliado, conciliadoCarregado, valor, valorCarregado
            new[] {"novo", "gravar", "false", "Normal", "false", "false", "100", "0"},
            new[] {"novo_conciliado", "gravar", "false", "Normal", "true", "false", "100", "0"},
            new[] {"alteracao_aumento", "gravar", "true", "Normal", "false", "false", "150", "100"},
            new[] {"alteracao_aumento_conciliado", "gravar", "true", "Normal", "true", "true", "150", "100"},
            new[] {"alteracao_reducao_q2", "gravar", "true", "Normal", "false", "false", "80", "100"},
            new[] {"alteracao_reducao_conciliado_q2", "gravar", "true", "Normal", "true", "true", "80", "100"},
            new[] {"conciliar_sem_alterar_q3", "gravar", "true", "Normal", "true", "false", "100", "100"},
            new[] {"desconciliar_sem_alterar_q3", "gravar", "true", "Normal", "false", "true", "100", "100"},
            new[] {"conciliar_com_reducao", "gravar", "true", "Normal", "true", "false", "80", "100"},
            new[] {"cancelado", "gravar", "true", "Cancelado", "false", "false", "100", "100"},
            new[] {"cancelado_conciliado", "gravar", "true", "Cancelado", "true", "true", "100", "100"},
            new[] {"sem_alteracao", "gravar", "true", "Normal", "false", "false", "100", "100"},
            new[] {"aumento_meio_centavo", "gravar", "true", "Normal", "false", "false", "100.004", "100"},
            new[] {"exclusao", "excluir", "true", "Normal", "false", "false", "100", "100"},
            new[] {"exclusao_conciliado", "excluir", "true", "Normal", "true", "true", "100", "100"},
        };
        sb = new StringBuilder("caso;operacao;persistido;situacao;conciliado;conciliadoCarregado;valor;valorCarregado;financeiro;conciliadoExec;valorCarregadoFinal;valorCalculoSaldo;origem\n");
        foreach (string[] c in c03)
        {
            MovimentoFinanceiro mf = new MovimentoFinanceiro();
            mf.IdSituacao = Sit(c[3]); mf.Conciliado = B(c[4]); mf.conciliadoCarregado = B(c[5]);
            mf.Valor = D(c[6]); mf.valorCarregado = D(c[7]);
            if (c[1] == "excluir")
                mf.ExecutarExcluirSaldo();
            else
                mf.ValidarControleSaldo(B(c[2]), mf.conciliadoCarregado);
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};{6};{7};{8};{9};{10};{11};legado\n", c[0], c[1], c[2], c[3], c[4], c[5], c[6], c[7],
                Fb(mf.ExecutarSaldoFinanceiro), Fb(mf.ExecutarSaldoConciliado), Fmt(mf.valorCarregado), Fmt(mf.ValorCalculoSaldo));
        }
        Gravar(pasta, "CALC-E5-03-controle-saldo.csv", sb);

        // CALC-E5-04 (itens) — GetObjetoIds
        string[][] c04i = {
            // caso, financeiro, conciliadoExec, operacaoBanco, lancaConciliado, conciliado, dataMovimento, dataConciliacao, dataConciliacaoAnterior
            new[] {"caixa_novo", "true", "false", "false", "false", "false", "2026-03-10", "", ""},
            new[] {"banco_novo", "true", "false", "true", "false", "false", "2026-03-10", "", ""},
            new[] {"banco_novo_lanca_conciliado", "true", "true", "true", "true", "true", "2026-03-10", "2026-03-10", ""},
            new[] {"banco_novo_conciliado_sem_lanca", "true", "true", "true", "false", "true", "2026-03-10", "2026-03-12", ""},
            new[] {"conciliar", "false", "true", "true", "false", "true", "2026-03-10", "2026-03-15", ""},
            new[] {"desconciliar", "false", "true", "true", "false", "false", "2026-03-10", "2026-03-20", "2026-03-15"},
            new[] {"desconciliar_sem_data_anterior", "false", "true", "true", "false", "false", "2026-03-10", "2026-03-15", ""},
            new[] {"conciliar_lanca_conciliado", "false", "true", "true", "true", "true", "2026-03-10", "2026-03-15", ""},
            new[] {"nenhuma_marca", "false", "false", "true", "false", "false", "2026-03-10", "", ""},
            new[] {"caixa_conciliado", "true", "true", "false", "false", "true", "2026-03-10", "2026-03-11", ""},
        };
        sb = new StringBuilder("caso;financeiro;conciliadoExec;operacaoBanco;lancaConciliado;conciliado;dataMovimento;dataConciliacao;dataConciliacaoAnterior;itens;origem\n");
        foreach (string[] c in c04i)
        {
            MovimentoFinanceiro mf = new MovimentoFinanceiro();
            mf.executarSaldoFinanceiro = B(c[1]); mf.executarSaldoConciliado = B(c[2]); mf.OperacaoBanco = B(c[3]);
            mf.LancaConciliado = B(c[4]); mf.Conciliado = B(c[5]);
            mf.DataMovimento = Dt(c[6]); mf.DataConciliacao = Dt(c[7]); mf.DataConciliacaoAnterior = Dt(c[8]);
            List<string> itens = new List<string>();
            foreach (SaldoCaixaSaldoInfo info in GetObjetoIds(mf))
                itens.Add(String.Format("{0}@{1}", info.Tipo, info.Data == DateTime.MinValue ? "min" : info.Data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};{6};{7};{8};{9};legado\n", c[0], c[1], c[2], c[3], c[4], c[5], c[6], c[7], c[8], String.Join("|", itens.ToArray()));
        }
        Gravar(pasta, "CALC-E5-04-itens-saldo.csv", sb);

        // CALC-E5-04 (valores) / CALC-E5-05 (saldos das datas seguintes)
        string[] tipos = { "Caixa", "ContaBanco", "SaldoCaixa", "Conciliacao" };
        string[][] c04 = {
            // caso, natureza, situacao, conciliado, valor, valorCarregado, cheque
            new[] {"credora_normal", "Credora", "Normal", "false", "150.25", "0", "false"},
            new[] {"devedora_normal", "Devedora", "Normal", "false", "150.25", "0", "false"},
            new[] {"credora_conciliado", "Credora", "Normal", "true", "150.25", "0", "false"},
            new[] {"devedora_conciliado", "Devedora", "Normal", "true", "150.25", "0", "false"},
            new[] {"credora_cancelado", "Credora", "Cancelado", "false", "150.25", "0", "false"},
            new[] {"devedora_cancelado_conciliado", "Devedora", "Cancelado", "true", "150.25", "0", "false"},
            new[] {"devedora_cheque", "Devedora", "Normal", "false", "80", "0", "true"},
            new[] {"devedora_cheque_conciliado", "Devedora", "Normal", "true", "80", "0", "true"},
            new[] {"aumento_credora", "Credora", "Normal", "false", "200", "150.5", "false"},
            new[] {"reducao_devedora", "Devedora", "Normal", "false", "100", "150", "false"},
        };
        StringBuilder sb05 = new StringBuilder("caso;tipoItem;index;natureza;situacao;conciliado;valor;valorCarregado;cheque;esperado;origem\n");
        sb = new StringBuilder("caso;tipoItem;index;natureza;situacao;conciliado;valor;valorCarregado;cheque;esperado;origem\n");
        foreach (string[] c in c04)
            foreach (string t in tipos)
                foreach (int index in new[] { 1, -1 })
                {
                    MovimentoFinanceiro mf = new MovimentoFinanceiro();
                    mf.IdNatureza = Nat(c[1]); mf.IdSituacao = Sit(c[2]); mf.Conciliado = B(c[3]);
                    mf.Valor = D(c[4]); mf.valorCarregado = D(c[5]); mf.Cheque = B(c[6]);
                    SaldoCaixaTipo tipo = (SaldoCaixaTipo)Enum.Parse(typeof(SaldoCaixaTipo), t);
                    sb.AppendFormat("{0};{1};{2};{3};{4};{5};{6};{7};{8};{9};legado\n", c[0], t, index, c[1], c[2], c[3], c[4], c[5], c[6],
                        FmtHash(CalcularValores(tipo, mf, index)));
                    sb05.AppendFormat("{0};{1};{2};{3};{4};{5};{6};{7};{8};{9};legado\n", c[0], t, index, c[1], c[2], c[3], c[4], c[5], c[6],
                        FmtHash(CalcularSaldos(tipo, mf, index)));
                }
        Gravar(pasta, "CALC-E5-04-valores-saldo.csv", sb);
        Gravar(pasta, "CALC-E5-05-saldos-posteriores.csv", sb05);

        // CALC-E5-06 — linha nova do saldo diário (InsertSaldo)
        string[][] c06 = {
            // caso, temAnterior, SA, TC, TD, SAC, TCC, TDC
            new[] {"sem_anterior", "false", "0", "0", "0", "0", "0", "0"},
            new[] {"com_anterior", "true", "1000", "250.5", "100.25", "800", "50", "20.1"},
            new[] {"anterior_negativo", "true", "-50", "10", "300", "0", "0", "100"},
            new[] {"anterior_dizima", "true", "0.1", "0.2", "0", "99.995", "0", "0"},
        };
        sb = new StringBuilder("caso;temAnterior;saldoAnterior;totalCredito;totalDebito;saldoAnteriorConciliado;totalCreditoConciliado;totalDebitoConciliado;novoSaldoAnterior;novoSaldoAnteriorConciliado;origem\n");
        foreach (string[] c in c06)
        {
            double[] r = LegadoInsertSaldo(B(c[1]), D(c[2]), D(c[3]), D(c[4]), D(c[5]), D(c[6]), D(c[7]));
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};{6};{7};{8};{9};legado\n", c[0], c[1], c[2], c[3], c[4], c[5], c[6], c[7], Fmt(r[0]), Fmt(r[1]));
        }
        Gravar(pasta, "CALC-E5-06-linha-nova.csv", sb);

        // CALC-E5-07 — acumulação dos itens na transação e o texto do SQL (DÚVIDA-E5-4)
        string[][] c07 = {
            // caso, parcelas ("CHAVE=valor|..." separadas por "/")
            new[] {"dois_movimentos", "TotalCredito=100.1/TotalCredito=200.2"},
            new[] {"inclusao_e_exclusao", "Saldo=150.25/Saldo=-150.25"},
            new[] {"oito_casas", "Saldo=0.123456789/Saldo=0.1"},
            new[] {"soma_0_1_0_2", "Saldo=0.1/Saldo=0.2"},
            new[] {"duas_colunas", "CreditoPendente=50/ChequePendente=50/CreditoPendente=-20"},
            new[] {"valor_pequeno_notacao", "Saldo=0.00001"},
            new[] {"valor_pequeno_negativo", "Saldo=0.00002/Saldo=-0.00003"},
            new[] {"valor_grande", "Saldo=123456789.12/Saldo=0.01"},
            new[] {"so_um", "TotalDebito=-35.5"},
        };
        sb = new StringBuilder("caso;parcelas;esperado;sqlSet;origem\n");
        foreach (string[] c in c07)
        {
            Hashtable atual = new Hashtable();
            string[] parcelas = c[1].Split('/');
            for (int k = 0; k < parcelas.Length; k++)
            {
                if (k % 2 == 0) Adicionar(atual, Hash(parcelas[k]));
                else Subtrair(atual, Hash(parcelas[k]));
            }
            sb.AppendFormat("{0};{1};{2};{3};legado\n", c[0], c[1].ToUpperInvariant(), FmtHash(atual), GetCamposValores(atual).ToUpperInvariant());
        }
        Gravar(pasta, "CALC-E5-07-acumulacao.csv", sb);

        // CALC-E5-08 — recálculo do saldo financeiro
        string[][] c08 = {
            // caso, linhas "caixa:data:natureza:conciliado:tipoConta:valor" (já agrupadas e ordenadas como o SQL),
            //       persistidos "caixa:tipoConta:SA:SAC:TCpend:TDpend", cheques "caixa:valor"
            new[] {"caixa_sem_persistido",
                "1:2026-03-01:30:0:175:100|1:2026-03-01:31:0:175:30.5|1:2026-03-05:30:0:175:20.25", "", ""},
            new[] {"banco_conciliado_outra_data",
                "2:2026-03-01:30:0:176:500|2:2026-03-01:31:0:176:200|2:2026-03-03:30:1:176:500|2:2026-03-04:31:0:176:50", "", "2:50"},
            new[] {"banco_com_persistido",
                "2:2026-03-10:30:0:176:100|2:2026-03-10:31:1:176:40", "2:176:1000:700:300:120", "2:0"},
            new[] {"persistido_sem_movimento", "", "3:176:250.5:200:10:5|4:175:80:0:0:0", "3:12.5"},
            new[] {"dois_caixas",
                "1:2026-03-01:30:0:175:10|1:2026-03-02:31:0:175:3|2:2026-03-01:30:0:176:7|2:2026-03-02:30:1:176:7", "1:175:5:0:0:0", ""},
            new[] {"caixa_conciliado_conta_duas_vezes",
                "1:2026-03-01:30:0:175:100|1:2026-03-02:30:1:175:100", "", ""},
            new[] {"dizima", "1:2026-03-01:30:0:175:0.1|1:2026-03-01:30:1:175:0.2|1:2026-03-02:30:0:175:0.2", "", ""},
        };
        sb = new StringBuilder("caso;linhas;persistidos;cheques;saida;origem\n");
        foreach (string[] c in c08)
        {
            DataTable dt = new DataTable();
            dt.Columns.Add("IDFINCAIXABANCO", typeof(int));
            dt.Columns.Add("IDGLOFILIAL", typeof(int));
            dt.Columns.Add("DATAMOVIMENTO", typeof(DateTime));
            dt.Columns.Add("IDNATUREZA", typeof(int));
            dt.Columns.Add("CONCILIADO", typeof(int));
            dt.Columns.Add("IDTIPOCONTA", typeof(int));
            dt.Columns.Add("VALOR", typeof(decimal));
            if (c[1] != "")
                foreach (string l in c[1].Split('|'))
                {
                    string[] f = l.Split(':');
                    dt.Rows.Add(int.Parse(f[0]), 1, Dt(f[1]), int.Parse(f[2]), int.Parse(f[3]), int.Parse(f[4]), decimal.Parse(f[5], CultureInfo.InvariantCulture));
                }

            DataTable dp = new DataTable();
            dp.Columns.Add("IDFINCAIXABANCO", typeof(int));
            dp.Columns.Add("IDTIPOCONTA", typeof(int));
            dp.Columns.Add("SALDOANTERIOR", typeof(decimal));
            dp.Columns.Add("SALDOANTERIORCONCILIADO", typeof(decimal));
            dp.Columns.Add("TOTALCREDITOPENDENTE", typeof(decimal));
            dp.Columns.Add("TOTALDEBITOPENDENTE", typeof(decimal));
            if (c[2] != "")
                foreach (string l in c[2].Split('|'))
                {
                    string[] f = l.Split(':');
                    dp.Rows.Add(int.Parse(f[0]), int.Parse(f[1]), decimal.Parse(f[2], CultureInfo.InvariantCulture), decimal.Parse(f[3], CultureInfo.InvariantCulture),
                        decimal.Parse(f[4], CultureInfo.InvariantCulture), decimal.Parse(f[5], CultureInfo.InvariantCulture));
                }

            // GetSaldosPersistidos (1112-1126): lê o reader linha a linha
            Dictionary<int, SaldoRecalculoData> lSaldoPersist = new Dictionary<int, SaldoRecalculoData>();
            IDataReader drp = dp.CreateDataReader();
            while (drp.Read())
            {
                int idCaixaBanco = Convert.ToInt32(drp["IDFINCAIXABANCO"]);
                SaldoRecalculoData srd = new SaldoRecalculoData();
                srd.AddSaldoPersistido(drp);
                lSaldoPersist.Add(idCaixaBanco, srd);
            }
            drp.Close();

            Dictionary<int, double> cheques = new Dictionary<int, double>();
            if (c[3] != "")
                foreach (string l in c[3].Split('|'))
                {
                    string[] f = l.Split(':');
                    cheques[int.Parse(f[0])] = D(f[1]);
                }

            Dictionary<int, SaldoRecalculoFinanceiro> lSaldo = GetListaRecalculoSaldo(dt.CreateDataReader(), lSaldoPersist);
            List<string> saida = UpdateSaldoMovimentoFinanceiro(lSaldo, lSaldoPersist, cheques);
            sb.AppendFormat("{0};{1};{2};{3};{4};legado\n", c[0], c[1], c[2], c[3], String.Join("|", saida.ToArray()));
        }
        Gravar(pasta, "CALC-E5-08-recalculo.csv", sb);

        // CALC-E5-24 — totais da conciliação
        string[][] c24 = {
            // caso, saldoAnterior, linhas "valor:natureza:marcado"
            new[] {"nenhum_marcado", "1000", "100:Credora:0|50:Devedora:0"},
            new[] {"credito_e_debito", "1000", "100.5:Credora:1|50.25:Devedora:1|30:Credora:0"},
            new[] {"so_debito_negativo", "10", "50:Devedora:1"},
            new[] {"dizima", "0.1", "0.1:Credora:1|0.2:Credora:1"},
            new[] {"saldo_anterior_3_casas", "100.005", "0.004:Credora:1"},
            new[] {"lista_vazia", "250", ""},
        };
        sb = new StringBuilder("caso;saldoAnterior;linhas;saldoAnteriorFinal;qtde;total;novoSaldo;origem\n");
        foreach (string[] c in c24)
        {
            List<LinhaConciliacao> lista = new List<LinhaConciliacao>();
            if (c[2] != "")
                foreach (string l in c[2].Split('|'))
                {
                    string[] f = l.Split(':');
                    MovimentoFinanceiro mf = new MovimentoFinanceiro();
                    mf.Valor = D(f[0]); mf.IdNatureza = Nat(f[1]);
                    LinhaConciliacao lc = new LinhaConciliacao();
                    lc.Marcado = f[2] == "1"; lc.ValorMovtoConciliacao = mf.ValorMovtoConciliacao;
                    lista.Add(lc);
                }
            double[] r = LegadoUpdateTotalConciliacao(lista, D(c[1]));
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};{6};legado\n", c[0], c[1], c[2], Fmt(r[0]), (int)r[1], Fmt(r[2]), Fmt(r[3]));
        }
        Gravar(pasta, "CALC-E5-24-total-conciliacao.csv", sb);

        // CALC-E5-09 — valor do troco
        string[][] c09 = {
            // caso, controladorLiquidacao, totalFormas, totalLiquidacao, totalTroco
            new[] {"fora_da_liquidacao", "false", "120", "100", "0"},
            new[] {"sem_troco", "true", "100", "100", "0"},
            new[] {"troco_exato", "true", "120", "100", "0"},
            new[] {"troco_parcial_informado", "true", "120", "100", "5"},
            new[] {"formas_menores", "true", "90", "100", "0"},
            new[] {"dizima_99_995", "true", "100", "99.995", "0"},
            new[] {"soma_0_1_0_2", "true", "0.3", "0.1", "0"},
            new[] {"troco_maior_que_diferenca", "true", "120", "100", "30"},
        };
        sb = new StringBuilder("caso;controladorLiquidacao;totalFormas;totalLiquidacao;totalTroco;esperado;origem\n");
        foreach (string[] c in c09)
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};legado\n", c[0], c[1], c[2], c[3], c[4],
                Fmt(LegadoValorTroco(B(c[1]), D(c[2]), D(c[3]), D(c[4]))));
        Gravar(pasta, "CALC-E5-09-valor-troco.csv", sb);

        // CALC-E5-10 — disponível do abatimento
        string[][] c10 = {
            // caso, temDocumento, valor, liquidado, cancelado
            new[] {"sem_documento", "false", "100", "0", "0"},
            new[] {"sem_liquidacao", "true", "100", "0", "0"},
            new[] {"parcial", "true", "100", "30.25", "10"},
            new[] {"quitado", "true", "100", "60", "40"},
            new[] {"dizima_99_995", "true", "100", "99.995", "0"},
            new[] {"soma_0_1_0_2", "true", "0.3", "0.1", "0.2"},
        };
        sb = new StringBuilder("caso;temDocumento;valor;liquidado;cancelado;esperado;origem\n");
        foreach (string[] c in c10)
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};legado\n", c[0], c[1], c[2], c[3], c[4],
                Fmt(LegadoDisponivelAbatimento(B(c[1]), D(c[2]), D(c[3]), D(c[4]))));
        Gravar(pasta, "CALC-E5-10-disponivel-abatimento.csv", sb);

        // CALC-E5-11 — limite do valor ao disponível
        string[][] c11 = {
            // caso, credito, tipoEntrada, limitar, disponivel, valor
            new[] {"sem_limite", "false", "Normal", "false", "0", "500"},
            new[] {"disponivel_zero", "false", "Normal", "true", "0", "500"},
            new[] {"disponivel_negativo", "false", "Normal", "true", "-10", "500"},
            new[] {"pedido_maior", "false", "Normal", "true", "300.5", "500"},
            new[] {"pedido_menor", "false", "Normal", "true", "300.5", "100"},
            new[] {"pedido_igual", "false", "Normal", "true", "300.5", "300.5"},
            new[] {"credito_troco_sem_limite", "true", "Troco", "true", "0", "500"},
            new[] {"credito_normal_limita", "true", "Normal", "true", "200", "500"},
        };
        sb = new StringBuilder("caso;credito;tipoEntrada;limitar;disponivel;valor;esperado;origem\n");
        foreach (string[] c in c11)
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};{6};legado\n", c[0], c[1], c[2], c[3], c[4], c[5],
                Fmt(LegadoDefinirValor(B(c[1]), (ModoEntrada)Enum.Parse(typeof(ModoEntrada), c[2]), B(c[3]), D(c[4]), D(c[5]))));
        Gravar(pasta, "CALC-E5-11-limite-disponivel.csv", sb);
    }
}
