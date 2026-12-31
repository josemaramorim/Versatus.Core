using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Versatus.AcessoGlobal.Domain.DTOs;

namespace Versatus.AcessoGlobal.Domain.Services;

/// <summary>
/// Projeto da filial (GLOPROJETO) — só leitura: o cadastro de Projeto é do épico do rateio (PX-08, exceção aprovada na
/// spec_entidade_cliente_parte1 §1.4). No legado: Lookup de IProjetos com ValidacaoSinteticoAnalitico.
/// </summary>
public interface IProjetoConsulta
{
    /// <summary>Tipo (IDTIPO: 33 sintético, 34 analítico) do projeto na filial; null = não existe.</summary>
    Task<int?> TipoAsync(int idProjeto, int idFilial, CancellationToken ct = default);

    /// <summary>
    /// Busca do Lookup: projetos analíticos e ativos da filial pelo texto; o código exato acha também o inativo e o
    /// sintético (descrição de um valor já gravado).
    /// </summary>
    Task<IReadOnlyList<CadastroLookupDto>> LookupAsync(int idFilial, string? texto, CancellationToken ct = default);
}
