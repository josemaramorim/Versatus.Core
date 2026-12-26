using Versatus.GestaoFinanceira.Domain.Bases;

namespace Versatus.GestaoFinanceira.Domain.Movimentos.Formas;

// Origem: servidor/objeto de negócio/gestao.financeira/FormaMovInfo.cs (legado, `abstract class FormaMovInfo`).
// Base das 11 especializações por tipo de forma. Os dados de disponível (ValorDisponivel/LimitarValorDisponivel)
// vêm da base do E1; no legado o setter de ValorDisponivel liga LimitarValorDisponivel — o serviço faz as duas coisas.
public abstract class FormaMovInfo : FormaMovInfoBase
{
}
