using System.Data.Common;

namespace Versatus.Framework.Repositories;

/// <summary>
/// Um contexto de escrita de módulo que pode ter uma transação aberta no escopo da requisição (o handler abre com
/// <c>IniciarTransacaoAsync</c>). O gerador de sequencial usa a transação ativa para gravar o número na mesma
/// conexão e na mesma transação de quem chama, como o legado (<c>GeradorSequencial.SetSequencial</c> com a
/// <c>TransacaoBase</c> do chamador): se a operação falha, o número volta junto.
/// </summary>
public interface IParticipanteTransacao
{
    /// <summary>A transação aberta neste contexto, ou nula.</summary>
    DbTransaction? TransacaoAtiva { get; }
}
