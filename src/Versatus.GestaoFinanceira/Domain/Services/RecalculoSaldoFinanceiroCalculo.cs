using Versatus.GestaoFinanceira.Domain.Bancos;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.Services;

// CALC-E5-08 — recálculo do saldo financeiro (E5-T05a), transcrição sem refatorar (Regra 5) de
// acesso.global/Saldo/Helpers/SaldoCaixaHelper.cs: SaldoRecalculoData (72-259), SaldoRecalculoFinanceiro (261-423),
// GetListaRecalculoSaldo (1015-1054) e UpdateSaldoMovimentoFinanceiro (825-875).
// As contas são em double e sem arredondamento, como no legado (golden CALC-E5-08).
//
// Entra o que os dois SQL do legado devolvem — GetFiltroRecalculoSaldo (953-1010: movimentos Normal pela data do
// movimento como não conciliados, UNION ALL os conciliados pela data de conciliação, somados por caixa, filial, data,
// natureza, conciliado e tipo de conta, na ordem do ORDER BY) e GetSaldosPersistidos (1059-1127). Esses SQL, o
// ZerarSaldoFinanceiro, o INSERT/UPDATE e o cheque pendente (GetValorChequePendenteContaBancaria) são da E5-T06.
//
// Comportamentos preservados: (Q29) um caixa do tipo Caixa com movimento conciliado soma o valor duas vezes no
// FINCAIXABANCO.SALDO — a linha não conciliada e a conciliada; (Q30) os pendentes de um caixa com saldo persistido
// partem de Σ(TOTALCREDITO − TOTALCREDITOCONCILIADO) / Σ(TOTALDEBITO − TOTALDEBITOCONCILIADO) das linhas anteriores
// à data, não dos movimentos.

/// <summary>Uma linha do SQL de movimentos do recálculo (IDFINCAIXABANCO, DATAMOVIMENTO, IDNATUREZA, CONCILIADO, IDTIPOCONTA, SUM(VALOR)).</summary>
public sealed record LinhaMovimentoRecalculo(int IdCaixaBanco, DateTime Data, NaturezaTipo Natureza, bool Conciliado, ContaTipo TipoConta, decimal Valor);

/// <summary>Uma linha do SQL de saldos persistidos: saldo e conciliado da última linha antes da data e os pendentes.</summary>
public sealed record SaldoPersistidoRecalculo(int IdCaixaBanco, ContaTipo TipoConta, decimal SaldoAnterior, decimal SaldoAnteriorConciliado,
    decimal TotalCreditoPendente, decimal TotalDebitoPendente);

/// <summary>Um passo do recálculo, na ordem em que o legado grava.</summary>
public abstract record PassoRecalculoSaldo;

/// <summary>INSERT INTO FINSALDOCAIXABANCO (AddSaldoCaixaBanco 935-948; CONFERIDO = 0).</summary>
public sealed record InserirSaldoCaixaBanco(SaldoCaixaBanco Linha) : PassoRecalculoSaldo;

/// <summary>
/// UPDATE FINCAIXABANCO SET SALDO e, se não for Caixa, UPDATE FINCONTABANCARIA SET CREDITOPENDENTE, DEBITOPENDENTE e
/// CHEQUEPENDENTE (UpdateSaldoCaixaBanco 880-908). O cheque pendente é um SQL próprio (913-930), lido pelo handler.
/// </summary>
public sealed record AtualizarCaixaBanco(int IdCaixaBanco, ContaTipo TipoConta, decimal Saldo, decimal CreditoPendente, decimal DebitoPendente)
    : PassoRecalculoSaldo;

public static class RecalculoSaldoFinanceiroCalculo
{
    private sealed class Data
    {
        public double TotalCredito, TotalDebito, SaldoAnterior, TotalCreditoConciliado, TotalDebitoConciliado, SaldoAnteriorConciliado;
        public DateTime DataSaldo;

