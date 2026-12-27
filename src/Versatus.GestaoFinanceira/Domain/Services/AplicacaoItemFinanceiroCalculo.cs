using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.GestaoFinanceira.Domain.ItensFinanceiros;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.Services;

// Origem: gestao.financeira/aplicacaoitemfin.cs, aplicacaoitemfinlista.cs, AplicacaoItemFinGeral.cs,
// AplicacaoItemFinGeralLista.cs, ContraPartidaRateioDoctoFinanceiro.cs e ItemFinanceiroBase.cs
// (projeto_tag_1906) — CALC-E5-12..18 e CALC-E5-23 (E5-T05b), consumidos pela liquidação (E6) e
// pelo estorno (E7).
//
// Transcrição SEM refatorar (Regra 5): a máquina de estados do legado (recalcularItem,
// valorItemAlterado, ultimoValorBase) e a matemática em double são as mesmas, com
// Funcoes.Arredondar = ArredondamentoFinanceiro.Arredondar(double, int). Os valores entram e saem
// em decimal, convertidos como o legado faz ao gravar numeric (Convert.ToDecimal, 15 dígitos).
// O acesso a dados do legado (SelecaoDocumento, Factory, IndiceConversor) vira parâmetro:
// LiquidacaoItemContexto e o conversor de índice.

/// <summary>
/// Dados do cadastro do item financeiro que a aplicação usa (IItemFinanceiro no legado).
/// </summary>
public sealed record ItemFinanceiroCalculoCadastro(
    int IdItemFinanceiro,
    CalculoItemFinanceiro IdCalculo,
    ItemFinanceiroAplicacao IdAplicacao,
    bool Composto,
    bool ConsideraDiasCalculo,
    NaturezaTipo IdNatureza,
    bool AplicarComissao,
    int? IdIndiceEconomico)
{
    /// <summary>ItemFinanceiro.Desconto (ItemFinanceiro.cs:494-503).</summary>
    public bool Desconto =>
        IdCalculo is CalculoItemFinanceiro.Subtrair or CalculoItemFinanceiro.MultiplicarDiminuir
            or CalculoItemFinanceiro.DividirSubtrair or CalculoItemFinanceiro.PercentualSubtrair;

    /// <summary>Monta a partir da entidade do cadastro (FINITEMFINANCEIRO).</summary>
    public static ItemFinanceiroCalculoCadastro De(ItemFinanceiro item) =>
        new(item.IdItemFinanceiro, item.IdCalculo, item.IdAplicacao, item.Composto, item.ConsideraDiasCalculo,
            item.IdNatureza, item.AplicarComissao ?? false, item.IdIndiceEconomico);
}

/// <summary>
/// Conversor de índice usado por RetornarIndiceConvertido (IndiceConversor.ConverterIndice do
/// índice do item para o índice padrão do sistema). Devolve <c>null</c> quando não há cotação na
/// data (DataSemIndiceEconomico), e o legado zera o valor.
/// </summary>
public delegate double? ConversorIndiceItem(double valor, int idIndiceEconomico, DateTime dataIndice);

/// <summary>
/// A parcela em liquidação (ISelecaoDocumento) com o que a aplicação do item lê dela.
/// </summary>
public sealed class LiquidacaoItemContexto
{
    /// <summary>SelecaoDocumento.Valor.</summary>
    public decimal Valor { get; set; }

    /// <summary>SelecaoDocumento.ValorParceladoOriginalDocumento.</summary>
    public decimal ValorParceladoOriginalDocumento { get; set; }

    /// <summary>SelecaoDocumento.DataVencimento.</summary>
    public DateTime DataVencimento { get; set; }

    /// <summary>SelecaoDocumento.DataBaseCalculo (MinValue = não informada).</summary>
    public DateTime DataBaseCalculo { get; set; } = DateTime.MinValue;

    /// <summary>OperacaoDocumento.Data — <c>null</c> quando a parcela não tem operação.</summary>
    public DateTime? DataOperacao { get; set; }

    /// <summary>OperacaoDocumento.Documentos.ValorTotalBruto (usado por AplicarValorItem).</summary>
    public decimal ValorTotalBruto { get; set; }

