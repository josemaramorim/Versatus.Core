using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.GestaoFinanceira.Domain.Bancos;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.Services;

// Motor do saldo do caixa/banco (E5-T05a) — transcrição sem refatorar (Regra 5) de:
//   MovimentoFinanceiro.cs: ValorCalculoSaldo (1634, CALC-E5-01), ValorMovtoConciliacao (1704, CALC-E5-02),
//     ValidarControleSaldo (1958, CALC-E5-03) e ExecutarExcluirSaldo (483);
//   acesso.global/Saldo/Helpers/SaldoCaixaHelper.cs: GetObjetoIds (708), CalcularValores (535, CALC-E5-04),
//     CalcularSaldos (579, CALC-E5-05), InsertSaldo (760, CALC-E5-06) e o recálculo (825-1222, CALC-E5-08);
//   SaldoHelperBase.GetGrupos (391) + SaldoTransacao/SaldoItem (acumulação por transação, CALC-E5-07);
//   aplicativo.gestao.financeira/FConciliacaoBancaria.cs: UpdateTotalConciliacao (427, CALC-E5-24).
// Paridade: tests/.../E5/Parity (golden origem=legado — specs/modulos/MOD-05/golden/legado/GeradorGoldenE5.cs).
//
// As contas são em double, como no legado (mesma decisão do E4, ArredondamentoFinanceiro): a golden mostrou que
// 100 − 99,995 dá 0,00 no legado e 0,01 em decimal. Entrada e saída continuam decimal (Convert.ToDecimal, 15 dígitos,
// como o numeric que o legado grava).
//
// O que vai ao banco (UPDATE/INSERT por item, ZerarSaldoFinanceiro, os dois SQL do recálculo e o cheque pendente)
// é do handler/repositório da E5-T06. Ali os valores vão por parâmetro do SQL, sem texto: a notação científica do
// legado (GetValorDb, "1E-05" — DÚVIDA-E5-4) não existe no novo, e a golden CALC-E5-07 prova que o valor é o mesmo.

/// <summary>Tipos de saldo do SaldoCaixaHelper (SaldoCaixaTipo, 31-37).</summary>
public enum SaldoCaixaTipo
{
    /// <summary>FINCAIXABANCO.SALDO (sem data).</summary>
    Caixa,

    /// <summary>FINCONTABANCARIA: CREDITOPENDENTE / DEBITOPENDENTE / CHEQUEPENDENTE (sem data).</summary>
    ContaBanco,

    /// <summary>FINSALDOCAIXABANCO por DATASALDO: TOTALCREDITO / TOTALDEBITO e SALDOANTERIOR das datas seguintes.</summary>
    SaldoCaixa,

    /// <summary>FINSALDOCAIXABANCO por DATASALDO: os totais conciliados e SALDOANTERIORCONCILIADO das datas seguintes.</summary>
    Conciliacao
}

/// <summary>
/// Um item de saldo do movimento (SaldoCaixaSaldoInfo). <see cref="Id"/> é a chave do legado
/// ("tipo;filial;caixa" + ";dd/MM/yyyy", SaldoCaixaHelper.GetItemId + SaldoItemInfo.Id): dois movimentos com o mesmo
/// id na mesma transação somam no mesmo item.
/// </summary>
public sealed record ItemSaldoCaixa(SaldoCaixaTipo Tipo, int IdFilial, int IdCaixaBanco, DateTime Data)
{
    public string Id => $"{(int)Tipo};{IdFilial};{IdCaixaBanco};{Data.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture)}";

    /// <summary>Campo de data do item (GetCampoData): só os dois tipos de FINSALDOCAIXABANCO têm DATASALDO.</summary>
    public bool TemData => Tipo is SaldoCaixaTipo.SaldoCaixa or SaldoCaixaTipo.Conciliacao;

    /// <summary>Tabela do item (GetTabela).</summary>
    public string Tabela => Tipo switch
    {
        SaldoCaixaTipo.Caixa => "FINCAIXABANCO",
        SaldoCaixaTipo.ContaBanco => "FINCONTABANCARIA",
        _ => "FINSALDOCAIXABANCO"
    };
}