        // SaldoRecalculoData.Assimilar (182-216)
        public void Assimilar(LinhaMovimentoRecalculo dr, Data? srd, SaldoPersistidoRecalculo? srdPersist)
        {
            DataSaldo = dr.Data;
            double valor = (double)dr.Valor;

            // Saldos anteriores serão feitos independente de ser conciliado ou não
            SaldoAnteriorConciliado = 0;
            SaldoAnterior = 0;

            if (srdPersist is not null)
            {
                SaldoAnteriorConciliado = (double)srdPersist.SaldoAnteriorConciliado;
                SaldoAnterior = (double)srdPersist.SaldoAnterior;
            }
            else if (srd is not null)
            {
                SaldoAnteriorConciliado = srd.SaldoAnteriorConciliado + (srd.TotalCreditoConciliado - srd.TotalDebitoConciliado);
                SaldoAnterior = srd.SaldoAnterior + (srd.TotalCredito - srd.TotalDebito);
            }

            if (dr.Conciliado)
            {
                TotalCreditoConciliado = dr.Natureza == NaturezaTipo.Credora ? valor : 0;
                TotalDebitoConciliado = dr.Natureza == NaturezaTipo.Devedora ? valor : 0;
                return;
            }

            TotalCredito = dr.Natureza == NaturezaTipo.Credora ? valor : 0;
            TotalDebito = dr.Natureza == NaturezaTipo.Devedora ? valor : 0;
        }

        // SaldoRecalculoData.UpdateValores (221-244)
        public void UpdateValores(LinhaMovimentoRecalculo dr)
        {
            double valor = (double)dr.Valor;

            if (dr.Natureza == NaturezaTipo.Credora)
            {
                if (dr.Conciliado)
                    TotalCreditoConciliado += valor;
                else
                    TotalCredito += valor;

                return;
            }

            if (dr.Conciliado)
            {
                TotalDebitoConciliado += valor;
                return;
            }

            TotalDebito += valor;
        }
    }

    private sealed class Financeiro
    {
        public double SaldoCaixa, CreditoPendente, DebitoPendente;
        public ContaTipo TipoConta;
        public readonly List<Data> Datas = new();
        private readonly Dictionary<DateTime, Data> porData = new();

        // SaldoRecalculoFinanceiro.Assimilar (337-358)
        public Data Assimilar(LinhaMovimentoRecalculo dr, SaldoPersistidoRecalculo? srdPersist)
        {
            TipoConta = dr.TipoConta;

            var srd = new Data();
            srd.Assimilar(dr, null, srdPersist);
            Adicionar(dr.Data, srd);

            // Com saldo persistido, parte dos valores iniciais e atualiza com os movimentos
            if (srdPersist is not null)
            {
                SaldoCaixa = (double)srdPersist.SaldoAnterior;
                CreditoPendente = (double)srdPersist.TotalCreditoPendente;
                DebitoPendente = (double)srdPersist.TotalDebitoPendente;
            }

            UpdateValoresSaldoCaixaBanco(dr);
            return srd;
        }

        // UpdateValoresSaldoCaixaBanco (363-392)
        private void UpdateValoresSaldoCaixaBanco(LinhaMovimentoRecalculo dr)
        {
            int fator = dr.Natureza == NaturezaTipo.Credora ? 1 : -1;
            double valorMovto = (double)dr.Valor;
            double saldoMovto = valorMovto * fator;

            // Saldo do caixa/banco
            double v = 0;
            if (TipoConta == ContaTipo.Caixa)
                v = saldoMovto;
            else if (!dr.Conciliado)
                v = saldoMovto;

            SaldoCaixa += v;

            if (TipoConta == ContaTipo.Caixa)
                return;

            // Conciliado: desconta dos pendentes da conta bancária conforme a natureza
            double valorConta = dr.Conciliado ? valorMovto * -1 : valorMovto;

            CreditoPendente += dr.Natureza == NaturezaTipo.Credora ? valorConta : 0;
            DebitoPendente += dr.Natureza == NaturezaTipo.Devedora ? valorConta : 0;
        }

        // AddSaldoDataMovimentoFinanceiro (397-420)
        public Data AddSaldoDataMovimentoFinanceiro(LinhaMovimentoRecalculo dr, Data? srdAnt)
        {
            UpdateValoresSaldoCaixaBanco(dr);

            if (porData.TryGetValue(dr.Data, out var srd))
            {
                srd.UpdateValores(dr);
                return srd;
            }

            srd = new Data();
            srd.Assimilar(dr, srdAnt, null);
            Adicionar(dr.Data, srd);

            return srd;
        }

        private void Adicionar(DateTime data, Data srd)
        {
            porData.Add(data, srd);
            Datas.Add(srd);
        }
    }