    /// <summary>AmbienteServidorGlobal.DataSistema.</summary>
    public DateTime DataSistema { get; set; } = DateTime.Today;

    /// <summary>AmbienteServidorGlobal.IndiceEconomicoDefault.IdIndiceEconomico.</summary>
    public int? IdIndiceEconomicoPadrao { get; set; }

    /// <summary>Conversão de índice; obrigatório só quando um item tem índice diferente do padrão.</summary>
    public ConversorIndiceItem? ConversorIndice { get; set; }
}

/// <summary>
/// AplicacaoItemFin — o item financeiro aplicado a uma parcela na liquidação (CALC-E5-12..14).
/// </summary>
public sealed class AplicacaoItemFinanceiro
{
    // ItemFinanceiroBase
    private int _dias;
    private double _valor;
    private ItemFinanceiroAplicar _idAplicar;
    private ItemFinanceiroAplicacao _idAplicacao;
    private double _valorBaseCalculoItem;

    // AplicacaoItemFin
    private bool _valorItemAlterado;
    private double _ultimoValorBase;
    private double _valorItemCalculo;
    private double _valorItemCalculoOriginal;
    private bool _recalcularItem = true;

    internal AplicacaoItemFinanceiroLista? Lista { get; set; }

    /// <summary>Cria a aplicação com os dados do item (CarregarDoctoItemFinanceiro:375-382).</summary>
    public AplicacaoItemFinanceiro(ItemFinanceiroCalculoCadastro itemFinanceiro, ItemFinanceiroAplicar idAplicar,
        ItemFinanceiroAplicacao idAplicacao, int dias, decimal valor, bool aplicarComissao)
    {
        ItemFinanceiro = itemFinanceiro;
        IdAplicar = idAplicar;
        IdAplicacao = idAplicacao;
        Dias = dias;
        Valor = valor;
        AplicarComissao = aplicarComissao;
    }

    /// <summary>O cadastro do item (Lookup ItemFinanceiro).</summary>
    public ItemFinanceiroCalculoCadastro ItemFinanceiro { get; }

    /// <summary>ItemFinanceiroBase.AplicarComissao.</summary>
    public bool AplicarComissao { get; set; }

    /// <summary>A parcela em liquidação da lista proprietária (LiquidacaoDocumento).</summary>
    public LiquidacaoItemContexto? LiquidacaoDocumento => Lista?.LiquidacaoDocumento;

    /// <summary>% / valor do item (Valor:155-170). Negativo é recusado como no legado (ValorForaFaixa).</summary>
    public decimal Valor
    {
        get => SaldoCaixaBancoCalculo.D(_valor);
        set => SetValor((double)value);
    }

    private void SetValor(double value)
    {
        if (_valor.Equals(value))
            return;

        // ItemFinanceiroBase.Valor:314-325
        if (value < 0)
            throw new ArgumentOutOfRangeException(nameof(Valor), "Valor fora da faixa permitida.");
        _valor = value;

        _valorItemAlterado = false;
        DadosAlterados();
    }

    /// <summary>Dias (Dias:175-189). Negativo é recusado como no legado (ValorForaFaixa).</summary>
    public int Dias
    {
        get => _dias;
        set
        {
            if (_dias.Equals(value))
                return;

            if (value < 0)
                throw new ArgumentOutOfRangeException(nameof(Dias), "Valor fora da faixa permitida.");
            _dias = value;
            DadosAlterados();
        }
    }

    /// <summary>IdAplicar (194-208).</summary>
    public ItemFinanceiroAplicar IdAplicar
    {
        get => _idAplicar;
        set
        {
            if (_idAplicar.Equals(value))
                return;

            _idAplicar = value;
            DadosAlterados();
        }
    }

    /// <summary>IdAplicacao (213-227).</summary>
    public ItemFinanceiroAplicacao IdAplicacao
    {
        get => _idAplicacao;
        set
        {
            if (_idAplicacao.Equals(value))
                return;

            _idAplicacao = value;
            DadosAlterados();
        }
    }

    /// <summary>ItemFinanceiroBase.ValorBaseCalculoItem.</summary>
    public decimal ValorBaseCalculoItem
    {
        get => SaldoCaixaBancoCalculo.D(_valorBaseCalculoItem);
        set => _valorBaseCalculoItem = (double)value;
    }