/// <summary>
/// Estado de controle do saldo que o legado guarda em campos do MovimentoFinanceiro, fora das colunas:
/// valorCarregado / conciliadoCarregado (lidos na carga, 129-130; 0/false no objeto novo), as duas marcas
/// executarSaldo* e dataConciliacaoAnterior (só a conciliação, PersistirConciliacao:2039, preenche).
/// </summary>
public sealed class ControleSaldoMovimento
{
    public decimal ValorCarregado { get; set; }
    public bool ConciliadoCarregado { get; set; }
    public bool ExecutarSaldoFinanceiro { get; set; }
    public bool ExecutarSaldoConciliado { get; set; }
    public DateTime? DataConciliacaoAnterior { get; set; }

    /// <summary>Objeto novo: nada carregado.</summary>
    public static ControleSaldoMovimento Novo() => new();

    /// <summary>Movimento lido do banco (MovimentoFinanceiro.cs:129-130).</summary>
    public static ControleSaldoMovimento Carregado(MovimentoFinanceiro movimento) =>
        new() { ValorCarregado = movimento.Valor, ConciliadoCarregado = movimento.Conciliado };
}

/// <summary>Dados do movimento que entram nos valores de um item (CalcularValores / CalcularSaldos).</summary>
public sealed record MovimentoSaldo(NaturezaTipo Natureza, SituacaoMovimento Situacao, bool Conciliado, decimal ValorCalculoSaldo, bool Cheque);

public static class SaldoCaixaBancoCalculo
{
    // Nomes das colunas = nomes das propriedades do legado (o SQL do SaldoItem usa o nome da propriedade).
    public const string Saldo = "SALDO";
    public const string CreditoPendente = "CREDITOPENDENTE";
    public const string DebitoPendente = "DEBITOPENDENTE";
    public const string ChequePendente = "CHEQUEPENDENTE";
    public const string TotalCredito = "TOTALCREDITO";
    public const string TotalDebito = "TOTALDEBITO";
    public const string TotalCreditoConciliado = "TOTALCREDITOCONCILIADO";
    public const string TotalDebitoConciliado = "TOTALDEBITOCONCILIADO";
    public const string SaldoAnterior = "SALDOANTERIOR";
    public const string SaldoAnteriorConciliado = "SALDOANTERIORCONCILIADO";

    /// <summary>CALC-E5-01 — ValorCalculoSaldo: Arredondar(Valor − valorCarregado, 2).</summary>
    public static decimal ValorCalculoSaldo(decimal valor, decimal valorCarregado)
        => Convert.ToDecimal(ArredondamentoFinanceiro.Arredondar((double)valor - (double)valorCarregado, 2));

    public static decimal ValorCalculoSaldo(MovimentoFinanceiro movimento, ControleSaldoMovimento controle)
        => ValorCalculoSaldo(movimento.Valor, controle.ValorCarregado);

    /// <summary>CALC-E5-02 — ValorMovtoConciliacao: devedora = −Valor; credora = Valor.</summary>
    public static decimal ValorMovtoConciliacao(NaturezaTipo natureza, decimal valor)
        => natureza == NaturezaTipo.Devedora ? -valor : valor;

    /// <summary>
    /// CALC-E5-03 — ValidarControleSaldo (1958-1982), chamado ao gravar com o conciliadoCarregado do objeto.
    /// Comportamentos preservados: redução de valor num movimento gravado não marca nada (Q2, DÚVIDA-E5-3 — o
    /// saldo só volta a bater no recálculo); mudança que arredonda a 0 também não; e, havendo marca com
    /// ValorCalculoSaldo = 0, o valor carregado zera para o item levar o valor inteiro (Q3).
    /// </summary>
    public static void ValidarControleSaldo(MovimentoFinanceiro movimento, ControleSaldoMovimento controle, bool persistido)
    {
        // Caso registro novo ou movimento está cancelado gerar saldo financeiro
        if (!persistido || movimento.IdSituacao == SituacaoMovimento.Cancelado)
            controle.ExecutarSaldoFinanceiro = true;

        // Saldo conciliado: o conciliado carregado é diferente do estado atual
        if (movimento.Conciliado != controle.ConciliadoCarregado)
            controle.ExecutarSaldoConciliado = true;

        if (persistido && ValorCalculoSaldo(movimento, controle) > 0)
        {
            // Se o valor foi alterado, executa os dois cálculos
            controle.ExecutarSaldoFinanceiro = true;

            if (movimento.Conciliado)
                controle.ExecutarSaldoConciliado = true;
        }

        // Garantindo que haja sempre um valor a ser calculado, caso ele esteja zerado
        if (ValorCalculoSaldo(movimento, controle) == 0 && (controle.ExecutarSaldoFinanceiro || controle.ExecutarSaldoConciliado))
            controle.ValorCarregado = 0m;
    }