    /// <summary>
    /// GetListaRecalculoSaldo + UpdateSaldoMovimentoFinanceiro: os passos de gravação do recálculo, na ordem do legado —
    /// primeiro os caixas que só têm saldo persistido (sem movimento a partir da data), depois, por caixa na ordem das
    /// linhas, as linhas de FINSALDOCAIXABANCO de cada data e a atualização do caixa/conta.
    /// </summary>
    /// <param name="linhas">As linhas do SQL de movimentos, já na ordem do ORDER BY do legado.</param>
    /// <param name="persistidos">As linhas do SQL de saldos persistidos (vazio quando o recálculo não tem data).</param>
    /// <param name="idFilial">Filial do ambiente (IDGLOFILIAL das linhas inseridas).</param>
    public static IReadOnlyList<PassoRecalculoSaldo> Calcular(IEnumerable<LinhaMovimentoRecalculo> linhas,
        IEnumerable<SaldoPersistidoRecalculo> persistidos, int idFilial)
    {
        // GetSaldosPersistidos: um por caixa (lSaldo.Add — caixa repetido seria erro no legado)
        var lSaldoPersist = new List<SaldoPersistidoRecalculo>();
        var persistPorCaixa = new Dictionary<int, SaldoPersistidoRecalculo>();
        foreach (var p in persistidos)
        {
            persistPorCaixa.Add(p.IdCaixaBanco, p);
            lSaldoPersist.Add(p);
        }

        // GetListaRecalculoSaldo (1015-1054)
        var lSaldo = new Dictionary<int, Financeiro>();
        var ordemCaixas = new List<int>();
        Data? srdAnt = null;

        foreach (var dr in linhas)
        {
            if (lSaldo.TryGetValue(dr.IdCaixaBanco, out var srf))
            {
                srdAnt = srf.AddSaldoDataMovimentoFinanceiro(dr, srdAnt);
                continue;
            }

            persistPorCaixa.TryGetValue(dr.IdCaixaBanco, out var srd);

            srf = new Financeiro();
            srdAnt = srf.Assimilar(dr, srd);
            lSaldo.Add(dr.IdCaixaBanco, srf);
            ordemCaixas.Add(dr.IdCaixaBanco);

            if (srd is null)
                continue;

            // Excluir caixa que foi encontrado
            persistPorCaixa.Remove(dr.IdCaixaBanco);
            lSaldoPersist.Remove(srd);
        }

        // UpdateSaldoMovimentoFinanceiro (825-875)
        var passos = new List<PassoRecalculoSaldo>();

        foreach (var srd in lSaldoPersist)
            passos.Add(new AtualizarCaixaBanco(srd.IdCaixaBanco, srd.TipoConta, srd.SaldoAnterior, srd.TotalCreditoPendente, srd.TotalDebitoPendente));

        foreach (var idCaixaBanco in ordemCaixas)
        {
            var srf = lSaldo[idCaixaBanco];

            foreach (var srd in srf.Datas)
                passos.Add(new InserirSaldoCaixaBanco(new SaldoCaixaBanco
                {
                    IdCaixaBanco = idCaixaBanco,
                    IdFilial = idFilial,
                    DataSaldo = srd.DataSaldo,
                    SaldoAnterior = SaldoCaixaBancoCalculo.D(srd.SaldoAnterior),
                    TotalDebito = SaldoCaixaBancoCalculo.D(srd.TotalDebito),
                    TotalCredito = SaldoCaixaBancoCalculo.D(srd.TotalCredito),
                    Conferido = false,
                    SaldoAnteriorConciliado = SaldoCaixaBancoCalculo.D(srd.SaldoAnteriorConciliado),
                    TotalDebitoConciliado = SaldoCaixaBancoCalculo.D(srd.TotalDebitoConciliado),
                    TotalCreditoConciliado = SaldoCaixaBancoCalculo.D(srd.TotalCreditoConciliado)
                }));

            passos.Add(new AtualizarCaixaBanco(idCaixaBanco, srf.TipoConta, SaldoCaixaBancoCalculo.D(srf.SaldoCaixa),
                SaldoCaixaBancoCalculo.D(srf.CreditoPendente), SaldoCaixaBancoCalculo.D(srf.DebitoPendente)));
        }

        return passos;
    }
}
