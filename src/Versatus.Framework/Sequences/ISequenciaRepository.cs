using System.Threading;
using System.Threading.Tasks;

namespace Versatus.Framework.Sequences;

/// <summary>
/// GLOSEQUENCIAL (o sequencial "pai", por NOMEOBJETO) e GLOSEQUENCIALITEM (o número por empresa ou filial).
/// Origem: servidor/framework/servidor.framework/GeradorSequencial.cs (SetSequencial 293-469).
/// </summary>
public interface ISequenciaRepository
{
    /// <summary>
    /// Incrementa e devolve o número (<c>UPDATE ... SET Numero = Numero + 1</c> e depois o SELECT); cria o sequencial
    /// e o item quando não existem. <paramref name="idEmpresa"/> só no tipo Empresa, <paramref name="idFilial"/> só no Filial.
    /// </summary>
    Task<int> ProximoAsync(string nomeObjeto, SequencialTipo tipo, int? idEmpresa, int? idFilial, CancellationToken cancellationToken = default);

    /// <summary>Grava o número informado (<c>Numero = valor</c>; zerar = 0) e o devolve.</summary>
    Task<int> DefinirValorAsync(string nomeObjeto, SequencialTipo tipo, int? idEmpresa, int? idFilial, int valor,
        CancellationToken cancellationToken = default);
}
