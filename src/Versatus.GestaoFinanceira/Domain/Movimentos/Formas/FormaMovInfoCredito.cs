using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.Movimentos.Formas;

// Origem: servidor/objeto de negócio/gestao.financeira/FormaMovInfoCredito.cs (legado). Crédito da entidade
// (OP-E5-24): o disponível é o saldo atual da entidade, atribuído pelo serviço ao trocar IdEntidade.
public class FormaMovInfoCredito : FormaMovInfo
{
    /// <summary>Normal na montagem; Troco não limita o valor ao disponível (DefinirValor).</summary>
    public ModoEntrada TipoEntrada { get; set; } = ModoEntrada.Normal;

    /// <summary>Receber usa o saldo de cliente; qualquer outro valor, o de fornecedor. Null = enum zerado do legado.</summary>
    public PagarReceberTipo? PagarReceber { get; set; }

    public int IdEntidade { get; set; }
}
