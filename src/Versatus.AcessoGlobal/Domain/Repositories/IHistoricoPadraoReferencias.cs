using System.Threading;
using System.Threading.Tasks;

namespace Versatus.AcessoGlobal.Domain.Repositories;

/// <summary>
/// Confere se um histórico padrão é usado por alguma tabela que tem FK para GLOHISTORICOPADRAO (HP-D1):
/// FINITEMFINANCEIROOPERACAO e as 21 colunas das GLOOPERACAO*. No legado, excluir um histórico usado
/// esbarrava na FK e virava erro de banco; no novo, a exclusão é recusada antes, com mensagem.
/// </summary>
public interface IHistoricoPadraoReferencias
{
    Task<bool> EmUsoAsync(int idHistoricoPadrao, CancellationToken cancellationToken = default);
}
