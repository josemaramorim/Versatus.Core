using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.Framework.Context;

namespace Versatus.AcessoGlobal.Domain.Services;

public class ClienteService : IClienteService
{
    private readonly IClienteRepository _clienteRepository;
    private readonly EntidadeClienteService _clienteEntidade;
    private readonly ILogger<ClienteService> _logger;

    public ClienteService(
        IClienteRepository clienteRepository,
        EntidadeClienteService clienteEntidade,
        ILogger<ClienteService> logger)
    {
        _clienteRepository = clienteRepository;
        _clienteEntidade = clienteEntidade;
        _logger = logger;
    }

    public async Task<IEnumerable<ClienteResponseDto>> ListarTodosAsync(CancellationToken cancellationToken = default)
    {
        var clientes = await _clienteRepository.GetAllAsync(cancellationToken);
        return clientes.Select(c => new ClienteResponseDto(
            c.IdCliente,
            c.Entidade?.Nome ?? "Entidade Desconhecida",
            c.CodigoAlternativo,
            c.LimiteCredito,
            c.Ativo,
            c.SituacaoSPC.ToString()
        ));
    }

    public async Task<Cliente?> ObterPorIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _clienteRepository.GetByIdAsync(id, cancellationToken);
    }

    /// <summary>CL-12: exclui antes as linhas de filial e de empresa (EntidadeClienteService.ExcluirAsync).</summary>
    public async Task ExcluirAsync(int id, CancellationToken cancellationToken = default)
    {
        await _clienteEntidade.ExcluirAsync(id, cancellationToken);
        _logger.LogInformation("Cliente {IdCliente} excluído com sucesso.", id);
    }
}
