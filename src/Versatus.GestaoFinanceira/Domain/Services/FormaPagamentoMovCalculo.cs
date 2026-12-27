using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.GestaoFinanceira.Domain.Movimentos.Formas;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.Services;

// Cálculo do valor das formas de pagamento de movimento (E5-T04c1) — transcrição sem refatorar (Regra 5) de:
//   FormaMovInfo.RetornarValor/DefinirValor (FormaMovInfo.cs:122-142, CALC-E5-11) e as sobrescritas de
//   FormaMovInfoChequeCliente/ChequeEmpresa (RetornarValor = total dos cheques; DefinirValor = 0) e
//   FormaMovInfoCredito (troco não limita ao disponível);
//   FormaPagamentoMov.Valor (get/set, formapagamentomov.cs:280-296), SetValorFormaPagto (228-232),
//   SetValorDefaultFormaPagto (474-491); FormaPagamentoMovLista.Total (335-345);
//   TrocoDinheiro.Valor (TrocoDinheiro.cs:58-75, CALC-E5-09). Golden de CALC-E5-09..11 na E5-T05.
public static class FormaPagamentoMovCalculo
{
    /// <summary>FormaPagamentoMov.Valor (get): sem dados da forma = 0; senão FormaMovInfo.RetornarValor(valor).</summary>
    public static decimal Valor(FormaPagamentoMov forma)
        => forma.FormaInfo is null ? 0m : RetornarValor(forma.FormaInfo, forma.ValorInformado);

    /// <summary>FormaMovInfo.RetornarValor: os cheques devolvem o total dos cheques quando há algum.</summary>
    public static decimal RetornarValor(FormaMovInfo info, decimal valor)
    {
        if (info is FormaMovInfoCheque cheque && cheque.Cheques.Count > 0)
            return TotalCheques(cheque);

        return valor;
    }

    /// <summary>
    /// FormaMovInfo.DefinirValor (CALC-E5-11) com as sobrescritas: cheque sempre 0 (o valor vem dos cheques);
    /// crédito em troco desliga o limite antes de aplicar (FormaMovInfoCredito.DefinirValor:132-136).
    /// </summary>
    public static decimal DefinirValor(FormaMovInfo info, decimal valor)
    {
        if (info is FormaMovInfoCheque)
            valor = 0m;

        if (info is FormaMovInfoCredito credito)
            credito.LimitarValorDisponivel = credito.TipoEntrada == ModoEntrada.Troco ? false : credito.LimitarValorDisponivel;

        if (info.LimitarValorDisponivel)
        {
            if (info.ValorDisponivel <= 0)
                return 0m;

            if (valor > info.ValorDisponivel)
                valor = info.ValorDisponivel;
        }

        return valor;
    }

    /// <summary>
    /// FormaPagamentoMov.Valor (set): igual ao atual não faz nada; senão SetValorFormaPagto — só com os dados da
    /// forma o valor muda (sem eles, o valor guardado fica como está).
    /// </summary>
    public static void DefinirValor(FormaPagamentoMov forma, decimal valor)
    {
        if (Valor(forma) == valor)
            return;

        SetValorFormaPagto(forma, valor);
    }

    /// <summary>SetValorFormaPagto: valor = formaInfo.DefinirValor(valorForma), só com formaInfo.</summary>
    public static void SetValorFormaPagto(FormaPagamentoMov forma, decimal valorForma)
    {
        if (forma.FormaInfo is not null)
            forma.ValorInformado = DefinirValor(forma.FormaInfo, valorForma);
    }

    /// <summary>
    /// SetValorDefaultFormaPagto: cheques não recebem valor padrão; o crédito sem disponível também não, e com
    /// disponível fica limitado a ele; os demais recebem o saldo pelo setter de Valor.
    /// </summary>
    public static void SetValorDefaultFormaPagto(FormaPagamentoMov forma, decimal saldo)
    {
        var tipo = forma.FormaTipo;
        if (tipo == FormaPagtoTipo.ChequeEmpresa || tipo == FormaPagtoTipo.ChequeCliente)
            return;

        if (tipo == FormaPagtoTipo.Credito)
        {
            // No legado o cast (IFormaMovInfoCredito)this.formaInfo lança sem os dados do crédito.
            if (forma.FormaInfo is not FormaMovInfoCredito fmc)
                return;

            var saldoDisponivel = fmc.ValorDisponivel;
            if (saldoDisponivel <= 0)
                return;

            saldo = (saldo > fmc.ValorDisponivel) ? fmc.ValorDisponivel : saldo;
        }

        DefinirValor(forma, saldo);
    }

