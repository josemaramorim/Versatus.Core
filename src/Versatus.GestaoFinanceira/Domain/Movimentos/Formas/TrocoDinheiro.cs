namespace Versatus.GestaoFinanceira.Domain.Movimentos.Formas;

// Origem: servidor/objeto de negócio/gestao.financeira/TrocoDinheiro.cs (legado, `TrocoDinheiro : FormaPagamentoMov`).
// Troco em dinheiro de uma liquidação. A forma é sempre a primeira do tipo Dinheiro (VAL-E5-30, criada pelo
// FormaPagamentoMovService.CriarTrocoDinheiroAsync); o valor é calculado (CALC-E5-09,
// FormaPagamentoMovCalculo.CalcularValorTroco) e o setter do legado não faz nada.
public class TrocoDinheiro : FormaPagamentoMov
{
}
