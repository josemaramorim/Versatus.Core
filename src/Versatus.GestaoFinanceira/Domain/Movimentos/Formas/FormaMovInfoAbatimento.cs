namespace Versatus.GestaoFinanceira.Domain.Movimentos.Formas;

// Origem: servidor/objeto de negócio/gestao.financeira/FormaMovInfoAbatimento.cs (legado). Abatimento num documento
// (OP-E5-24): o disponível é o pendente do documento (CALC-E5-10), atribuído pelo serviço ao trocar IdDocumento.
public class FormaMovInfoAbatimento : FormaMovInfo
{
    public int IdDocumento { get; set; }
}
