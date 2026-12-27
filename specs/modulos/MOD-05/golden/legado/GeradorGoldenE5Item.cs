// Gerador dos golden values da aplicação do item financeiro (épico E5, tarefa E5-T05b) a partir do
// CÓDIGO LEGADO.
//
// Compilar e executar com o compilador do .NET Framework 4 (mesmo runtime do legado):
//   C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /out:GeradorGoldenE5Item.exe GeradorGoldenE5Item.cs
//   GeradorGoldenE5Item.exe <pasta de saída>
//
// As classes "Legado*" são cópia LITERAL dos corpos dos métodos legados indicados (projeto_tag_1906,
// servidor/objeto de negócio/gestao.financeira): aplicacaoitemfin.cs, aplicacaoitemfinlista.cs,
// AplicacaoItemFinGeral.cs, AplicacaoItemFinGeralLista.cs, ContraPartidaRateioDoctoFinanceiro.cs e
// ItemFinanceiroBase.cs, com a matemática em double como no original. Só os objetos do framework
// (Factory, Lookup, ListBase, ISelecaoDocumento, Ambiente) foram trocados por campos simples:
//   - ISelecaoDocumento vira LegadoSelecaoDocumento (Valor, ValorParceladoOriginalDocumento,
//     DataVencimento, DataBaseCalculo, data da operação, ValorTotalBruto);
//   - os itens não têm índice econômico (IdIndiceEconomico = null), então RetornarIndiceConvertido
//     devolve o valor sem chamar o IndiceConversor (a conversão é CALC-E3-05, já provada no E3);
//   - o RateioMovto da contrapartida (MOD-02, porta pendente) não roda: o gerador registra só os
//     números que a contrapartida entrega a ele (CALC-E5-23).
// Nenhuma fórmula foi alterada. Cultura pt-BR, como no servidor de produção. Os CSV vão para
// tests/Versatus.GestaoFinanceira.Tests/E5/golden/ com origem=legado.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

public static class GeradorGoldenE5Item
{
    // geral/tipoenumerado.cs
    public enum CalculoItemFinanceiro { Somar = 239, Subtrair = 240, MultiplicarSomar = 241, MultiplicarDiminuir = 242, DividirSomar = 243, DividirSubtrair = 257, PercentualSomar = 244, PercentualSubtrair = 245 }
    public enum ItemFinanceiroAplicar { NaoAplicar = 247, DepoisVencimento = 248, AntesVencimento = 249 }
    public enum ItemFinanceiroAplicacao { ValorCalculado = 251, ValorParcelado = 252 }
    public enum NaturezaTipo { Credora = 30, Devedora = 31 }
    public enum PagarReceberTipo { Pagar = 172, Receber = 173 }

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

    // ---- IItemFinanceiro (cadastro) — só os campos usados; Desconto = ItemFinanceiro.cs:494-503 ----
    public class LegadoItemFinanceiro
    {
        public CalculoItemFinanceiro IdCalculo;
        public ItemFinanceiroAplicacao IdAplicacao;
        public bool Composto;
        public bool ConsideraDiasCalculo;
        public NaturezaTipo IdNatureza;
        public bool AplicarComissao;
        public object IdIndiceEconomico = null;

        public bool Desconto
        {
            get
            {
                return (IdCalculo == CalculoItemFinanceiro.Subtrair ||
                       IdCalculo == CalculoItemFinanceiro.MultiplicarDiminuir ||
                       IdCalculo == CalculoItemFinanceiro.DividirSubtrair ||
                       IdCalculo == CalculoItemFinanceiro.PercentualSubtrair);
            }
        }
    }

    // ---- ISelecaoDocumento — só os campos usados ----
    public class LegadoSelecaoDocumento
    {
        public double Valor;
        public double ValorParceladoOriginalDocumento;
        public DateTime DataVencimento;
        public DateTime DataBaseCalculo = DateTime.MinValue;
        public bool TemOperacao;
        public DateTime DataOperacao;
        public double ValorTotalBruto;
    }

    // ==== ItemFinanceiroBase.cs + aplicacaoitemfin.cs (AplicacaoItemFin) ==========================
    public class LegadoAplicacaoItemFin
    {
        // ItemFinanceiroBase
        protected int dias;
        protected bool aplicarComissao;
        protected double valor;
        protected ItemFinanceiroAplicar idAplicar;
        protected ItemFinanceiroAplicacao idAplicacao;
        private double valorBaseCalculoItem = 0;

        // AplicacaoItemFin
        private bool valorItemAlterado;
        private double ultimoValorBase;
        private double valorItemCalculo;
        private double valorItemCalculoOriginal = 0;
        public LegadoAplicacaoItemFinLista ListMaster;
        public LegadoItemFinanceiro ItemFinanceiro;
        private bool recalcularItem;

        public LegadoAplicacaoItemFin()
        {
            this.recalcularItem = true;
        }

        public LegadoSelecaoDocumento LiquidacaoDocumento
        {
            get { return ListMaster == null ? null : ListMaster.LiquidacaoDocumento; }
        }

        // ---- ItemFinanceiroBase.cs:59-74 ----
        protected double ExecutarCalculo(double valorBase, CalculoItemFinanceiro calculo)
        {
            if (calculo == CalculoItemFinanceiro.Somar || calculo == CalculoItemFinanceiro.Subtrair)
                return Arredondar(((valorBase * Valor)/100), 2);

            if (calculo == CalculoItemFinanceiro.MultiplicarSomar || calculo == CalculoItemFinanceiro.MultiplicarDiminuir)
                return valorBase * Math.Abs(Valor);

            if (calculo == CalculoItemFinanceiro.DividirSomar || calculo == CalculoItemFinanceiro.DividirSubtrair)
                return valorBase / Math.Abs(Valor);

            if (calculo == CalculoItemFinanceiro.PercentualSomar || calculo == CalculoItemFinanceiro.PercentualSubtrair)
                return valorBase * (Math.Abs(Valor) / 100);

            return 0;
        }

