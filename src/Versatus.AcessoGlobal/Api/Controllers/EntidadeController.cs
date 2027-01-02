using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.Framework.Validation;

namespace Versatus.AcessoGlobal.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class EntidadeController : ControllerBase
{
    private readonly IEntidadeService _entidadeService;

    public EntidadeController(IEntidadeService entidadeService)
    {
        _entidadeService = entidadeService;
    }

    [HttpGet]
    public async Task<IActionResult> Listar()
    {
        var entidades = await _entidadeService.ListarUltimasAsync(50);
        return Ok(entidades);
    }

    [HttpGet("paginado")]
    public async Task<IActionResult> ListarPaginado(
        [FromQuery] int page = 1,
        [FromQuery] int limit = 10,
        [FromQuery] string sortBy = "codigo",
        [FromQuery] string sortOrder = "asc",
        [FromQuery] string search = "",
        [FromQuery] string role = "",
        [FromQuery] int? tipoPessoa = null)
    {
        var resultado = await _entidadeService.ListarPaginadoAsync(page, limit, sortBy, sortOrder, search, role, tipoPessoa);
        return Ok(resultado);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> ObterPorId(int id)
    {
        var entidade = await _entidadeService.ObterPorIdAsync(id);

        if (entidade == null)
        {
            return NotFound();
        }

        return Ok(entidade);
    }

    [HttpGet("completo/{id}")]
    public async Task<IActionResult> ObterCompleto(int id)
    {
        var entidade = await _entidadeService.ObterCompletoPorIdAsync(id);

        if (entidade == null)
        {
            return NotFound();
        }

        return Ok(entidade);
    }

    [HttpPost]
    public async Task<IActionResult> Criar([FromBody] SalvarEntidadeDto dto)
    {
        try
        {
            var result = await _entidadeService.SalvarCompletoAsync(dto);
            if (!result.IsSuccess)
            {
                var firstMessage = result.Errors.Count > 0 ? result.Errors[0].Mensagem : "Erro de validação.";
                return BadRequest(new { message = firstMessage, errors = result.Errors });
            }
            var criada = result.Value!;
            return CreatedAtAction(nameof(ObterPorId), new { id = criada.IdEntidade }, criada);
        }
        catch (Exception ex)
        {
            return TratarException(ex, "salvar");
        }
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Atualizar(int id, [FromBody] SalvarEntidadeDto dto)
    {
        try
        {
            var result = await _entidadeService.AtualizarCompletoAsync(id, dto);
            if (!result.IsSuccess)
            {
                var firstMessage = result.Errors.Count > 0 ? result.Errors[0].Mensagem : "Erro de validação.";
                return BadRequest(new { message = firstMessage, errors = result.Errors });
            }
            var atualizada = result.Value!;
            return Ok(atualizada);
        }
        catch (Exception ex)
        {
            return TratarException(ex, "atualizar");
        }
    }

    private IActionResult TratarException(Exception ex, string acao)
    {
        var msg = ex.Message;
        
        // Verificar se é erro do EF Core de rastreamento
        if (msg.Contains("tracked") || msg.Contains("same key value") || msg.Contains("attaching existing entities"))
        {
            return BadRequest(new
            {
                message = "Conflito de identificador interno no banco de dados. Por favor, tente novamente ou contate o suporte.",
                error = msg
            });
        }

        if (msg.Contains("foreign key") || msg.Contains("constraint") || msg.Contains("FK_"))
        {
            return BadRequest(new
            {
                message = "Erro de integridade de dados. O registro faz referência a outra informação que não existe ou está inválida no sistema.",
                error = msg
            });
        }

        if (msg.Contains("duplicate key") || msg.Contains("index") || msg.Contains("duplicado"))
        {
            return BadRequest(new
            {
                message = "Erro de duplicidade. Um registro com estas informações já está cadastrado.",
                error = msg
            });
        }

        return StatusCode(500, new 
        { 
            message = $"Erro interno ao {acao} entidade. Por favor, contate o suporte.", 
            error = msg 
        });
    }

    /// <summary>
    /// Aba Cliente (spec_entidade_cliente_parte1): os campos gravados ou, sem cliente (id 0 = entidade nova), os padrões
    /// de um cliente novo (CL-01, CL-02), com as travas da tela (CL-03, CL-08, CL-D3).
    /// </summary>
    /// <summary>Aba Representante (spec_entidade_representante RP-D4): os dados gravados ou, sem representante, os padrões.</summary>
    /// <summary>Abas Prospecto, Outro e Contador (spec_entidade_prospecto_outro_contador): os dados gravados ou os padrões.</summary>
    [HttpGet("{id:int}/prospecto")]
    public async Task<IActionResult> ObterProspecto(int id, [FromServices] EntidadePapeisSimplesService papeis)
        => Ok(await papeis.ObterProspectoAsync(id, HttpContext.RequestAborted));

    [HttpGet("{id:int}/outro")]
    public async Task<IActionResult> ObterOutro(int id, [FromServices] EntidadePapeisSimplesService papeis)
        => Ok(await papeis.ObterOutroAsync(id, HttpContext.RequestAborted));

    /// <summary>Abas Intermediador comercial (com a linha da filial logada) e Agência (spec_entidade_intermediador_agencia).</summary>
    [HttpGet("{id:int}/intermediador")]
    public async Task<IActionResult> ObterIntermediador(int id, [FromServices] EntidadePapeisSimplesService papeis)
        => Ok(await papeis.ObterIntermediadorAsync(id, HttpContext.RequestAborted));

    [HttpGet("{id:int}/agencia")]
    public async Task<IActionResult> ObterAgencia(int id, [FromServices] EntidadePapeisSimplesService papeis)
        => Ok(await papeis.ObterAgenciaAsync(id, HttpContext.RequestAborted));

    [HttpGet("{id:int}/contador")]
    public async Task<IActionResult> ObterContador(int id, [FromServices] EntidadePapeisSimplesService papeis)
        => Ok(await papeis.ObterContadorAsync(id, HttpContext.RequestAborted));

    [HttpGet("{id:int}/representante")]
    public async Task<IActionResult> ObterRepresentante(int id, [FromServices] EntidadeRepresentanteService representantes)
        => Ok(await representantes.ObterAsync(id, HttpContext.RequestAborted));

    /// <summary>Aba Fornecedor (spec_entidade_fornecedor_parte1 FN-D2): os dados gravados ou, sem fornecedor, os padrões.</summary>
    [HttpGet("{id:int}/fornecedor")]
    public async Task<IActionResult> ObterFornecedor(int id, [FromServices] EntidadeFornecedorService fornecedores)
        => Ok(await fornecedores.ObterAsync(id, HttpContext.RequestAborted));

    [HttpGet("{id:int}/cliente")]
    public async Task<IActionResult> ObterCliente(int id, [FromServices] EntidadeClienteService clientes)
        => Ok(await clientes.ObterAsync(id, HttpContext.RequestAborted));

    /// <summary>OP-EN-01 (spec_entidade_enderecos): endereço novo, com o comercial da filial quando o parâmetro manda.</summary>
    [HttpGet("endereco/novo")]
    public async Task<IActionResult> EnderecoNovo([FromServices] EntidadeEnderecoService enderecos)
        => Ok(await enderecos.NovoAsync(HttpContext.RequestAborted));

    /// <summary>
    /// OP-EN-02/03 (spec_entidade_enderecos): ao sair do CEP (trocou=cep) ou da cidade (trocou=cidade),
    /// devolve o endereço com a sugestão do legado aplicada. Não grava nada.
    /// </summary>
    [HttpGet("endereco/sugestao")]
    public async Task<IActionResult> EnderecoSugestao(
        [FromServices] EntidadeEnderecoService enderecos,
        [FromQuery] string trocou, [FromQuery] string? cep, [FromQuery] int? idCidade, [FromQuery] int? idTipoLogradouro,
        [FromQuery] string? logradouro, [FromQuery] string? complemento, [FromQuery] int? idBairro)
    {
        if (trocou != "cep" && trocou != "cidade")
            return BadRequest(new { message = "Informe trocou=cep ou trocou=cidade." });
        var atual = new EntidadeEnderecoService.EnderecoEdicao(cep, idCidade ?? 0, idTipoLogradouro, logradouro, complemento, idBairro);
        return Ok(await enderecos.SugerirAsync(atual, trocou == "cep", HttpContext.RequestAborted));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Excluir(int id)
    {
        try
        {
            var bloqueio = await _entidadeService.MotivoBloqueioAlteracaoAsync(id);
            if (bloqueio != null)
                return BadRequest(new { message = bloqueio });
            if (await _entidadeService.MotivoBloqueioExclusaoAsync(id) is { } motivo) // CL4-D5 (RV-61)
                return BadRequest(new { message = motivo });

            await _entidadeService.ExcluirAsync(id);
            return NoContent();
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { message = "Erro interno ao excluir entidade.", error = ex.Message });
        }
    }
}
