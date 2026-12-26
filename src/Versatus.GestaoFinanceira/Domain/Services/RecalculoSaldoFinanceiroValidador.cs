using System.Globalization;
using Versatus.Framework.Validation;

namespace Versatus.GestaoFinanceira.Domain.Services;

/// <summary>
/// Filtros do recálculo do saldo financeiro (E5-T04b2). Origem (legado):
/// <c>aplicativo.acesso.global/FRecalculoSaldoFinanceiro.cs:ValidateBaseProcesso</c> (91-128) — VAL-E5-98..100.
/// O recálculo em si é o handler da E5-T06 (OP-E5-13, OP-E5-44); a confirmação de que pode demorar é só de tela.
/// </summary>
public static class RecalculoSaldoFinanceiroValidador
{
    public const string MsgDataFutura = "A data informada deve ser MENOR que a data atual ({0}).";                       // VAL-E5-98
    public const string MsgNenhumaConta = "Deve ser MARCADO uma OU ambas opções 'Todas contas caixa' e 'Todos contas banco'."; // VAL-E5-99
    public const string MsgContaComTodas =
        "Ao informar caixa/banco específico, deve ser DESMARCADO todas as opções 'Todas contas caixa' e 'Todos contas banco'."; // VAL-E5-100

    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>
    /// Q20: a data igual à do sistema é aceita (só a futura é recusada), embora a mensagem diga "MENOR". A data é opcional,
    /// como no legado (<c>d &gt; DateTime.MinValue</c>).
    /// </summary>
    public static ValidationResult Validar(DateTime? data, DateTime dataSistema, int? idCaixaBanco, bool todasContasCaixa, bool todosContasBanco)
    {
        if (data is { } d && d > DateTime.MinValue && d > dataSistema)
            return Falha("Data", string.Format(PtBr, MsgDataFutura, dataSistema.ToString("d", PtBr)));          // VAL-E5-98

        var conta = idCaixaBanco is not null and not 0;
        if (!conta && !todasContasCaixa && !todosContasBanco)
            return Falha("TodasContasCaixa", MsgNenhumaConta);                                                // VAL-E5-99

        if ((todasContasCaixa || todosContasBanco) && conta)
            return Falha(todasContasCaixa ? "TodasContasCaixa" : "TodosContasBanco", MsgContaComTodas);       // VAL-E5-100

        return ValidationResult.Ok();
    }

    private static ValidationResult Falha(string campo, string mensagem) => ValidationResult.Fail(new ValidationError(campo, mensagem));
}
