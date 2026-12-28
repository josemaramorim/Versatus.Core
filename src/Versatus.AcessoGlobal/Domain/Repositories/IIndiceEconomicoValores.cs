using System.Threading;
using System.Threading.Tasks;

namespace Versatus.AcessoGlobal.Domain.Repositories;

/// <summary>
/// Valores lançados do índice (GLOINDICEECONOMICOVALOR), que a tela de cadastro não edita (E5-T09b0c0):
/// ValidarTipoCorrecao (IndiceEconomico.cs:120-135) e a remoção dos filhos na exclusão (ObjectMaster.ExecutarExcluir).
/// </summary>
public interface IIndiceEconomicoValores
{
    Task<bool> ExistemAsync(int idIndiceEconomico, CancellationToken cancellationToken = default);

    /// <summary>Apaga os valores do índice, na transação aberta do contexto de escrita.</summary>
    Task RemoverAsync(int idIndiceEconomico, CancellationToken cancellationToken = default);
}