    /// <summary>ExecutarExcluirSaldo (483-497) sem o SaldoManager: marca o financeiro, o conciliado se conciliado, e zera o carregado.</summary>
    public static void ExecutarExcluirSaldo(MovimentoFinanceiro movimento, ControleSaldoMovimento controle)
    {
        controle.ExecutarSaldoFinanceiro = true;

        if (movimento.Conciliado)
            controle.ExecutarSaldoConciliado = true;

        controle.ValorCarregado = 0m;
    }

    /// <summary>Limpa as marcas depois de gravar e passa o estado atual a "carregado" (MovimentoFinanceiro.cs:208-213).</summary>
    public static void ConcluirGravacao(MovimentoFinanceiro movimento, ControleSaldoMovimento controle)
    {
        controle.ConciliadoCarregado = movimento.Conciliado;
        controle.ValorCarregado = movimento.Valor;
        controle.ExecutarSaldoFinanceiro = false;
        controle.ExecutarSaldoConciliado = false;
    }

    /// <summary>
    /// GetObjetoIds (708-755): os itens de saldo do movimento conforme as marcas. <paramref name="operacaoBanco"/> =
    /// operação do tipo Banco; <paramref name="lancaConciliado"/> = OperacaoBanco.LancaConciliado.
    /// A data da conciliação é DataConciliacao (conciliado) ou DataConciliacaoAnterior (desconciliado); sem essa data
    /// o legado usa DateTime.MinValue, e aqui também (comportamento preservado Q27).
    /// </summary>
    public static IReadOnlyList<ItemSaldoCaixa> ObterItens(MovimentoFinanceiro movimento, ControleSaldoMovimento controle,
        bool operacaoBanco, bool lancaConciliado)
    {
        var l = new List<ItemSaldoCaixa>();

        if (controle.ExecutarSaldoFinanceiro)
        {
            // Registro novo ou cancelamento: o saldo atual e o saldo diário do caixa sempre são calculados
            l.Add(new ItemSaldoCaixa(SaldoCaixaTipo.Caixa, movimento.IdFilial, movimento.IdCaixaBanco, movimento.DataMovimento));
            l.Add(new ItemSaldoCaixa(SaldoCaixaTipo.SaldoCaixa, movimento.IdFilial, movimento.IdCaixaBanco, movimento.DataMovimento));

            // Sem conciliação deste registro, movimenta os pendentes da conta bancária
            if (operacaoBanco && !controle.ExecutarSaldoConciliado)
                l.Add(new ItemSaldoCaixa(SaldoCaixaTipo.ContaBanco, movimento.IdFilial, movimento.IdCaixaBanco, movimento.DataMovimento));
        }

        if (controle.ExecutarSaldoConciliado)
        {
            var dataConciliacao = (movimento.Conciliado ? movimento.DataConciliacao : controle.DataConciliacaoAnterior) ?? DateTime.MinValue;
            l.Add(new ItemSaldoCaixa(SaldoCaixaTipo.Conciliacao, movimento.IdFilial, movimento.IdCaixaBanco, dataConciliacao));

            // Lançamento que não entrou conciliado: tira (ou devolve) dos pendentes da conta bancária
            if (operacaoBanco && !lancaConciliado)
                l.Add(new ItemSaldoCaixa(SaldoCaixaTipo.ContaBanco, movimento.IdFilial, movimento.IdCaixaBanco, movimento.DataMovimento));
        }

        return l;
    }

    // GetCalculoValor (499-502): cancelado inverte o sinal
    private static double CalculoValor(MovimentoSaldo mf)
        => mf.Situacao == SituacaoMovimento.Normal ? (double)mf.ValorCalculoSaldo : -(double)mf.ValorCalculoSaldo;

    // GetSaldoValor (488-494): o cálculo com o sinal da natureza
    private static double SaldoValor(MovimentoSaldo mf)
        => CalculoValor(mf) * (mf.Natureza == NaturezaTipo.Credora ? 1 : -1);