    /// <summary>
    /// CALC-E5-14 — ValorItem (233-258): calcula e devolve o valor absoluto; ao digitar, desconto
    /// fica negativo, o % é zerado e o item deixa de ser recalculado (Q14).
    /// </summary>
    public decimal ValorItem
    {
        get => SaldoCaixaBancoCalculo.D(ValorItemDouble);
        set => SetValorItem((double)value);
    }

    internal double ValorItemDouble
    {
        get
        {
            CalcularItemFinanceiro();
            return Math.Abs(_valorItemCalculo);
        }
    }

    internal void SetValorItem(double value)
    {
        if (ItemFinanceiro.Desconto && value > 0)
            value = -value;

        _valorItemCalculo = value;

        SetValor(0);
        _valorItemAlterado = true;
        DadosAlterados();
    }

    /// <summary>ValorItemCalculo (263-275): o valor com sinal; guarda o original enquanto não digitado.</summary>
    public decimal ValorItemCalculo => SaldoCaixaBancoCalculo.D(ValorItemCalculoDouble);

    internal double ValorItemCalculoDouble
    {
        get
        {
            CalcularItemFinanceiro();

            if (!_valorItemAlterado)
                _valorItemCalculoOriginal = Math.Abs(_valorItemCalculo);

            return _valorItemCalculo;
        }
    }

    /// <summary>ValorItemCalculoOriginal (280-286).</summary>
    public decimal ValorItemCalculoOriginal => SaldoCaixaBancoCalculo.D(_valorItemCalculoOriginal);

    /// <summary>Acrescimo (291-297).</summary>
    public bool Acrescimo => !ItemFinanceiro.Desconto;

    // ---- aplicacaoitemfin.cs:46-58 ----
    private bool RecalcularItem()
    {
        if (_valorItemAlterado)
            return false;

        if (_recalcularItem)
            return true;

        if (!_valorBaseCalculoItem.Equals(_ultimoValorBase))
            return true;

        return false;
    }

    // ---- aplicacaoitemfin.cs:64-68 ----
    private void CalcularItemFinanceiro()
    {
        LiquidacaoItemContexto? sd = LiquidacaoDocumento;
        if (sd != null && sd.DataOperacao.HasValue)
            CalcularItemFinanceiro(sd.DataOperacao.Value);
    }

    /// <summary>CALC-E5-12 — RetornarValorBaseItemFinanceiro (aplicacaoitemfin.cs:83-94).</summary>
    internal double RetornarValorBaseItemFinanceiro(int index, double valorBaseCalculo)
    {
        if (ItemFinanceiro == null)
            return 0;

        LiquidacaoItemContexto sd = LiquidacaoDocumento!;
        if (ItemFinanceiro.IdAplicacao == ItemFinanceiroAplicacao.ValorParcelado &&
           (ItemFinanceiro.IdCalculo == CalculoItemFinanceiro.Somar ||
            ItemFinanceiro.IdCalculo == CalculoItemFinanceiro.Subtrair))
            return ArredondamentoFinanceiro.Arredondar(((double)sd.Valor / (double)sd.ValorParceladoOriginalDocumento) * 100, 2);

        return ArredondamentoFinanceiro.Arredondar((double)sd.Valor, 2);
    }

    /// <summary>ItemFinanceiroBase.SetBaseCalculoItemFinanceiro (425-436).</summary>
    public void SetBaseCalculoItemFinanceiro(int index, decimal valorBaseCalculo, decimal valorAcrescimo, decimal valorDesconto) =>
        SetBaseCalculoItemFinanceiro(index, (double)valorBaseCalculo, (double)valorAcrescimo, (double)valorDesconto);

