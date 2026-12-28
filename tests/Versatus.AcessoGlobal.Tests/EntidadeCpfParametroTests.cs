using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// Parâmetros CpfCnpjObrigatorio (enumerado TipoValidacaoCampo 1159: NaoValidar / Avisar / BloquearSalvar)
/// e AceitaCnpjCpfInvalido, como no legado (GlobalUtil.ValidarCpfCnpjObrigatorio,
/// AcessoGlobalFactory.ValidacaoCpfCnpj). Os valores vêm como o banco grava (ex.: "True").
/// </summary>
public class EntidadeCpfParametroTests
{
    private readonly Mock<IEntidadeRepository> _repo = new();
    private readonly Mock<IParametroRepository> _param = new();
    private readonly Mock<IGeradorSequencial> _gerador = new();
    private readonly Mock<IContextoExecucao> _contexto = new();
    private readonly EntidadeService _service;

    public EntidadeCpfParametroTests()
    {
        _gerador.Setup(g => g.ProximoAsync("Entidade", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(10);
        _contexto.Setup(c => c.IdUsuario).Returns(1);
        _service = new EntidadeService(_repo.Object, _param.Object, _gerador.Object, _contexto.Object,
            new Mock<ILogger<EntidadeService>>().Object, null!, new Mock<IServiceProvider>().Object);
    }

    private void Parametros(string? obrigatorio, string? aceitaInvalido = "False")
    {
        _param.Setup(p => p.GetParametroValorAsync("CPFCNPJOBRIGATORIO", It.IsAny<CancellationToken>())).ReturnsAsync(obrigatorio);
        _param.Setup(p => p.GetParametroValorAsync("ACEITACNPJCPFINVALIDO", It.IsAny<CancellationToken>())).ReturnsAsync(aceitaInvalido);
    }

    private static Entidade Fisica(string cpf) => new()
    {
        Nome = "Teste", IsCliente = true, TipoPessoa = EntidadeTipoPessoa.Fisica, PessoaFisica = new DadosPessoaFisica { Cpf = cpf }
    };

    private static Entidade Juridica(string cnpj) => new()
    {
        Nome = "Teste", IsCliente = true, TipoPessoa = EntidadeTipoPessoa.Juridica, PessoaJuridica = new DadosPessoaJuridica { Cnpj = cnpj }
    };

    [Fact]
    public async Task NaoValidar_SemCpf_GravaSemAviso()
    {
        Parametros("NaoValidar");
        var e = await _service.CriarAsync(Fisica(""));
        e.MensagemValidacaoCpfCnpj.Should().BeNull();
        _repo.Verify(r => r.AddAsync(It.IsAny<Entidade>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Avisar_SemCpf_GravaEDevolveOAvisoDoLegado()
    {
        Parametros("Avisar");
        var e = await _service.CriarAsync(Fisica(""));
        e.MensagemValidacaoCpfCnpj.Should().Be("Para a entidade do tipo 'Fisica' é aconselhável preenchimento do CPF.");
        _repo.Verify(r => r.AddAsync(It.IsAny<Entidade>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Avisar_SemCnpj_AvisoComOTipoJuridica()
    {
        Parametros("Avisar");
        var e = await _service.CriarAsync(Juridica(""));
        e.MensagemValidacaoCpfCnpj.Should().Be("Para a entidade do tipo 'Juridica' é aconselhável preenchimento do CNPJ.");
    }

    [Fact]
    public async Task BloquearSalvar_SemCpf_RecusaComAMensagemDoLegado()
    {
        Parametros("BloquearSalvar");
        var act = () => _service.CriarAsync(Fisica(""));
        (await act.Should().ThrowAsync<Exception>()).Which.Message.Should().Contain("Deve ser informado o CPF.");
        _repo.Verify(r => r.AddAsync(It.IsAny<Entidade>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task BloquearSalvar_ComCpf_GravaSemAviso()
    {
        Parametros("BloquearSalvar");
        var e = await _service.CriarAsync(Fisica("52998224725"));
        e.MensagemValidacaoCpfCnpj.Should().BeNull();
    }

    [Fact]
    public async Task AceitaInvalido_ComTMaiusculoComoNoBanco_AceitaCpfInvalido()
    {
        Parametros("NaoValidar", aceitaInvalido: "True");
        var e = await _service.CriarAsync(Fisica("11111111111"));
        e.Should().NotBeNull();
        _repo.Verify(r => r.AddAsync(It.IsAny<Entidade>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AceitaInvalidoDesligado_RecusaCpfInvalido()
    {
        Parametros("NaoValidar", aceitaInvalido: "False");
        var act = () => _service.CriarAsync(Fisica("11111111111"));
        (await act.Should().ThrowAsync<Exception>()).Which.Message.Should().Contain("CPF inválido");
    }
}