        // ---- ItemFinanceiroBase.cs:79-94 ----
        protected int CalcularDias(DateTime dataInicial, DateTime dataFinal)
        {
            if (idAplicar == ItemFinanceiroAplicar.AntesVencimento)
            {
                TimeSpan t = dataInicial - dataFinal;
                return t.Days;
            }

            if (idAplicar == ItemFinanceiroAplicar.DepoisVencimento)
            {
                TimeSpan t = dataFinal - dataInicial;
                return t.Days;
            }

            return 0;
        }

        // ---- ItemFinanceiroBase.cs:99-110 ----
        protected double DefinirValor(double valorBase, double valorCalculo, int dias, DateTime dataIndice, LegadoItemFinanceiro item)
        {
            if (item.Desconto)
                valorCalculo = -valorCalculo;

            if (item.Composto && dias > 0)
                valorCalculo = CalcularComposto(valorBase, valorCalculo, dias, item.IdCalculo);

            valorCalculo = ConsiderarDiasParaCalculo(valorCalculo, item, dias);

            return RetornarIndiceConvertido(valorCalculo, dataIndice, item);
        }

        // ---- ItemFinanceiroBase.cs:126-132 ----
        protected double ConsiderarDiasParaCalculo(double valorCalculo, LegadoItemFinanceiro item, int dias)
        {
            if (!item.Composto && item.ConsideraDiasCalculo)
                valorCalculo = valorCalculo / (double)30 * dias;

            return valorCalculo;
        }

        // ---- ItemFinanceiroBase.cs:137-158 ----
        protected double CalcularComposto(double valorBase, double valorCalculo, int dias, CalculoItemFinanceiro calculo)
        {
            double vb = valorBase;
            int d = dias;
            double total = 0;

            while (d > 30)
            {
                double vc = ExecutarCalculo(vb, calculo);
                total += vc;
                vb += vc;
                d -= 30;
            }

            if (d > 0)
            {
                double vc = ExecutarCalculo(vb, calculo);
                total += (vc / 30) * d;
            }

            return total;
        }

        // ---- ItemFinanceiroBase.cs:163-187 (sem índice nos casos: devolve o valor) ----
        protected double RetornarIndiceConvertido(double valor, DateTime dataIndice, LegadoItemFinanceiro item)
        {
            if (item.IdCalculo == CalculoItemFinanceiro.PercentualSomar ||
                item.IdCalculo == CalculoItemFinanceiro.PercentualSubtrair ||
                item.IdIndiceEconomico == null)
                return valor;

            throw new InvalidOperationException("índice econômico fora dos casos do gerador");
        }

        // ---- aplicacaoitemfin.cs:83-94 — CALC-E5-12 ----
        public double RetornarValorBaseItemFinanceiro(int index, double valorBaseCalculo)
        {
            if (ItemFinanceiro == null)
                return 0;

            if (ItemFinanceiro.IdAplicacao == ItemFinanceiroAplicacao.ValorParcelado &&
               (ItemFinanceiro.IdCalculo == CalculoItemFinanceiro.Somar ||
                ItemFinanceiro.IdCalculo == CalculoItemFinanceiro.Subtrair))
                return Arredondar(((LiquidacaoDocumento.Valor / LiquidacaoDocumento.ValorParceladoOriginalDocumento) * 100), 2);

            return Arredondar(LiquidacaoDocumento.Valor, 2);
        }

        // ---- aplicacaoitemfin.cs:46-58 ----
        private bool RecalcularItem()
        {
            if (valorItemAlterado)
                return false;

            if (recalcularItem)
                return true;

            if (!ValorBaseCalculoItem.Equals(ultimoValorBase))
                return true;

            return false;
        }

        // ---- aplicacaoitemfin.cs:64-68 ----
        private void CalcularItemFinanceiro()
        {
            if (LiquidacaoDocumento != null && LiquidacaoDocumento.TemOperacao)
                CalcularItemFinanceiro(LiquidacaoDocumento.DataOperacao);
        }

        // ---- ItemFinanceiroBase.Valor:308-326 + AplicacaoItemFin.Valor:155-170 ----
        public double Valor
        {
            get
            {
                return valor;
            }
            set
            {
                if (valor.Equals(value))
                    return;

                // base.Valor
                if (value < 0)
                    throw new ArgumentOutOfRangeException("Valor");
                valor = value;

                valorItemAlterado = false;
                DadosAlterados();
            }
        }

        // ---- Dias:175-189 ----
        public int Dias
        {
            get { return dias; }
            set
            {
                if (dias.Equals(value))
                    return;

                if (value < 0)
                    throw new ArgumentOutOfRangeException("Dias");
                dias = value;
                DadosAlterados();
            }
        }

        // ---- IdAplicar:194-208 ----
        public ItemFinanceiroAplicar IdAplicar
        {
            get { return idAplicar; }
            set
            {
                if (idAplicar.Equals(value))
                    return;

                idAplicar = value;
                DadosAlterados();
            }
        }

        // ---- IdAplicacao:213-227 ----
        public ItemFinanceiroAplicacao IdAplicacao
        {
            get { return idAplicacao; }
            set
            {
                if (idAplicacao.Equals(value))
                    return;

                idAplicacao = value;
                DadosAlterados();
            }
        }

        public bool AplicarComissao
        {
            get { return aplicarComissao; }
            set { aplicarComissao = value; }
        }

        public double ValorBaseCalculoItem
        {
            get { return valorBaseCalculoItem; }
            set { valorBaseCalculoItem = value; }
        }

        // ---- ValorItem:233-258 — CALC-E5-14 ----
        public double ValorItem
        {
            get
            {
                CalcularItemFinanceiro();
                return Math.Abs(valorItemCalculo);
            }
            set
            {
                if (ItemFinanceiro.Desconto && value > 0)
                    value = -value;

                valorItemCalculo = value;

                Valor = 0;
                valorItemAlterado = true;
                DadosAlterados();
            }
        }

        // ---- ValorItemCalculo:263-275 ----
        public double ValorItemCalculo
        {
            get
            {
                CalcularItemFinanceiro();

                //Atualizar o valor calculado original
                if (!valorItemAlterado)
                    this.valorItemCalculoOriginal = Math.Abs(valorItemCalculo);

                return valorItemCalculo;
            }
        }