    internal void SetBaseCalculoItemFinanceiro(int index, double valorBaseCalculo, double valorAcrescimo, double valorDesconto)
    {
        _valorBaseCalculoItem = RetornarValorBaseItemFinanceiro(index, valorBaseCalculo);
        if (IdAplicacao == ItemFinanceiroAplicacao.ValorParcelado || index == 0)
            return;

        if (valorAcrescimo > 0)
            _valorBaseCalculoItem = ArredondamentoFinanceiro.Arredondar(_valorBaseCalculoItem + valorAcrescimo, 2);

        if (valorDesconto > 0)
            _valorBaseCalculoItem = ArredondamentoFinanceiro.Arredondar(_valorBaseCalculoItem - valorDesconto, 2);
    }

    /// <summary>CALC-E5-13 — CalcularItemFinanceiro(dataLiquidacao) (aplicacaoitemfin.cs:402-419).</summary>
    public void CalcularItemFinanceiro(DateTime dataLiquidacao)
    {
        if (!RecalcularItem())
            return;

        DateTime dataVencimento = LiquidacaoDocumento!.DataVencimento;
        if (!AplicarItemFinanceiro(dataVencimento, dataLiquidacao))
            return;

        if (_valorBaseCalculoItem == 0)
            return;

        double valorCalculo = CalcularItem(_valorBaseCalculoItem, Math.Abs((dataVencimento - dataLiquidacao).Days), dataLiquidacao);

        _ultimoValorBase = _valorBaseCalculoItem;
        _valorItemCalculo = ArredondamentoFinanceiro.Arredondar(valorCalculo, 2);
        _recalcularItem = false;
    }

    /// <summary>DadosAlterados (424-430).</summary>
    public void DadosAlterados()
    {
        _recalcularItem = true;
        Lista?.DadosItensAlterados();
    }

    // ---- ItemFinanceiroBase.cs ----

    /// <summary>ItemFinanceiroBase.AplicarItemFinanceiro (397-411).</summary>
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

    // ItemFinanceiroBase.cs:388-392
    private double CalcularItem(double valorBase, int dias, DateTime dataIndice)
    {
        double valorCalculo = ExecutarCalculo(valorBase, ItemFinanceiro.IdCalculo);
        return DefinirValor(valorBase, valorCalculo, dias, dataIndice);
    }

    // ItemFinanceiroBase.cs:59-74 (Valor = o % da aplicação)
    private double ExecutarCalculo(double valorBase, CalculoItemFinanceiro calculo)
    {
        if (calculo == CalculoItemFinanceiro.Somar || calculo == CalculoItemFinanceiro.Subtrair)
            return ArredondamentoFinanceiro.Arredondar((valorBase * _valor) / 100, 2);

        if (calculo == CalculoItemFinanceiro.MultiplicarSomar || calculo == CalculoItemFinanceiro.MultiplicarDiminuir)
            return valorBase * Math.Abs(_valor);

        if (calculo == CalculoItemFinanceiro.DividirSomar || calculo == CalculoItemFinanceiro.DividirSubtrair)
            return valorBase / Math.Abs(_valor);

        if (calculo == CalculoItemFinanceiro.PercentualSomar || calculo == CalculoItemFinanceiro.PercentualSubtrair)
            return valorBase * (Math.Abs(_valor) / 100);

        return 0;
    }

    // ItemFinanceiroBase.cs:79-94
    private int CalcularDias(DateTime dataInicial, DateTime dataFinal)
    {
        if (_idAplicar == ItemFinanceiroAplicar.AntesVencimento)
            return (dataInicial - dataFinal).Days;

        if (_idAplicar == ItemFinanceiroAplicar.DepoisVencimento)
            return (dataFinal - dataInicial).Days;

        return 0;
    }

    // ItemFinanceiroBase.cs:99-110
    private double DefinirValor(double valorBase, double valorCalculo, int dias, DateTime dataIndice)
    {
        ItemFinanceiroCalculoCadastro item = ItemFinanceiro;
        if (item.Desconto)
            valorCalculo = -valorCalculo;

        if (item.Composto && dias > 0)
            valorCalculo = CalcularComposto(valorBase, valorCalculo, dias, item.IdCalculo);

        valorCalculo = ConsiderarDiasParaCalculo(valorCalculo, item, dias);

        return RetornarIndiceConvertido(valorCalculo, dataIndice, item);
    }