    /// <summary>FormaPagamentoMovLista.Total: soma de Valor das formas.</summary>
    public static decimal Total(IEnumerable<FormaPagamentoMov> formas)
    {
        decimal total = 0m;
        foreach (var item in formas)
            total += Valor(item);

        return total;
    }

    /// <summary>ChequeLista.Total: soma do valor dos cheques.</summary>
    public static decimal TotalCheques(FormaMovInfoCheque info)
    {
        decimal total = 0m;
        foreach (var ch in info.Cheques)
            total += ch.Valor;

        return total;
    }

    /// <summary>
    /// TrocoDinheiro.Valor (CALC-E5-09): fora de uma liquidação, 0. Com a liquidação,
    /// v = Arredondar(total das formas − total da liquidação, 2); v &lt;= 0 → 0; senão Arredondar(v − total do troco, 2).
    /// </summary>
    /// <param name="totalFormasLiquidacao">ILiquidacao.FormasPagamento.Total; null quando o controlador não é uma liquidação.</param>
    /// <param name="totalLiquidacao">ILiquidacao.Total.</param>
    /// <param name="totalTroco">TrocoFormaLista.Total (as outras formas do troco).</param>
    /// <remarks>
    /// Conta em <c>double</c>, como o legado (mesma decisão do E4 — ArredondamentoFinanceiro): a golden
    /// CALC-E5-09 mostrou que 100 − 99,995 dá 0,00 no legado e 0,01 em decimal. Com troco já informado maior
    /// que a diferença o resultado é negativo, como no legado (golden troco_maior_que_diferenca).
    /// </remarks>
    public static decimal CalcularValorTroco(decimal? totalFormasLiquidacao, decimal totalLiquidacao, decimal totalTroco)
    {
        double v = 0;

        if (totalFormasLiquidacao is decimal totalFormas)
            v = ArredondamentoFinanceiro.Arredondar((double)totalFormas - (double)totalLiquidacao, 2);

        if (v <= 0)
            return 0m;

        return Convert.ToDecimal(ArredondamentoFinanceiro.Arredondar(v - (double)totalTroco, 2));
    }

    /// <summary>
    /// FormaMovInfoAbatimento.SetValorDisponivel (FormaMovInfoAbatimento.cs:35-44, CALC-E5-10) com documento:
    /// Arredondar(Valor − ValorLiquidado − ValorCancelado, 2), em <c>double</c> como o legado (golden CALC-E5-10).
    /// Valores anuláveis lidos pelo double do legado: NULL = 0.
    /// </summary>
    public static decimal DisponivelAbatimento(decimal valor, decimal? valorLiquidado, decimal? valorCancelado)
        => Convert.ToDecimal(ArredondamentoFinanceiro.Arredondar(
            (double)valor - (double)(valorLiquidado ?? 0m) - (double)(valorCancelado ?? 0m), 2));

    /// <summary>
    /// FormaPagamentoMovLista.ChequesRecebido: os cheques das formas ChequeCliente (formas sem id ficam de fora).
    /// </summary>
    public static IReadOnlyList<ChequeForma> ChequesRecebido(IEnumerable<FormaPagamentoMov> formas)
    {
        var cheques = new List<ChequeForma>();
        foreach (var fpm in formas)
        {
            if (fpm.IdFormaPagamento == 0)
                continue;

            if (fpm.FormaTipo != FormaPagtoTipo.ChequeCliente)
                continue;

            if (fpm.FormaInfo is FormaMovInfoCheque info)
                cheques.AddRange(info.Cheques);
        }

        return cheques;
    }
}