    /// <summary>
    /// CALC-E5-04 — CalcularValores (535-573): valores do próprio item; <paramref name="index"/> = 1 ao adicionar e −1
    /// ao subtrair. Comportamento preservado (Q28): o item Caixa não olha a situação — um movimento cancelado soma no
    /// FINCAIXABANCO.SALDO com o sinal da natureza, enquanto o saldo diário (SaldoCaixa) inverte.
    /// </summary>
    public static IReadOnlyDictionary<string, decimal> CalcularValores(SaldoCaixaTipo tipo, MovimentoSaldo mf, int index)
    {
        var h = new Dictionary<string, decimal>();
        double v = (double)mf.ValorCalculoSaldo;

        if (tipo == SaldoCaixaTipo.Caixa)
        {
            h[Saldo] = D((mf.Natureza == NaturezaTipo.Credora ? v : -v) * index);
            return h;
        }

        if (tipo == SaldoCaixaTipo.ContaBanco)
        {
            // Os campos da conta bancária só se movem quando a operação não lança conciliado: ao informar o valor
            // ele soma e, ao conciliar, sai (GetContaBancariaProp / GetContaBancariaValor)
            double valor = !mf.Conciliado ? v : -v;
            h[mf.Natureza == NaturezaTipo.Credora ? CreditoPendente : DebitoPendente] = D(valor * index);

            if (mf.Cheque)
                h[ChequePendente] = D(valor * index);

            return h;
        }

        if (tipo == SaldoCaixaTipo.SaldoCaixa)
        {
            h[mf.Natureza == NaturezaTipo.Credora ? TotalCredito : TotalDebito] = D(CalculoValor(mf) * index);
            return h;
        }

        // Conciliacao (GetSaldoConciliadoProp / GetCalculoConciliadoValor)
        double c = CalculoValor(mf);
        h[mf.Natureza == NaturezaTipo.Credora ? TotalCreditoConciliado : TotalDebitoConciliado] = D((mf.Conciliado ? c : -c) * index);
        return h;
    }

    /// <summary>CALC-E5-05 — CalcularSaldos (579-601): o que muda nas datas POSTERIORES à do item; null para Caixa/ContaBanco.</summary>
    public static IReadOnlyDictionary<string, decimal>? CalcularSaldos(SaldoCaixaTipo tipo, MovimentoSaldo mf, int index)
    {
        if (tipo == SaldoCaixaTipo.SaldoCaixa)
            return new Dictionary<string, decimal> { [SaldoAnterior] = D(SaldoValor(mf) * index) };

        if (tipo == SaldoCaixaTipo.Conciliacao)
        {
            double valor = SaldoValor(mf);
            return new Dictionary<string, decimal> { [SaldoAnteriorConciliado] = D((mf.Conciliado ? valor : -valor) * index) };
        }

        return null;
    }

    /// <summary>
    /// CALC-E5-06 — InsertSaldo (760-776): a linha nova de FINSALDOCAIXABANCO da data do item. O saldo anterior vem
    /// do Saldo / SaldoConciliado (CALC-E3-01/02) da última linha com data menor; sem linha anterior, 0. Os totais
    /// nascem 0 e a linha não conferida.
    /// </summary>
    public static SaldoCaixaBanco NovaLinha(ItemSaldoCaixa item, SaldoCaixaBanco? anterior) => new()
    {
        IdCaixaBanco = item.IdCaixaBanco,
        IdFilial = item.IdFilial,
        DataSaldo = item.Data,
        SaldoAnterior = anterior is null ? 0m : SaldoCalculadora.Saldo(anterior),
        SaldoAnteriorConciliado = anterior is null ? 0m : SaldoCalculadora.SaldoConciliado(anterior),
        TotalCredito = 0m,
        TotalDebito = 0m,
        TotalCreditoConciliado = 0m,
        TotalDebitoConciliado = 0m,
        Conferido = false
    };

    /// <summary>CALC-E5-24 — UpdateTotalConciliacao (427-453): saldo anterior, marcados, total e novo saldo, arredondados depois da soma.</summary>
    public static TotalConciliacao CalcularTotalConciliacao(decimal saldoAnterior, IEnumerable<(bool Marcado, decimal ValorMovtoConciliacao)> linhas)
    {
        var lista = linhas.ToList();
        int qtdeMarcada = lista.Count(p => p.Marcado);
        double totalMarcado = lista.Where(p => p.Marcado).Sum(p => (double)p.ValorMovtoConciliacao);
        double anterior = (double)saldoAnterior;
        double novoSaldo = anterior + totalMarcado;

        return new TotalConciliacao(
            D(ArredondamentoFinanceiro.Arredondar(anterior, 2)),
            qtdeMarcada,
            D(ArredondamentoFinanceiro.Arredondar(totalMarcado, 2)),
            D(ArredondamentoFinanceiro.Arredondar(novoSaldo, 2)));
    }

