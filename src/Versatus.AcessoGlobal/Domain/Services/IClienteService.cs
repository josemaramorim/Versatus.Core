using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.DTOs;

namespace Versatus.AcessoGlobal.Domain.Services;

/// <summary>
/// Consulta e exclusão do cliente. A inclusão e a alteração são pela Entidade (spec_entidade_cliente_parte1 CL-D2), que
/// grava também as linhas da filial e da empresa (CL-04).
/// </summary>
public interface IClienteService
{
    Task<IEnumerable<ClienteResponseDto>> ListarTodosAsync(CancellationToken cancellationToken = default);
    Task<Cliente?> ObterPorIdAsync(int id, CancellationToken cancellationToken = default);
    Task ExcluirAsync(int id, CancellationToken cancellationToken = default);
}
