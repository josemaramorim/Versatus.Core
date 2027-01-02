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

    // Cliente: EntidadeClienteService (spec_entidade_cliente_parte1), conferido em EntidadeClienteServiceTests.
    private readonly Mock<EntidadeClienteService> _cliSvc = new(null!, null!, null!, null!, null!);
    // Representante: EntidadeRepresentanteService (spec_entidade_representante), conferido em EntidadeRepresentanteServiceTests.
    private readonly Mock<EntidadeRepresentanteService> _repSvc = new(null!, null!);
    // Fornecedor: EntidadeFornecedorService (spec_entidade_fornecedor_parte1), conferido em EntidadeFornecedorServiceTests.
    private readonly Mock<EntidadeFornecedorService> _forSvc = new(null!, null!, null!);
    // Prospecto, Outro e Contador: EntidadePapeisSimplesService (spec_entidade_prospecto_outro_contador).
    private readonly Mock<EntidadePapeisSimplesService> _papSvc = new(null!, null!, null!);
    private readonly Mock<IFuncionarioRepository> _funRepo = new();
    private readonly Mock<IFuncionarioService> _funSvc = new();
    private readonly Mock<ITransportadoraRepository> _traRepo = new();
    private readonly Mock<ITransportadoraService> _traSvc = new();
    private readonly EntidadeService _service;

    public EntidadePapeisTests()
    {
        _cliSvc.Setup(s => s.SincronizarAsync(It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<SalvarClienteDto?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Versatus.Framework.Validation.ValidationError>());
        _repSvc.Setup(s => s.SincronizarAsync(It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<SalvarRepresentanteDto?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Versatus.Framework.Validation.ValidationError>());
        _forSvc.Setup(s => s.SincronizarAsync(It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<SalvarFornecedorDto?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Versatus.Framework.Validation.ValidationError>());
        _papSvc.Setup(s => s.SincronizarProspectoAsync(It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<SalvarPapelCategoriaDto?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Versatus.Framework.Validation.ValidationError>());
        _papSvc.Setup(s => s.SincronizarOutroAsync(It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<SalvarPapelCategoriaDto?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Versatus.Framework.Validation.ValidationError>());
        _papSvc.Setup(s => s.SincronizarContadorAsync(It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<SalvarContadorDto?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Versatus.Framework.Validation.ValidationError>());
        _papSvc.Setup(s => s.SincronizarIntermediadorAsync(It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<SalvarIntermediadorDto?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Versatus.Framework.Validation.ValidationError>());
        _papSvc.Setup(s => s.SincronizarAgenciaAsync(It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<SalvarAgenciaDto?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Versatus.Framework.Validation.ValidationError>());
        var sp = new ServiceCollection()
            .AddSingleton(_cliSvc.Object)
            .AddSingleton(_repSvc.Object)
            .AddSingleton(_forSvc.Object)
            .AddSingleton(_papSvc.Object)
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

        _cliSvc.Verify(s => s.SincronizarAsync(Id, It.IsAny<bool>(), null, It.IsAny<CancellationToken>()), Times.Once);
        _forSvc.Verify(s => s.SincronizarAsync(Id, It.IsAny<bool>(), null, It.IsAny<CancellationToken>()), Times.Once);
        _funSvc.VerifyNoOtherCalls();
        _traSvc.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task EL01_PapelNovoMarcado_CriaALinha()
    {
        await _service.ProcessarPapeisAsync(Id, Dto(true), isNew: true, CancellationToken.None);

        _cliSvc.Verify(s => s.SincronizarAsync(Id, true, null, It.IsAny<CancellationToken>()), Times.Once);
        _forSvc.Verify(s => s.SincronizarAsync(Id, true, null, It.IsAny<CancellationToken>()), Times.Once);
        _funSvc.Verify(s => s.CriarAsync(It.Is<CriarFuncionarioDto>(d => d.IdEntidade == Id && d.Ativo), It.IsAny<CancellationToken>()), Times.Once);
        _traSvc.Verify(s => s.CriarAsync(It.Is<CriarTransportadoraDto>(d => d.IdEntidade == Id && d.Ativo), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task PCD2_ProspectoOutroContador_VaoComOsBlocosDaEntidade()
    {
        var pr = new SalvarPapelCategoriaDto { IdCategoria = 2 };
        var ou = new SalvarPapelCategoriaDto { Ativo = false };
        var co = new SalvarContadorDto { Crc = "123" };
        var dto = new SalvarEntidadeDto { Nome = "X", IsProspecto = true, IsOutro = false, IsContador = true, Prospecto = pr, Outro = ou, Contador = co };

        await _service.ProcessarPapeisAsync(Id, dto, isNew: false, CancellationToken.None);

        _papSvc.Verify(s => s.SincronizarProspectoAsync(Id, true, pr, It.IsAny<CancellationToken>()), Times.Once);
        _papSvc.Verify(s => s.SincronizarOutroAsync(Id, false, ou, It.IsAny<CancellationToken>()), Times.Once);
        _papSvc.Verify(s => s.SincronizarContadorAsync(Id, true, co, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task IAD2_IntermediadorEAgencia_VaoComOsBlocosDaEntidade()
    {
        var ic = new SalvarIntermediadorDto { AtivoFilial = true, IdentificacaoIntermediador = "LJ" };
        var ag = new SalvarAgenciaDto { IdBanco = 341 };
        var dto = new SalvarEntidadeDto { Nome = "X", IsIntermediador = true, IsAgencia = false, Intermediador = ic, Agencia = ag };

        await _service.ProcessarPapeisAsync(Id, dto, isNew: false, CancellationToken.None);

        _papSvc.Verify(s => s.SincronizarIntermediadorAsync(Id, true, ic, It.IsAny<CancellationToken>()), Times.Once);
        _papSvc.Verify(s => s.SincronizarAgenciaAsync(Id, false, ag, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task EL01_PapelExistenteDesmarcado_ExcluiALinha()
    {
        TodosExistem();

        await _service.ProcessarPapeisAsync(Id, Dto(false), isNew: false, CancellationToken.None);

        _cliSvc.Verify(s => s.SincronizarAsync(Id, false, null, It.IsAny<CancellationToken>()), Times.Once);
        _forSvc.Verify(s => s.SincronizarAsync(Id, false, null, It.IsAny<CancellationToken>()), Times.Once);
        _funSvc.Verify(s => s.ExcluirAsync(Id, It.IsAny<CancellationToken>()), Times.Once);
        _traSvc.Verify(s => s.ExcluirAsync(Id, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task EL01_PapelInexistenteDesmarcado_NaoFazNada()
    {
        await _service.ProcessarPapeisAsync(Id, Dto(false), isNew: false, CancellationToken.None);

        _cliSvc.Verify(s => s.SincronizarAsync(Id, It.IsAny<bool>(), null, It.IsAny<CancellationToken>()), Times.Once);
        _forSvc.Verify(s => s.SincronizarAsync(Id, It.IsAny<bool>(), null, It.IsAny<CancellationToken>()), Times.Once);
        _funSvc.VerifyNoOtherCalls();
        _traSvc.VerifyNoOtherCalls();
    }
}