    // ItemFinanceiroBase.cs:126-132
    private static double ConsiderarDiasParaCalculo(double valorCalculo, ItemFinanceiroCalculoCadastro item, int dias)
    {
        if (!item.Composto && item.ConsideraDiasCalculo)
            valorCalculo = valorCalculo / (double)30 * dias;

        return valorCalculo;
    }

    // ItemFinanceiroBase.cs:137-158 (valorCalculo não é usado, como no legado)
    private double CalcularComposto(double valorBase, double valorCalculo, int dias, CalculoItemFinanceiro calculo)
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

    // ItemFinanceiroBase.cs:163-187
    private double RetornarIndiceConvertido(double valor, DateTime dataIndice, ItemFinanceiroCalculoCadastro item)
    {
        LiquidacaoItemContexto? sd = LiquidacaoDocumento;
        if (item.IdCalculo == CalculoItemFinanceiro.PercentualSomar ||
            item.IdCalculo == CalculoItemFinanceiro.PercentualSubtrair ||
            item.IdIndiceEconomico == null ||
            item.IdIndiceEconomico.Equals(sd?.IdIndiceEconomicoPadrao))
            return valor;

        ConversorIndiceItem conversor = sd?.ConversorIndice
            ?? throw new InvalidOperationException(
                "Conversor de índice não informado para item financeiro com índice diferente do padrão.");

        return conversor(valor, item.IdIndiceEconomico.Value, dataIndice) ?? 0;
    }
}

/// <summary>
/// AplicacaoItemFinLista — os itens aplicados a uma parcela (CALC-E5-15/16).
/// </summary>
public sealed class AplicacaoItemFinanceiroLista
{
    private readonly List<AplicacaoItemFinanceiro> _itens = new();
    private double _totalDesconto;
    private double _totalAcrescimo;
    private bool _recalcularTotal = true;

    public AplicacaoItemFinanceiroLista(LiquidacaoItemContexto liquidacaoDocumento)
    {
        LiquidacaoDocumento = liquidacaoDocumento;
    }

    /// <summary>A parcela em liquidação.</summary>
    public LiquidacaoItemContexto LiquidacaoDocumento { get; }

    /// <summary>Os itens, na ordem de inclusão.</summary>
    public IReadOnlyList<AplicacaoItemFinanceiro> Itens => _itens;

    /// <summary>
    /// Add(IDoctoItemFinanceiro) / Add(id, valorCalculo, setValorItem) (aplicacaoitemfinlista.cs:183-232):
    /// documento a pagar desliga a comissão (Q16); valorCalculo ≠ 0 vai para ValorItem ou para o %.
    /// </summary>
    public AplicacaoItemFinanceiro Adicionar(AplicacaoItemFinanceiro item, bool documentoPagar,
        decimal valorCalculo = 0, bool setValorItem = false)
    {
        item.Lista = this;
        _itens.Add(item);
        _recalcularTotal = true;

        if (documentoPagar)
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

    /// <summary>Remove (DoRemove + OnListChanged).</summary>
    public bool Remover(AplicacaoItemFinanceiro item)
    {
        bool removido = _itens.Remove(item);
        if (removido)
        {
            item.Lista = null;
            _recalcularTotal = true;
        }
        return removido;
    }

    /// <summary>DadosItensAlterados (256-259).</summary>
    public void DadosItensAlterados() => _recalcularTotal = true;

    /// <summary>TotalDesconto (133-139).</summary>
    public decimal TotalDesconto
    {
        get
        {
            RetornarTotais();
            return SaldoCaixaBancoCalculo.D(_totalDesconto);
        }
    }

    /// <summary>TotalAcrescimo (145-151).</summary>
    public decimal TotalAcrescimo
    {
        get
        {
            RetornarTotais();
            return SaldoCaixaBancoCalculo.D(_totalAcrescimo);
        }
    }

    /// <summary>CALC-E5-16 — TotalItensFinanceiros (157-172): credor soma, devedor subtrai.</summary>
    public decimal TotalItensFinanceiros
    {
        get
        {
            double v = 0;
            foreach (AplicacaoItemFinanceiro aif in _itens)
            {
                ItemFinanceiroCalculoCadastro? itemf = aif.ItemFinanceiro;
                if (itemf == null)
                    continue;

                v += (itemf.IdNatureza == NaturezaTipo.Credora) ? aif.ValorItemDouble : -aif.ValorItemDouble;
            }

            return SaldoCaixaBancoCalculo.D(ArredondamentoFinanceiro.Arredondar(v, 2));
        }
    }

    /// <summary>CALC-E5-15 — RetornarTotais (aplicacaoitemfinlista.cs:54-80).</summary>
    private void RetornarTotais()
    {
        if (!_recalcularTotal)
            return;

        _totalDesconto = 0;
        _totalAcrescimo = 0;
        int index = 0;
        DateTime dataBase = LiquidacaoDocumento.DataBaseCalculo;
        if (dataBase == DateTime.MinValue)
            dataBase = LiquidacaoDocumento.DataSistema;

        foreach (AplicacaoItemFinanceiro item in _itens)
        {
            item.SetBaseCalculoItemFinanceiro(index, (double)LiquidacaoDocumento.Valor, Math.Abs(_totalAcrescimo), Math.Abs(_totalDesconto));
            item.CalcularItemFinanceiro(dataBase);

            if (item.ValorItemCalculoDouble > 0)
                _totalAcrescimo += item.ValorItemDouble;
            else
                _totalDesconto += item.ValorItemDouble;

            index++;
        }

        _recalcularTotal = false;
    }
}

/// <summary>
/// AplicacaoItemFinGeral — um item financeiro somado em todas as parcelas da liquidação
/// (CALC-E5-17). Os itens chegam já ligados às listas das parcelas.
/// </summary>
public sealed class AplicacaoItemFinanceiroGeral
{
    private readonly List<AplicacaoItemFinanceiro> _itensLista = new();

