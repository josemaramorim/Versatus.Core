using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.Framework.Context;

namespace Versatus.AcessoGlobal.Api.Controllers;

/// <summary>
/// Busca de Projeto da filial logada — só leitura, sem cadastro (PX-08, exceção da Regra 18 aprovada na
/// spec_entidade_cliente_parte1 §1.4). Controller fino (Regra 17).
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class ProjetoController : ControllerBase
{
    private readonly IProjetoConsulta _consulta;
    private readonly IContextoExecucao _contexto;

    public ProjetoController(IProjetoConsulta consulta, IContextoExecucao contexto)
    {
        _consulta = consulta;
        _contexto = contexto;
    }

    [HttpGet("lookup")]
    public async Task<IActionResult> Lookup([FromQuery] string? texto = null, CancellationToken cancellationToken = default)
        => Ok(await _consulta.LookupAsync(_contexto.IdFilial, texto, cancellationToken));
}