        public double ValorItemCalculoOriginal
        {
            get { return valorItemCalculoOriginal; }
        }

        // ---- aplicacaoitemfin.cs:375-383 ----
        public void CarregarDoctoItemFinanceiro(ItemFinanceiroAplicar idAplicarDados, ItemFinanceiroAplicacao idAplicacaoDados,
            int diasDados, double valorDados, bool aplicarComissaoDados, LegadoItemFinanceiro itemFinanceiro)
        {
            this.ItemFinanceiro = itemFinanceiro;
            this.IdAplicar = idAplicarDados;
            this.IdAplicacao = idAplicacaoDados;
            this.Dias = diasDados;
            this.Valor = valorDados;
            this.AplicarComissao = aplicarComissaoDados;
        }

        // ---- aplicacaoitemfin.cs:402-419 — CALC-E5-13 ----
        public void CalcularItemFinanceiro(DateTime dataLiquidacao)
        {
            if (!RecalcularItem())
                return;

            DateTime dataVencimento = LiquidacaoDocumento.DataVencimento;
            if (!AplicarItemFinanceiro(dataVencimento, dataLiquidacao))
                return;

            if (ValorBaseCalculoItem == 0)
                return;

            double valorCalculo = CalcularItem(ValorBaseCalculoItem, Math.Abs(((TimeSpan)(dataVencimento - dataLiquidacao)).Days), dataLiquidacao, ItemFinanceiro);

            ultimoValorBase = ValorBaseCalculoItem;
            valorItemCalculo = Arredondar(valorCalculo, 2);
            recalcularItem = false;
        }

        // ---- aplicacaoitemfin.cs:424-430 ----
        public void DadosAlterados()
        {
            recalcularItem = true;
            LegadoAplicacaoItemFinLista lista = ListMaster;
            if (lista != null)
                lista.DadosItensAlterados();
        }

        // ---- ItemFinanceiroBase.cs:388-392 ----
        public double CalcularItem(double valorBase, int dias, DateTime dataIndice, LegadoItemFinanceiro item)
        {
            double valorCalculo = ExecutarCalculo(valorBase, item.IdCalculo);
            return DefinirValor(valorBase, valorCalculo, dias, dataIndice, item);
        }

        // ---- ItemFinanceiroBase.cs:397-411 ----
        public bool AplicarItemFinanceiro(DateTime dataIncial, DateTime dataFinal)
        {
            if (IdAplicar == ItemFinanceiroAplicar.NaoAplicar)
                return true;

            int dias = CalcularDias(dataIncial, dataFinal);

            if (IdAplicar == ItemFinanceiroAplicar.AntesVencimento && dias >= Dias)
                return true;

            if (IdAplicar == ItemFinanceiroAplicar.DepoisVencimento && dias > Dias)
                return true;

            return false;
        }

        // ---- ItemFinanceiroBase.cs:425-436 ----
        public void SetBaseCalculoItemFinanceiro(int index, double valorBaseCalculo, double valorAcrescimo, double valorDesconto)
        {
            ValorBaseCalculoItem = RetornarValorBaseItemFinanceiro(index, valorBaseCalculo);
            if (IdAplicacao == ItemFinanceiroAplicacao.ValorParcelado || index == 0)
                return;

            if (valorAcrescimo > 0)
                ValorBaseCalculoItem = Arredondar((ValorBaseCalculoItem + valorAcrescimo), 2);

            if (valorDesconto > 0)
                ValorBaseCalculoItem = Arredondar((ValorBaseCalculoItem - valorDesconto), 2);
        }
    }

    // ==== aplicacaoitemfinlista.cs (AplicacaoItemFinLista) ==========================================
    public class LegadoAplicacaoItemFinLista : List<LegadoAplicacaoItemFin>
    {
        private double totalDesconto;
        private double totalAcrescimo;
        private bool recalcularTotal;
        public LegadoSelecaoDocumento LiquidacaoDocumento;
        public DateTime DataSistema;
        public PagarReceberTipo PagarReceber = PagarReceberTipo.Receber;

        public LegadoAplicacaoItemFinLista(LegadoSelecaoDocumento liquidacaoDocumento)
        {
            this.LiquidacaoDocumento = liquidacaoDocumento;
            this.recalcularTotal = true;
        }

        // ---- 54-80 — CALC-E5-15 ----
        private void RetornarTotais()
        {
            if (!recalcularTotal)
                return;

            totalDesconto = 0;
            totalAcrescimo = 0;
            int index = 0;
            DateTime dataBase = this.LiquidacaoDocumento.DataBaseCalculo;
            if (dataBase == DateTime.MinValue)
                dataBase = DataSistema;

            foreach (LegadoAplicacaoItemFin item in this)
            {
                item.SetBaseCalculoItemFinanceiro(index, LiquidacaoDocumento.Valor, Math.Abs(totalAcrescimo), Math.Abs(totalDesconto));
                item.CalcularItemFinanceiro(dataBase);

                if (item.ValorItemCalculo > 0)
                    totalAcrescimo += item.ValorItem;
                else
                    totalDesconto += item.ValorItem;

                index++;
            }

            recalcularTotal = false;
        }

        public double TotalDesconto
        {
            get
            {
                RetornarTotais();
                return totalDesconto;
            }
        }

        public double TotalAcrescimo
        {
            get
            {
                RetornarTotais();
                return totalAcrescimo;
            }
        }

        // ---- 157-172 — CALC-E5-16 ----
        public double TotalItensFinanceiros
        {
            get
            {
                double v = 0;
                foreach (LegadoAplicacaoItemFin aif in this)
                {
                    LegadoItemFinanceiro itemf = aif.ItemFinanceiro;
                    if (itemf == null)
                        continue;

                    v += (itemf.IdNatureza == NaturezaTipo.Credora) ? aif.ValorItem  : -aif.ValorItem;
                }

                return Arredondar(v, 2);
            }
        }