    public AplicacaoItemFinanceiroGeral(ItemFinanceiroCalculoCadastro itemFinanceiro)
    {
        ItemFinanceiro = itemFinanceiro;
    }

    /// <summary>O cadastro do item.</summary>
    public ItemFinanceiroCalculoCadastro ItemFinanceiro { get; }

    /// <summary>Os itens do mesmo cadastro nas parcelas, na ordem das parcelas.</summary>
    public IReadOnlyList<AplicacaoItemFinanceiro> Itens => _itensLista;

    /// <summary>AddItemFinanceiro (267-270).</summary>
    public void AdicionarItemFinanceiro(AplicacaoItemFinanceiro item) => _itensLista.Add(item);

    /// <summary>Valor (203-216): a soma dos ValorItem; ao alterar, distribui a diferença (AplicarValorItem).</summary>
    public decimal Valor
    {
        get => SaldoCaixaBancoCalculo.D(RetornarValorItem());
        set
        {
            double v = (double)value;
            if (RetornarValorItem().Equals(v))
                return;

            AplicarValorItem(v);
        }
    }

    internal double ValorDouble => RetornarValorItem();

    // AplicacaoItemFinGeral.cs:48-55
    private double RetornarValorItem()
    {
        double total = 0;
        foreach (AplicacaoItemFinanceiro item in _itensLista)
            total += item.ValorItemDouble;

        return total;
    }

