using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Domain.ItensFinanceiros;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.Services;

/// <summary>
/// Regras do cadastro do item financeiro, puras (sem banco). Origem (legado):
/// <c>ItemFinanceiro.cs</c> (<c>Validate</c> 82-113, setters <c>Valor</c> 302-321 e <c>IdAplicar</c> 423-438),
/// <c>ItemFinanceiroBase.cs</c> (setters <c>Dias</c> 270-286 e <c>Valor</c> 309-327, <c>ValidarItemFinanceiro</c> 213-228)
/// e <c>ItemFinanceiroOperacao.cs</c> (<c>Validate</c> 70-77, <c>ValidarOperacaoUnica</c> 104-116, setter <c>IdOperacao</c> 160-182).
/// Matriz: <c>specs/modulos/MOD-05/matriz-rtv.md#E5</c> — VAL-E5-51..57 e VAL-E1-11.
/// </summary>
public static class ItemFinanceiroValidador
{
    public const string MsgPadraoSemValor = "Ao MARCAR a opção 'Padrão', deve ser informado valor.";                                      // VAL-E5-51
    public const string MsgCalculoSemValor = "Para o tipo de cálculo '{0}', deve ser informado valor.";                                    // VAL-E5-52
    public const string MsgAplicacaoInvalida = "Para o tipo de cálculo '{0}', deve ser informado o tipo aplicação DIFERENTE de ({1}).";      // VAL-E5-53
    public const string MsgClasseObrigatoria = "Deve ser informada a classe para a disponibilidade do item financeiro.";                   // VAL-E5-55
    public const string MsgOperacaoRepetida = "Esta operação já foi informada.";                                                           // VAL-E5-56
    public const string MsgOperacaoGravada = DocumentoValidador.PrefixoValorInvalido + "NÃO é permitido alterar operação após ter sido salvo."; // VAL-E5-57

    /// <summary>Texto da VAL-E1-11 — o mesmo do documento (E4, <c>ItemFinanceiroOperacaoException</c>).</summary>
    public const string MsgItemOperacao = "O Item Financeiro {0} não é válido para a Operação {1}";

    /// <summary>
    /// Faixa dos setters (base: <c>Dias</c> e <c>Valor</c> negativos; item: 0..100 nos cálculos percentuais —
    /// VAL-E5-54). Texto <c>ValorForaFaixa</c> = o do E4 (DÚVIDA-E5-9, decisão da análise).
    /// </summary>
    public static ValidationResult ValidarFaixa(ItemFinanceiro item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (item.Dias < 0)
            return Falha(nameof(ItemFinanceiro.Dias), DocumentoValidador.MsgValorForaFaixa);

        if (item.Valor < 0m)
            return Falha(nameof(ItemFinanceiro.Valor), DocumentoValidador.MsgValorForaFaixa);

        if (item.IdCalculo is CalculoItemFinanceiro.PercentualSomar or CalculoItemFinanceiro.PercentualSubtrair && item.Valor > 100m)
            return Falha(nameof(ItemFinanceiro.Valor), DocumentoValidador.MsgValorForaFaixa);

        return ValidationResult.Ok();
    }

    /// <summary>
    /// <c>ItemFinanceiro.Validate</c> (82-113), na ordem do legado; cada regra interrompe.
    /// </summary>
    /// <param name="rotuloCalculo">Rótulo do cálculo (<c>GetLabelEnum</c> — GLOTIPOENUMERADO.DESCRICAO).</param>
    /// <param name="rotuloAplicacao">Rótulo da aplicação (<c>GetLabelEnum</c>).</param>
    public static ValidationResult Validar(ItemFinanceiro item, string rotuloCalculo, string rotuloAplicacao)
    {
        ArgumentNullException.ThrowIfNull(item);

        var somaOuSubtracao = item.IdCalculo is CalculoItemFinanceiro.Somar or CalculoItemFinanceiro.Subtrair;

        if (item.Valor == 0m)
        {
            if (item.Padrao)
                return Falha(nameof(ItemFinanceiro.Valor), MsgPadraoSemValor);

            if (!somaOuSubtracao)
                return Falha(nameof(ItemFinanceiro.Valor), string.Format(MsgCalculoSemValor, rotuloCalculo));
        }

        if (somaOuSubtracao && item.IdAplicacao == ItemFinanceiroAplicacao.ValorCalculado)
            return Falha(nameof(ItemFinanceiro.IdAplicacao), string.Format(MsgAplicacaoInvalida, rotuloCalculo, rotuloAplicacao));

        return ValidationResult.Ok();
    }

