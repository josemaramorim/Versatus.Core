using Versatus.GestaoFinanceira.Domain.Dominio;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.Services;

// Origem: servidor/objeto de negócio/gestao.financeira/DominioPeriodo.cs:CarregarListaLancamentos (184-229) e
// DominioPeriodoLacto.cs:Assimilar (782-819). Transcrito sem refatorar (Regra 5).
// Cobre: CALC-E2-08 (matriz-rot.md#E2). Golden: tests/.../E2/LanctoPeriodoParityTests.cs.
// Os cheques (fechamento e suprimento de cheque) geram um lançamento por cheque a partir das listas do E9 —
// ficam fora deste cálculo.

/// <summary>De qual domínio vem o caixa do lançamento.</summary>
public enum CaixaLanctoPeriodo
{
    Nenhum,
    Origem,
    Destino,
}

/// <param name="ValorInformado">Valor informado na conferência (não é coluna; vai para o fechamento).</param>
public sealed record ValorLanctoPeriodo(FormaPagtoTipo Forma, decimal Valor, decimal ValorInformado, CaixaLanctoPeriodo Caixa);

public static class LanctoPeriodoCalculadora
{
    /// <summary>
    /// CALC-E2-08 — lançamentos do período (sem cheques). Abertura, abertura padrão, suprimento em dinheiro e
    /// fechamento padrão: 1 lançamento em dinheiro (nenhum se o valor for 0); no fechamento padrão o valor é o
    /// SaldoDinheiro do domínio de origem e o caixa é o da origem. Fechamento: 1 lançamento por forma que não é
    /// cheque, com Valor = ValorCalculado e ValorInformado = ValorConferencia; o dinheiro vai para o caixa do destino.
    /// </summary>
    public static IReadOnlyList<ValorLanctoPeriodo> Calcular(StatusDominioFinanceiro status, decimal valor, decimal saldoDinheiroOrigem,
        IReadOnlyList<FormaFechamentoPeriodo>? formasFechamento = null)
    {
        if (status is not (StatusDominioFinanceiro.Fechamento or StatusDominioFinanceiro.SuprimentoCheque))
        {
            if (status == StatusDominioFinanceiro.FechamentoPadrao)
                valor = saldoDinheiroOrigem;

            if (valor == 0)
                return [];

            var caixa = status == StatusDominioFinanceiro.FechamentoPadrao ? CaixaLanctoPeriodo.Origem : CaixaLanctoPeriodo.Destino;
            return [new ValorLanctoPeriodo(FormaPagtoTipo.Dinheiro, valor, valor, caixa)];
        }

        if (status == StatusDominioFinanceiro.SuprimentoCheque)
            return [];

        return [.. (formasFechamento ?? [])
            .Where(f => f.TipoFormaPagto is not (FormaPagtoTipo.ChequeEmpresa or FormaPagtoTipo.ChequeCliente))
            .Select(f => new ValorLanctoPeriodo(f.TipoFormaPagto, f.ValorCalculado, f.ValorConferencia,
                f.TipoFormaPagto == FormaPagtoTipo.Dinheiro ? CaixaLanctoPeriodo.Destino : CaixaLanctoPeriodo.Nenhum))];
    }
}