        // ---- Add(id, valorCalculo, setValorItem):211-232 + Add(object):237-242 (OnListChanged) ----
        public LegadoAplicacaoItemFin AddItem(LegadoItemFinanceiro itemFinanceiro, ItemFinanceiroAplicar aplicar, ItemFinanceiroAplicacao aplicacao,
            int dias, double valorDados, bool aplicarComissaoDados, double valorCalculo, bool setValorItem)
        {
            LegadoAplicacaoItemFin item = new LegadoAplicacaoItemFin();
            item.ListMaster = this;
            this.Add(item);
            recalcularTotal = true;
            item.CarregarDoctoItemFinanceiro(aplicar, aplicacao, dias, valorDados, aplicarComissaoDados, itemFinanceiro);

            //Caso for doc. = pagar, setar false para o flag de comissão
            if (PagarReceber == PagarReceberTipo.Pagar)
                item.AplicarComissao = false;

            if (valorCalculo != 0)
            {
                if (setValorItem)
                    item.ValorItem = valorCalculo;
                else
                    item.Valor = valorCalculo;
            }

            return item;
        }

        public void DadosItensAlterados()
        {
            recalcularTotal = true;
        }
    }

    // ==== AplicacaoItemFinGeral.cs ==================================================================
    public class LegadoAplicacaoItemFinGeral
    {
        public LegadoItemFinanceiro ItemFinanceiro;
        public List<LegadoAplicacaoItemFin> itensLista = new List<LegadoAplicacaoItemFin>();

        // ---- 48-55 ----
        private double RetornarValorItem()
        {
            double total = 0;
            foreach (LegadoAplicacaoItemFin item in itensLista)
                total += item.ValorItem;

            return total;
        }

        // ---- 61-127 — CALC-E5-17 ----
        private void AplicarValorItem(double newValor)
        {
            if (newValor == 0)
            {
                foreach (LegadoAplicacaoItemFin item in itensLista)
                    item.ValorItem = 0;

                return;
            }

            double valor = Valor;

            //Diferença do valor informado do valor calculado total
            double difTotalItem = Arredondar((newValor - valor), 2);

            //Variavel controle para saber se a dif. será somada ou subtraida
            bool somar = (difTotalItem >= 0);

            //Transformar a dif em valor absoluto para os calculos abaixo
            difTotalItem = Math.Abs(difTotalItem);

            double difAplicada = 0;
            int count = itensLista.Count;
            for (int i = 0; i < count; i++)
            {
                LegadoAplicacaoItemFin aif = (LegadoAplicacaoItemFin)itensLista[i];
                LegadoSelecaoDocumento sd = aif.LiquidacaoDocumento;

                bool ultimo = (i == (count - 1));
                double valorItem = aif.ValorItem;

                double p = 0;
                double pv = 0;

                //Caso não for ultima parcela, calcular a proporçao do item financeiro para cada parcela
                if (!ultimo)
                {
                    if (valorItem == 0)
                        p = sd.Valor / sd.ValorTotalBruto;
                    else
                        p = valorItem / valor;

                    pv = Arredondar((difTotalItem * p), 2);
                }

                //Calcular a diferença entre o total item financeiro com o calculado prop. por parcela
                double difParcela = (difTotalItem - difAplicada);

                //Verificar qual valor será somado a parcela, se é a proporção calculada
                double valorItemFinancerioParcela = pv;

                //Ou caso for ultima parcela a ser lida ou prop. calculada > dif. calculada
                if (ultimo || (pv > difParcela))
                    valorItemFinancerioParcela = difParcela;

                //Verifica se o valor prop. calculado do item financeiro será somada ou subtraido
                valorItem = somar ? (valorItem + valorItemFinancerioParcela) : (valorItem - valorItemFinancerioParcela);
                aif.ValorItem = valorItem;

                if (pv > difParcela)
                    break;

                difAplicada += pv;
            }
        }

        // ---- 203-216 ----
        public double Valor
        {
            get
            {
                return RetornarValorItem();
            }
            set
            {
                if (Valor.Equals(value))
                    return;

                AplicarValorItem(value);
            }
        }
    }

    // ---- AplicacaoItemFinGeralLista.cs:114-135 — CALC-E5-18 ----
    static double LegadoTotalItensFinanceirosComissao(List<LegadoAplicacaoItemFinGeral> lista)
    {
        double total = 0;
        foreach (LegadoAplicacaoItemFinGeral aifg in lista)
        {
            LegadoItemFinanceiro ifn = aifg.ItemFinanceiro;
            if (ifn == null)
                continue;

            if (!ifn.AplicarComissao)
                continue;

            if (ifn.Desconto)
                total -= aifg.Valor;
            else
                total += aifg.Valor;
        }

        return total;
    }

    // ==== ContraPartidaRateioDoctoFinanceiro.cs — CALC-E5-23 =========================================
    // Processar:270
    static double LegadoPercentualFormaPagamento(double lefoValor, double leValorTotal)
    {
        double percentualFormaPagamento = (lefoValor / leValorTotal);
        return percentualFormaPagamento;
    }

    // BeforePersistirRateioMovtoItem:159-170 — SetPercentual(this.percentualFormaPagamento * 100)
    static double LegadoPercentualItem(double percentualFormaPagamento)
    {
        return percentualFormaPagamento * 100;
    }

    // AplicarContraPartidaRateioDocumentos:183-191
    static double LegadoValorParcela(double valorParcela, double valorContraPartida, double percentualFormaPagamento)
    {
        double valor = 0;
        valor = valorParcela;
        if (valorContraPartida > 0)
            valor *= percentualFormaPagamento;
        return valor;
    }

    // IdNatureza:127-135
    static NaturezaTipo LegadoNatureza(PagarReceberTipo pagarReceber)
    {
        if (pagarReceber == PagarReceberTipo.Pagar)
            return NaturezaTipo.Credora;

        return NaturezaTipo.Devedora;
    }

    // Historico:96-106
    static string LegadoHistorico(int idLiquidacaoEstorno)
    {
        return String.Format("Lançamento de contra partida feito pela liquidação {0}, por utilizar a forma de pagamento cartão.",
                             idLiquidacaoEstorno);
    }