    internal static decimal D(double v) => Convert.ToDecimal(v);
}

/// <summary>Totais da tela de conciliação (CALC-E5-24).</summary>
public sealed record TotalConciliacao(decimal SaldoAnterior, int QtdeMarcada, decimal TotalMarcado, decimal NovoSaldo);

/// <summary>
/// CALC-E5-07 — acumulação dos itens de saldo de uma transação (SaldoTransacao / SaldoTransacaoItem / SaldoItem).
/// Cada movimento gravado ou excluído entra com <see cref="Registrar"/>; itens com o mesmo <see cref="ItemSaldoCaixa.Id"/>
/// somam coluna a coluna com Arredondar(a + b, 8) — subtrair também soma, porque os valores já vêm com o sinal.
/// No fim da transação o handler (E5-T06) aplica cada item na ordem em que entrou: UPDATE da data (ou INSERT da
/// linha nova, CALC-E5-06) com os valores e UPDATE das datas posteriores com os saldos.
/// </summary>
public sealed class AcumuladorSaldoCaixa
{
    private readonly Dictionary<string, ItemAcumulado> itens = new();
    private readonly List<ItemAcumulado> ordem = new();

    public IReadOnlyList<ItemAcumulado> Itens => ordem;

    /// <summary>
    /// SaldoManager.AdicionarSaldo (index 1) / SubtrairSaldo (index −1): os itens do movimento (GetGrupos) e os valores
    /// de cada um. Chamar depois de <see cref="SaldoCaixaBancoCalculo.ValidarControleSaldo"/> ou
    /// <see cref="SaldoCaixaBancoCalculo.ExecutarExcluirSaldo"/>.
    /// </summary>
    public void Registrar(MovimentoFinanceiro movimento, ControleSaldoMovimento controle, bool operacaoBanco, bool cheque,
        bool lancaConciliado, int index)
    {
        var mf = new MovimentoSaldo(movimento.IdNatureza, movimento.IdSituacao, movimento.Conciliado,
            SaldoCaixaBancoCalculo.ValorCalculoSaldo(movimento, controle), cheque);

        foreach (var item in SaldoCaixaBancoCalculo.ObterItens(movimento, controle, operacaoBanco, lancaConciliado))
            Adicionar(item, SaldoCaixaBancoCalculo.CalcularValores(item.Tipo, mf, index), SaldoCaixaBancoCalculo.CalcularSaldos(item.Tipo, mf, index));
    }

    /// <summary>SaldoTransacao.AddSaldoItem + AdicionarValores/AdicionarSaldos: o primeiro item com o id fica; os valores somam.</summary>
    public void Adicionar(ItemSaldoCaixa item, IReadOnlyDictionary<string, decimal>? valores, IReadOnlyDictionary<string, decimal>? saldos)
    {
        if (!itens.TryGetValue(item.Id, out var acumulado))
        {
            acumulado = new ItemAcumulado(item);
            itens.Add(item.Id, acumulado);
            ordem.Add(acumulado);
        }

        Somar(acumulado.Valores, valores);
        Somar(acumulado.Saldos, saldos);
    }

    // SaldoTransacaoItem.Adicionar / Subtrair (295-327)
    private static void Somar(Dictionary<string, decimal> atual, IReadOnlyDictionary<string, decimal>? nova)
    {
        if (nova is null)
            return;

        foreach (var (s, v) in nova)
        {
            if (atual.TryGetValue(s, out var a))
                atual[s] = SaldoCaixaBancoCalculo.D(ArredondamentoFinanceiro.Arredondar((double)a + (double)v, 8));
            else
                atual[s] = v;
        }
    }
}

/// <summary>Um item da transação com os valores da data (<see cref="Valores"/>) e das datas posteriores (<see cref="Saldos"/>).</summary>
public sealed class ItemAcumulado(ItemSaldoCaixa item)
{
    public ItemSaldoCaixa Item { get; } = item;
    public Dictionary<string, decimal> Valores { get; } = new();
    public Dictionary<string, decimal> Saldos { get; } = new();
}
