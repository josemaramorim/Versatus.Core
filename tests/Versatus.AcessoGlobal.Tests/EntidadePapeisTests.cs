using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// spec_fentidade_lookup EL-01: gravar a entidade não pode regravar (zerar) a linha de um papel
/// que já existe. Papel novo é criado; papel desmarcado é excluído.
/// </summary>
public class EntidadePapeisTests
{
    private const int Id = 42;

    private readonly Mock<IClienteRepository> _cliRepo = new();
    private readonly Mock<IClienteService> _cliSvc = new();
    private readonly Mock<IFornecedorRepository> _forRepo = new();
    private readonly Mock<IFornecedorService> _forSvc = new();
    private readonly Mock<IFuncionarioRepository> _funRepo = new();
    private readonly Mock<IFuncionarioService> _funSvc = new();
    private readonly Mock<ITransportadoraRepository> _traRepo = new();
    private readonly Mock<ITransportadoraService> _traSvc = new();
    private readonly EntidadeService _service;

    public EntidadePapeisTests()
    {
        var sp = new ServiceCollection()
            .AddSingleton(_cliRepo.Object).AddSingleton(_cliSvc.Object)
            .AddSingleton(_forRepo.Object).AddSingleton(_forSvc.Object)
            .AddSingleton(_funRepo.Object).AddSingleton(_funSvc.Object)
            .AddSingleton(_traRepo.Object).AddSingleton(_traSvc.Object)
            .BuildServiceProvider();
        _service = new EntidadeService(
            new Mock<IEntidadeRepository>().Object,
            new Mock<IParametroRepository>().Object,
            new Mock<IGeradorSequencial>().Object,
            new Mock<IContextoExecucao>().Object,
            new Mock<ILogger<EntidadeService>>().Object,
            null!,
            sp);
    }

    private void TodosExistem()
    {
        _cliRepo.Setup(r => r.GetByIdAsync(Id, It.IsAny<CancellationToken>())).ReturnsAsync(new Cliente { IdCliente = Id, LimiteCredito = 1500m });
        _forRepo.Setup(r => r.GetByIdAsync(Id, It.IsAny<CancellationToken>())).ReturnsAsync(new Fornecedor { IdFornecedor = Id });
        _funRepo.Setup(r => r.GetByIdAsync(Id, It.IsAny<CancellationToken>())).ReturnsAsync(new Funcionario { IdFuncionario = Id });
        _traRepo.Setup(r => r.GetByIdAsync(Id, It.IsAny<CancellationToken>())).ReturnsAsync(new Transportadora { IdTransportadora = Id });
    }

    private static SalvarEntidadeDto Dto(bool marcado) => new()
    {
        Nome = "X", IsCliente = marcado, IsFornecedor = marcado, IsFuncionario = marcado, IsTransportadora = marcado
    };

    [Fact]
    public async Task EL01_PapelExistenteMarcado_NaoRegravaALinha()
    {
        TodosExistem();

        await _service.ProcessarPapeisAsync(Id, Dto(true), isNew: false, CancellationToken.None);

        _cliSvc.VerifyNoOtherCalls();
        _forSvc.VerifyNoOtherCalls();
        _funSvc.VerifyNoOtherCalls();
        _traSvc.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task EL01_PapelNovoMarcado_CriaALinha()
    {
        await _service.ProcessarPapeisAsync(Id, Dto(true), isNew: true, CancellationToken.None);

        _cliSvc.Verify(s => s.CriarAsync(It.Is<CriarClienteDto>(d => d.IdEntidade == Id && d.Ativo), It.IsAny<CancellationToken>()), Times.Once);
        _forSvc.Verify(s => s.CriarAsync(It.Is<CriarFornecedorDto>(d => d.IdEntidade == Id && d.Ativo), It.IsAny<CancellationToken>()), Times.Once);
        _funSvc.Verify(s => s.CriarAsync(It.Is<CriarFuncionarioDto>(d => d.IdEntidade == Id && d.Ativo), It.IsAny<CancellationToken>()), Times.Once);
        _traSvc.Verify(s => s.CriarAsync(It.Is<CriarTransportadoraDto>(d => d.IdEntidade == Id && d.Ativo), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task EL01_PapelExistenteDesmarcado_ExcluiALinha()
    {
        TodosExistem();

        await _service.ProcessarPapeisAsync(Id, Dto(false), isNew: false, CancellationToken.None);

        _cliSvc.Verify(s => s.ExcluirAsync(Id, It.IsAny<CancellationToken>()), Times.Once);
        _forSvc.Verify(s => s.ExcluirAsync(Id, It.IsAny<CancellationToken>()), Times.Once);
        _funSvc.Verify(s => s.ExcluirAsync(Id, It.IsAny<CancellationToken>()), Times.Once);
        _traSvc.Verify(s => s.ExcluirAsync(Id, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task EL01_PapelInexistenteDesmarcado_NaoFazNada()
    {
        await _service.ProcessarPapeisAsync(Id, Dto(false), isNew: false, CancellationToken.None);

        _cliSvc.VerifyNoOtherCalls();
        _forSvc.VerifyNoOtherCalls();
        _funSvc.VerifyNoOtherCalls();
        _traSvc.VerifyNoOtherCalls();
    }
}
