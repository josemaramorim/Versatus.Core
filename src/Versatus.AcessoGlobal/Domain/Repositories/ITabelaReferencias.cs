using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Versatus.AcessoGlobal.Domain.Repositories;

/// <summary>
/// Confere se uma linha de uma tabela de cadastro é usada por alguma tabela que tem FK para ela. No legado, excluir
/// um cadastro em uso esbarrava na FK e virava erro de banco; no novo, a exclusão é recusada antes, com mensagem
/// (HP-D1 do Histórico padrão, TD-D1 do Tipo de documento).
/// </summary>
public interface ITabelaReferencias
{
    /// <param name="tabela">A tabela referenciada (ex.: GLOTIPODOCUMENTO); as FKs são lidas do próprio banco.</param>
    Task<bool> EmUsoAsync(string tabela, int id, CancellationToken cancellationToken = default);

    /// <param name="ignorar">Tabelas filhas que não contam como uso (ex.: os valores do próprio índice econômico, IE-D1).</param>
    Task<bool> EmUsoAsync(string tabela, int id, IReadOnlyCollection<string> ignorar, CancellationToken cancellationToken = default);
}
