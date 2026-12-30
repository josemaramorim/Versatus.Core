using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Versatus.AcessoGlobal.Domain.Services;

/// <summary>
/// Comissionado da filial (GLOCOMISSIONADO) — só leitura: o papel Comissionado ainda não foi migrado (PX-32,
/// spec_cadastros_cliente_grade CG-D2). No legado, IComissionadoConsulta da Área de venda.
/// </summary>
public interface IComissionadoConsulta
{
    Task<bool> ExisteAsync(int idComissionado, int idFilial, CancellationToken ct = default);

    /// <summary>Nome comercial de cada comissionado informado, na filial.</summary>
    Task<IReadOnlyDictionary<int, string>> NomesAsync(int idFilial, IEnumerable<int> ids, CancellationToken ct = default);
}