    /// <summary>
    /// Setter <c>ItemFinanceiroOperacao.IdOperacao</c> (160-182): VAL-E5-57 (operação de linha gravada não muda) e
    /// VAL-E5-56 (<c>ValidarOperacaoUnica</c> — operação repetida na lista, todas as filiais, como <c>ListMaster</c>).
    /// </summary>
    /// <param name="linhas">Linhas pedidas; <c>IdOperacaoGravada</c> é a operação da linha já salva, quando é edição dela.</param>
    public static ValidationResult ValidarOperacoes(IReadOnlyList<LinhaOperacaoItem> linhas)
    {
        ArgumentNullException.ThrowIfNull(linhas);

        var vistas = new HashSet<int>();
        foreach (var linha in linhas)
        {
            if (linha.IdOperacaoGravada is { } gravada && gravada != 0 && gravada != linha.IdOperacao)
                return Falha(nameof(LinhaOperacaoItem.IdOperacao), MsgOperacaoGravada);

            if (!vistas.Add(linha.IdOperacao))
                return Falha(nameof(LinhaOperacaoItem.IdOperacao), MsgOperacaoRepetida);
        }

        return ValidationResult.Ok();
    }

    /// <summary>VAL-E5-55 — <c>ItemFinanceiroOperacao.Validate</c> (70-77): com <c>UsaClasse</c>, toda linha exige classe.</summary>
    public static ValidationResult ValidarClasses(IReadOnlyList<LinhaOperacaoItem> linhas, bool usaClasse)
    {
        ArgumentNullException.ThrowIfNull(linhas);
        return usaClasse && linhas.Any(l => l.IdClasse is null)
            ? Falha(nameof(LinhaOperacaoItem.IdClasse), MsgClasseObrigatoria)
            : ValidationResult.Ok();
    }

    /// <summary>
    /// VAL-E1-11 — <c>ItemFinanceiroBase.ValidarItemFinanceiro</c> (213-228): item com operações vinculadas só vale
    /// para elas; sem operações aceita qualquer uma. Usado pelo documento (E4) e pela liquidação (E6).
    /// </summary>
    public static bool AceitaOperacao(IReadOnlyCollection<int> operacoesDoItem, int idOperacao)
    {
        ArgumentNullException.ThrowIfNull(operacoesDoItem);
        return operacoesDoItem.Count == 0 || operacoesDoItem.Contains(idOperacao);
    }

    /// <summary>Q15 — <c>IdAplicar = NaoAplicar</c> zera <c>Dias</c> (setter <c>IdAplicar</c>, 435-436).</summary>
    public static void AplicarRegrasDosSetters(ItemFinanceiro item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.IdAplicar == ItemFinanceiroAplicar.NaoAplicar)
            item.Dias = 0;
    }

    private static ValidationResult Falha(string campo, string mensagem) => ValidationResult.Fail(new ValidationError(campo, mensagem));
}

/// <summary>Linha de operação do item como chega para gravar (ver <see cref="ItemFinanceiroValidador.ValidarOperacoes"/>).</summary>
public sealed record LinhaOperacaoItem(int IdOperacao, int? IdFilial, int? IdClasse, int? IdHistoricoPadrao, int? IdOperacaoGravada = null);