    /// <summary>CALC-E5-17 — AplicarValorItem (AplicacaoItemFinGeral.cs:61-127).</summary>
    private void AplicarValorItem(double newValor)
    {
        if (newValor == 0)
        {
            foreach (AplicacaoItemFinanceiro item in _itensLista)
                item.SetValorItem(0);

            return;
        }

        double valor = RetornarValorItem();

        // Diferença do valor informado do valor calculado total
        double difTotalItem = ArredondamentoFinanceiro.Arredondar(newValor - valor, 2);

        // Variável controle para saber se a dif. será somada ou subtraída
        bool somar = difTotalItem >= 0;

        // Transformar a dif em valor absoluto para os cálculos abaixo
        difTotalItem = Math.Abs(difTotalItem);

        double difAplicada = 0;
        int count = _itensLista.Count;
        for (int i = 0; i < count; i++)
        {
            AplicacaoItemFinanceiro aif = _itensLista[i];
            LiquidacaoItemContexto sd = aif.LiquidacaoDocumento!;

            bool ultimo = i == (count - 1);
            double valorItem = aif.ValorItemDouble;

            double p = 0;
            double pv = 0;

            // Caso não for última parcela, calcular a proporção do item financeiro para cada parcela
            if (!ultimo)
            {
                if (valorItem == 0)
                    p = (double)sd.Valor / (double)sd.ValorTotalBruto;
                else
                    p = valorItem / valor;

                pv = ArredondamentoFinanceiro.Arredondar(difTotalItem * p, 2);
            }

            // Calcular a diferença entre o total item financeiro com o calculado prop. por parcela
            double difParcela = difTotalItem - difAplicada;

            // Verificar qual valor será somado à parcela, se é a proporção calculada
            double valorItemFinancerioParcela = pv;

            // Ou caso for última parcela a ser lida ou prop. calculada > dif. calculada
            if (ultimo || (pv > difParcela))
                valorItemFinancerioParcela = difParcela;

            // Verifica se o valor prop. calculado do item financeiro será somado ou subtraído
            valorItem = somar ? (valorItem + valorItemFinancerioParcela) : (valorItem - valorItemFinancerioParcela);
            aif.SetValorItem(valorItem);

            if (pv > difParcela)
                break;

            difAplicada += pv;
        }
    }
}

/// <summary>Cálculos estáticos da aplicação geral e da contrapartida do rateio.</summary>
public static class AplicacaoItemFinanceiroCalculo
{
    /// <summary>
    /// CALC-E5-18 — AplicacaoItemFinGeralLista.TotalItensFinanceirosComissao (114-135): só itens com
    /// AplicarComissao no cadastro; desconto subtrai; sem arredondamento.
    /// </summary>
    public static decimal TotalItensFinanceirosComissao(IEnumerable<AplicacaoItemFinanceiroGeral> itens)
    {
        double total = 0;
        foreach (AplicacaoItemFinanceiroGeral aifg in itens)
        {
            ItemFinanceiroCalculoCadastro? ifn = aifg.ItemFinanceiro;
            if (ifn == null)
                continue;

            if (!ifn.AplicarComissao)
                continue;

            if (ifn.Desconto)
                total -= aifg.ValorDouble;
            else
                total += aifg.ValorDouble;
        }

        return SaldoCaixaBancoCalculo.D(total);
    }

    /// <summary>
    /// CALC-E5-23 — ContraPartidaRateioDoctoFinanceiro.Processar:270: percentual da forma de pagamento
    /// na liquidação (lefo.Valor / le.ValorTotal), em double e sem arredondar.
    /// </summary>
    public static double PercentualFormaPagamento(decimal valorForma, decimal valorTotalLiquidacao) =>
        (double)valorForma / (double)valorTotalLiquidacao;

    /// <summary>CALC-E5-23 — SetPercentual do item de rateio (159-170): percentual × 100.</summary>
    public static decimal PercentualItemRateio(double percentualFormaPagamento) =>
        SaldoCaixaBancoCalculo.D(percentualFormaPagamento * 100);

    /// <summary>
    /// CALC-E5-23 — AplicarContraPartidaRateioDocumentos (183-191): o valor de cada parcela é
    /// ValorParcela, multiplicado pelo percentual quando a forma tem valor.
    /// </summary>
    public static decimal ValorContraPartidaParcela(decimal valorParcela, decimal valorContraPartida, double percentualFormaPagamento)
    {
        double valor = (double)valorParcela;
        if ((double)valorContraPartida > 0)
            valor *= percentualFormaPagamento;

        return SaldoCaixaBancoCalculo.D(valor);
    }

    /// <summary>CALC-E5-23 — IdNatureza (127-135): documento a pagar → Credora; senão Devedora.</summary>
    public static NaturezaTipo NaturezaContraPartida(PagarReceberTipo pagarReceber) =>
        pagarReceber == PagarReceberTipo.Pagar ? NaturezaTipo.Credora : NaturezaTipo.Devedora;

    /// <summary>CALC-E5-23 — Historico (96-106), com o texto do legado.</summary>
    public static string HistoricoContraPartida(int idLiquidacaoEstorno) =>
        string.Format("Lançamento de contra partida feito pela liquidação {0}, por utilizar a forma de pagamento cartão.", idLiquidacaoEstorno);
}