    // ==== montagem dos casos ===========================================================================
    // Item: "calculo,aplicacaoCadastro,aplicar,aplicacao,dias,percentual,composto,consideraDias,natureza,comissao"
    static LegadoItemFinanceiro Cadastro(string[] f)
    {
        LegadoItemFinanceiro i = new LegadoItemFinanceiro();
        i.IdCalculo = (CalculoItemFinanceiro)Enum.Parse(typeof(CalculoItemFinanceiro), f[0]);
        i.IdAplicacao = (ItemFinanceiroAplicacao)Enum.Parse(typeof(ItemFinanceiroAplicacao), f[1]);
        i.Composto = B(f[6]);
        i.ConsideraDiasCalculo = B(f[7]);
        i.IdNatureza = (NaturezaTipo)Enum.Parse(typeof(NaturezaTipo), f[8]);
        i.AplicarComissao = B(f[9]);
        return i;
    }

    static LegadoAplicacaoItemFin AddSpec(LegadoAplicacaoItemFinLista lista, string spec)
    {
        string[] f = spec.Split(',');
        return lista.AddItem(Cadastro(f),
            (ItemFinanceiroAplicar)Enum.Parse(typeof(ItemFinanceiroAplicar), f[2]),
            (ItemFinanceiroAplicacao)Enum.Parse(typeof(ItemFinanceiroAplicacao), f[3]),
            int.Parse(f[4]), D(f[5]), B(f[9]), 0, false);
    }

    static string Fmt(double v)
    {
        // Convertido para decimal com 15 dígitos significativos, como o legado ao gravar numeric.
        return Convert.ToDecimal(v).ToString(CultureInfo.InvariantCulture);
    }

    static double D(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }

    static DateTime Dt(string s) { return s == "" ? DateTime.MinValue : DateTime.ParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture); }

    static bool B(string s) { return s == "true"; }

    static string Fb(bool b) { return b ? "true" : "false"; }

    static void Gravar(string pasta, string arquivo, StringBuilder sb)
    {
        File.WriteAllText(Path.Combine(pasta, arquivo), sb.ToString(), new UTF8Encoding(false));
        Console.WriteLine(arquivo);
    }

    public static void Main(string[] args)
    {
        Thread.CurrentThread.CurrentCulture = new CultureInfo("pt-BR");

        string pasta = args.Length > 0 ? args[0] : ".";
        Directory.CreateDirectory(pasta);
        StringBuilder sb;

        // ---- CALC-E5-12 — valor base ----
        string[][] c12 = {
            // caso, calculo, aplicacaoCadastro, valorParcela, valorParceladoOriginal
            new[] {"parcelado_somar", "Somar", "ValorParcelado", "250", "1000"},
            new[] {"parcelado_subtrair", "Subtrair", "ValorParcelado", "250", "1000"},
            new[] {"parcelado_dizima", "Somar", "ValorParcelado", "100", "300"},
            new[] {"parcelado_dizima_2_3", "Somar", "ValorParcelado", "200", "300"},
            new[] {"parcelado_percentual_usa_valor", "PercentualSomar", "ValorParcelado", "250.555", "1000"},
            new[] {"calculado_somar", "Somar", "ValorCalculado", "250.555", "1000"},
            new[] {"calculado_multiplicar", "MultiplicarSomar", "ValorCalculado", "99.994", "1000"},
            new[] {"calculado_arredonda_meio", "PercentualSubtrair", "ValorCalculado", "10.005", "1000"},
        };
        sb = new StringBuilder("caso;calculo;aplicacaoCadastro;valorParcela;valorParceladoOriginal;esperado;origem\n");
        foreach (string[] c in c12)
        {
            LegadoSelecaoDocumento sd = new LegadoSelecaoDocumento();
            sd.Valor = D(c[3]);
            sd.ValorParceladoOriginalDocumento = D(c[4]);
            LegadoAplicacaoItemFinLista lista = new LegadoAplicacaoItemFinLista(sd);
            LegadoAplicacaoItemFin aif = AddSpec(lista, c[1] + "," + c[2] + ",NaoAplicar,ValorCalculado,0,1,false,false,Credora,false");
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};legado\n", c[0], c[1], c[2], c[3], c[4], Fmt(aif.RetornarValorBaseItemFinanceiro(0, sd.Valor)));
        }
        Gravar(pasta, "CALC-E5-12-valor-base.csv", sb);

        // ---- CALC-E5-13 — cálculo do item ----
        string[][] c13 = {
            // caso, item, base, vencimento, dataLiquidacao, valorDigitado, base2
            new[] {"depois_venc_somar", "Somar,ValorCalculado,DepoisVencimento,ValorCalculado,0,2,false,false,Credora,false", "1000", "2026-01-10", "2026-01-20", "", ""},
            new[] {"depois_venc_nao_passou", "Somar,ValorCalculado,DepoisVencimento,ValorCalculado,10,2,false,false,Credora,false", "1000", "2026-01-10", "2026-01-20", "", ""},
            new[] {"depois_venc_limite_igual", "Somar,ValorCalculado,DepoisVencimento,ValorCalculado,10,2,false,false,Credora,false", "1000", "2026-01-10", "2026-01-21", "", ""},
            new[] {"antes_venc_desconto", "Subtrair,ValorCalculado,AntesVencimento,ValorCalculado,5,3,false,false,Devedora,false", "1000", "2026-01-20", "2026-01-15", "", ""},
            new[] {"antes_venc_nao_aplica", "Subtrair,ValorCalculado,AntesVencimento,ValorCalculado,5,3,false,false,Devedora,false", "1000", "2026-01-20", "2026-01-16", "", ""},
            new[] {"nao_aplicar", "PercentualSomar,ValorCalculado,NaoAplicar,ValorCalculado,0,1.5,false,false,Credora,false", "333.33", "2026-01-10", "2026-01-10", "", ""},
            new[] {"juros_dia_considera_dias", "PercentualSomar,ValorCalculado,DepoisVencimento,ValorCalculado,0,1,false,true,Credora,false", "1000", "2026-01-10", "2026-02-24", "", ""},
            new[] {"composto_65_dias", "PercentualSomar,ValorCalculado,DepoisVencimento,ValorCalculado,0,2,true,false,Credora,false", "1000", "2026-01-01", "2026-03-07", "", ""},
            new[] {"composto_30_dias", "PercentualSomar,ValorCalculado,DepoisVencimento,ValorCalculado,0,2,true,false,Credora,false", "1000", "2026-01-01", "2026-01-31", "", ""},
            new[] {"multiplicar_diminuir", "MultiplicarDiminuir,ValorCalculado,NaoAplicar,ValorCalculado,0,0.15,false,false,Devedora,false", "123.45", "2026-01-10", "2026-01-10", "", ""},
            new[] {"dividir_somar", "DividirSomar,ValorCalculado,NaoAplicar,ValorCalculado,0,3,false,false,Credora,false", "100", "2026-01-10", "2026-01-10", "", ""},
            new[] {"base_zero", "Somar,ValorCalculado,NaoAplicar,ValorCalculado,0,2,false,false,Credora,false", "0", "2026-01-10", "2026-01-20", "", ""},
            new[] {"valor_digitado_nao_recalcula", "Somar,ValorCalculado,NaoAplicar,ValorCalculado,0,2,false,false,Credora,false", "1000", "2026-01-10", "2026-01-20", "55.55", ""},
            new[] {"desconto_digitado_negativa", "Subtrair,ValorCalculado,NaoAplicar,ValorCalculado,0,2,false,false,Devedora,false", "1000", "2026-01-10", "2026-01-20", "12.34", ""},
            new[] {"base_muda_recalcula", "Somar,ValorCalculado,NaoAplicar,ValorCalculado,0,2,false,false,Credora,false", "1000", "2026-01-10", "2026-01-20", "", "1500"},
            new[] {"somar_arredonda", "Somar,ValorCalculado,NaoAplicar,ValorCalculado,0,1.5,false,false,Credora,false", "333.33", "2026-01-10", "2026-01-10", "", ""},
        };
        sb = new StringBuilder("caso;item;base;vencimento;dataLiquidacao;valorDigitado;base2;esperadoAplica;esperadoValorItemCalculo;esperadoValorItem;esperadoPercentual;origem\n");
        foreach (string[] c in c13)
        {
            LegadoSelecaoDocumento sd = new LegadoSelecaoDocumento();
            sd.DataVencimento = Dt(c[3]);
            LegadoAplicacaoItemFinLista lista = new LegadoAplicacaoItemFinLista(sd);
            LegadoAplicacaoItemFin aif = AddSpec(lista, c[1]);
            aif.ValorBaseCalculoItem = D(c[2]);
            if (c[5] != "")
                aif.ValorItem = D(c[5]);
            bool aplica = aif.AplicarItemFinanceiro(Dt(c[3]), Dt(c[4]));
            aif.CalcularItemFinanceiro(Dt(c[4]));
            if (c[6] != "")
            {
                aif.ValorBaseCalculoItem = D(c[6]);
                aif.CalcularItemFinanceiro(Dt(c[4]));
            }
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};{6};{7};{8};{9};{10};legado\n", c[0], c[1], c[2], c[3], c[4], c[5], c[6],
                Fb(aplica), Fmt(aif.ValorItemCalculo), Fmt(aif.ValorItem), Fmt(aif.Valor));
        }
        Gravar(pasta, "CALC-E5-13-calculo-item.csv", sb);

        // ---- CALC-E5-14 — ValorItem get/set ----
        string[][] c14 = {
            // caso, item, base, valorSet, novoPercentual
            new[] {"acrescimo_digitado", "Somar,ValorCalculado,NaoAplicar,ValorCalculado,0,2,false,false,Credora,false", "1000", "33.33", ""},
            new[] {"desconto_positivo_vira_negativo", "Subtrair,ValorCalculado,NaoAplicar,ValorCalculado,0,2,false,false,Devedora,false", "1000", "15", ""},
            new[] {"desconto_negativo_mantem", "Subtrair,ValorCalculado,NaoAplicar,ValorCalculado,0,2,false,false,Devedora,false", "1000", "-15", ""},
            new[] {"acrescimo_negativo_mantem", "Somar,ValorCalculado,NaoAplicar,ValorCalculado,0,2,false,false,Credora,false", "1000", "-7.5", ""},
            new[] {"zerado", "Somar,ValorCalculado,NaoAplicar,ValorCalculado,0,2,false,false,Credora,false", "1000", "0", ""},
            new[] {"novo_percentual_volta_a_calcular", "Somar,ValorCalculado,NaoAplicar,ValorCalculado,0,2,false,false,Credora,false", "1000", "33.33", "3"},
        };
        sb = new StringBuilder("caso;item;base;valorSet;novoPercentual;esperadoValorItemCalculo;esperadoValorItem;esperadoPercentual;esperadoOriginal;origem\n");
        foreach (string[] c in c14)
        {
            LegadoSelecaoDocumento sd = new LegadoSelecaoDocumento();
            sd.DataVencimento = Dt("2026-01-10");
            sd.TemOperacao = true;
            sd.DataOperacao = Dt("2026-01-10");
            LegadoAplicacaoItemFinLista lista = new LegadoAplicacaoItemFinLista(sd);
            LegadoAplicacaoItemFin aif = AddSpec(lista, c[1]);
            aif.ValorBaseCalculoItem = D(c[2]);
            double antes = aif.ValorItemCalculo; // lê antes (calcula e guarda o original), como a tela
            aif.ValorItem = D(c[3]);
            if (c[4] != "")
                aif.Valor = D(c[4]);
            double vic = aif.ValorItemCalculo;
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};{6};{7};{8};legado\n", c[0], c[1], c[2], c[3], c[4],
                Fmt(vic), Fmt(aif.ValorItem), Fmt(aif.Valor), Fmt(aif.ValorItemCalculoOriginal));
        }
        Gravar(pasta, "CALC-E5-14-valor-item.csv", sb);

        // ---- CALC-E5-15/16 — totais da lista ----
        string[][] c15 = {
            // caso, valorParcela, valorParceladoOriginal, vencimento, dataBase, dataSistema, dataOperacao, itens
            new[] {"so_acrescimo", "1000", "3000", "2026-01-10", "2026-01-20", "2026-02-01", "", "Somar,ValorCalculado,DepoisVencimento,ValorCalculado,0,2,false,false,Credora,false|PercentualSomar,ValorCalculado,DepoisVencimento,ValorCalculado,0,1,false,true,Credora,false"},
            new[] {"so_desconto", "1000", "3000", "2026-01-20", "2026-01-15", "2026-02-01", "", "Subtrair,ValorCalculado,AntesVencimento,ValorCalculado,0,3,false,false,Devedora,false|PercentualSubtrair,ValorCalculado,NaoAplicar,ValorCalculado,0,0.5,false,false,Devedora,false"},
            new[] {"misto_base_acumulada", "1000", "3000", "2026-01-10", "2026-01-20", "2026-02-01", "", "Somar,ValorCalculado,DepoisVencimento,ValorCalculado,0,2,false,false,Credora,false|PercentualSubtrair,ValorCalculado,NaoAplicar,ValorCalculado,0,10,false,false,Devedora,false|PercentualSomar,ValorCalculado,NaoAplicar,ValorCalculado,0,1,false,false,Credora,false"},
            new[] {"parcelado_nao_acumula", "250", "1000", "2026-01-10", "2026-01-20", "2026-02-01", "", "Somar,ValorCalculado,NaoAplicar,ValorCalculado,0,2,false,false,Credora,false|Somar,ValorParcelado,NaoAplicar,ValorParcelado,0,10,false,false,Credora,false"},
            new[] {"sem_data_base_usa_sistema", "1000", "3000", "2026-01-10", "", "2026-01-25", "", "Somar,ValorCalculado,DepoisVencimento,ValorCalculado,10,2,false,false,Credora,false"},
            new[] {"sem_data_base_nao_aplica", "1000", "3000", "2026-01-10", "", "2026-01-15", "", "Somar,ValorCalculado,DepoisVencimento,ValorCalculado,10,2,false,false,Credora,false"},
            new[] {"natureza_mista_meio_centavo", "100.01", "3000", "2026-01-10", "2026-01-10", "2026-01-10", "", "PercentualSomar,ValorCalculado,NaoAplicar,ValorCalculado,0,0.005,false,false,Credora,false|PercentualSomar,ValorCalculado,NaoAplicar,ValorCalculado,0,0.015,false,false,Devedora,false"},
            new[] {"credor_e_devedor_acrescimo", "1000", "3000", "2026-01-10", "2026-01-10", "2026-01-10", "2026-01-10", "Somar,ValorCalculado,NaoAplicar,ValorCalculado,0,1,false,false,Credora,false|Somar,ValorCalculado,NaoAplicar,ValorCalculado,0,2.5,false,false,Devedora,false"},
            new[] {"lista_vazia", "1000", "3000", "2026-01-10", "2026-01-10", "2026-01-10", "", ""},
        };
        sb = new StringBuilder("caso;valorParcela;valorParceladoOriginal;vencimento;dataBase;dataSistema;dataOperacao;itens;esperadoTotalAcrescimo;esperadoTotalDesconto;esperadoValoresCalculo;esperadoTotalItens;origem\n");
        foreach (string[] c in c15)
        {
            LegadoSelecaoDocumento sd = new LegadoSelecaoDocumento();
            sd.Valor = D(c[1]);
            sd.ValorParceladoOriginalDocumento = D(c[2]);
            sd.DataVencimento = Dt(c[3]);
            sd.DataBaseCalculo = Dt(c[4]);
            if (c[6] != "")
            {
                sd.TemOperacao = true;
                sd.DataOperacao = Dt(c[6]);
            }
            LegadoAplicacaoItemFinLista lista = new LegadoAplicacaoItemFinLista(sd);
            lista.DataSistema = Dt(c[5]);
            if (c[7] != "")
                foreach (string spec in c[7].Split('|'))
                    AddSpec(lista, spec);

            double ta = lista.TotalAcrescimo;
            double td = lista.TotalDesconto;
            List<string> vals = new List<string>();
            foreach (LegadoAplicacaoItemFin aif in lista)
                vals.Add(Fmt(aif.ValorItemCalculo));
            double ti = lista.TotalItensFinanceiros;
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};{6};{7};{8};{9};{10};{11};legado\n", c[0], c[1], c[2], c[3], c[4], c[5], c[6], c[7],
                Fmt(ta), Fmt(td), String.Join("|", vals.ToArray()), Fmt(ti));
        }
        Gravar(pasta, "CALC-E5-15-16-totais-lista.csv", sb);

        // ---- CALC-E5-17 — distribuição de um novo total entre as parcelas ----
        string[][] c17 = {
            // caso, calculo, parcelas (valorParcela:valorItemInicial|...), valorTotalBruto, novoValor
            new[] {"aumento", "Somar", "500:10|300:6|200:4", "1000", "30"},
            new[] {"reducao", "Somar", "500:10|300:6|200:4", "1000", "10"},
            new[] {"novo_zero", "Somar", "500:10|300:6|200:4", "1000", "0"},
            new[] {"igual_nao_altera", "Somar", "500:10|300:6|200:4", "1000", "20"},
            new[] {"item_zero_usa_parcela", "Somar", "500:0|300:6|200:4", "1000", "20"},
            new[] {"resto_centavo_ultimo", "Somar", "100:1|100:1|100:1", "300", "4"},
            new[] {"itens_zero_resto_no_ultimo", "Somar", "100:0|100:0|100:5", "300", "5.01"},
            new[] {"interrompe_pv_maior", "Somar", "100:1|100:1|100:1|100:1", "400", "4.02"},
            new[] {"desconto", "Subtrair", "500:10|500:10", "1000", "25.55"},
            new[] {"parcela_unica", "Somar", "1000:12.34", "1000", "50"},
        };
        sb = new StringBuilder("caso;calculo;parcelas;valorTotalBruto;novoValor;esperadoValores;esperadoValoresCalculo;esperadoTotal;origem\n");
        foreach (string[] c in c17)
        {
            LegadoItemFinanceiro cad = Cadastro((c[1] + ",ValorCalculado,NaoAplicar,ValorCalculado,0,1,false,false,Credora,false").Split(','));
            LegadoAplicacaoItemFinGeral geral = new LegadoAplicacaoItemFinGeral();
            geral.ItemFinanceiro = cad;
            foreach (string p in c[2].Split('|'))
            {
                string[] pv = p.Split(':');
                LegadoSelecaoDocumento sd = new LegadoSelecaoDocumento();
                sd.Valor = D(pv[0]);
                sd.ValorTotalBruto = D(c[3]);
                sd.DataVencimento = Dt("2026-01-10");
                LegadoAplicacaoItemFinLista lista = new LegadoAplicacaoItemFinLista(sd);
                LegadoAplicacaoItemFin aif = lista.AddItem(cad, ItemFinanceiroAplicar.NaoAplicar, ItemFinanceiroAplicacao.ValorCalculado, 0, 1, false, 0, false);
                aif.ValorItem = D(pv[1]);
                geral.itensLista.Add(aif);
            }
            geral.Valor = D(c[4]);
            List<string> vs = new List<string>();
            List<string> vc = new List<string>();
            foreach (LegadoAplicacaoItemFin aif in geral.itensLista)
            {
                vs.Add(Fmt(aif.ValorItem));
                vc.Add(Fmt(aif.ValorItemCalculo));
            }
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};{6};{7};legado\n", c[0], c[1], c[2], c[3], c[4],
                String.Join("|", vs.ToArray()), String.Join("|", vc.ToArray()), Fmt(geral.Valor));
        }
        Gravar(pasta, "CALC-E5-17-aplicar-valor-item.csv", sb);

        // ---- CALC-E5-18 — total dos itens com comissão ----
        string[][] c18 = {
            // caso, itens (comissao:calculo:v1+v2|...)
            new[] {"so_com_comissao", "true:Somar:10+5.5|true:PercentualSomar:1.25"},
            new[] {"misto", "true:Somar:10+5.5|false:Somar:100|true:Subtrair:3.3"},
            new[] {"desconto", "true:Subtrair:0.1+0.2|true:MultiplicarDiminuir:0.3"},
            new[] {"sem_arredondar", "true:Somar:0.1+0.2|true:Somar:0.3"},
            new[] {"nenhum_com_comissao", "false:Somar:10|false:Subtrair:2"},
        };
        sb = new StringBuilder("caso;itens;esperado;origem\n");
        foreach (string[] c in c18)
        {
            List<LegadoAplicacaoItemFinGeral> lista = new List<LegadoAplicacaoItemFinGeral>();
            foreach (string it in c[1].Split('|'))
            {
                string[] f = it.Split(':');
                LegadoItemFinanceiro cad = Cadastro((f[1] + ",ValorCalculado,NaoAplicar,ValorCalculado,0,1,false,false,Credora," + f[0]).Split(','));
                LegadoAplicacaoItemFinGeral geral = new LegadoAplicacaoItemFinGeral();
                geral.ItemFinanceiro = cad;
                foreach (string v in f[2].Split('+'))
                {
                    LegadoSelecaoDocumento sd = new LegadoSelecaoDocumento();
                    LegadoAplicacaoItemFinLista l = new LegadoAplicacaoItemFinLista(sd);
                    LegadoAplicacaoItemFin aif = l.AddItem(cad, ItemFinanceiroAplicar.NaoAplicar, ItemFinanceiroAplicacao.ValorCalculado, 0, 1, B(f[0]), 0, false);
                    aif.ValorItem = D(v);
                    geral.itensLista.Add(aif);
                }
                lista.Add(geral);
            }
            sb.AppendFormat("{0};{1};{2};legado\n", c[0], c[1], Fmt(LegadoTotalItensFinanceirosComissao(lista)));
        }
        Gravar(pasta, "CALC-E5-18-total-comissao.csv", sb);

        // ---- CALC-E5-23 — contrapartida do rateio ----
        string[][] c23 = {
            // caso, valorForma, valorTotal, parcelas, pagarReceber, idLiquidacao
            new[] {"forma_igual_total", "1000", "1000", "600|400", "Receber", "123"},
            new[] {"forma_parcial", "250", "1000", "600|400", "Pagar", "45"},
            new[] {"tres_parcelas_dizima", "100", "300", "100|100|100", "Receber", "7"},
            new[] {"forma_zero_mantem_parcela", "0", "1000", "600|400", "Receber", "8"},
            new[] {"dizima_um_terco", "333.33", "1000", "333.33|333.33|333.34", "Pagar", "9"},
        };
        sb = new StringBuilder("caso;valorForma;valorTotal;parcelas;pagarReceber;idLiquidacao;esperadoPercentual;esperadoPercentualItem;esperadoValores;esperadoNatureza;esperadoHistorico;origem\n");
        foreach (string[] c in c23)
        {
            double perc = LegadoPercentualFormaPagamento(D(c[1]), D(c[2]));
            List<string> vs = new List<string>();
            foreach (string p in c[3].Split('|'))
                vs.Add(Fmt(LegadoValorParcela(D(p), D(c[1]), perc)));
            PagarReceberTipo pr = (PagarReceberTipo)Enum.Parse(typeof(PagarReceberTipo), c[4]);
            sb.AppendFormat("{0};{1};{2};{3};{4};{5};{6};{7};{8};{9};{10};legado\n", c[0], c[1], c[2], c[3], c[4], c[5],
                perc.ToString("R", CultureInfo.InvariantCulture), Fmt(LegadoPercentualItem(perc)), String.Join("|", vs.ToArray()),
                LegadoNatureza(pr), LegadoHistorico(int.Parse(c[5])));
        }
        Gravar(pasta, "CALC-E5-23-contrapartida-rateio.csv", sb);
    }
}
