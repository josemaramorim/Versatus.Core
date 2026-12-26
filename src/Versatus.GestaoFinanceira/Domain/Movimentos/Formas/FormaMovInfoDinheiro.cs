namespace Versatus.GestaoFinanceira.Domain.Movimentos.Formas;

// Origem: servidor/objeto de negócio/gestao.financeira/FormaMovInfoDinheiro.cs (legado). Caixa do dinheiro (OP-E5-20).
public class FormaMovInfoDinheiro : FormaMovInfo
{
    /// <summary>IdCaixaBanco (FINCAIXABANCO) do caixa que recebe o dinheiro.</summary>
    public int IdCaixaBanco { get; set; }
}
