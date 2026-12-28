using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Versatus.Framework.Validation;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// docs/spec_entidade_parametros.md — EP-01 (TipoBloqueioCpfCnpjDuplicado), EP-02 (VerificarCpfCnpjCadastrado) e
/// EP-04 (ClienteConsumidor). Um teste por valor possível de cada parâmetro (Regra 21).
/// </summary>
public class EntidadeParametrosTests
{
    private const string Cpf = "52998224725";
    private const string Cnpj = "11222333000181";
    private const int IdFilial = 7;

    private readonly Mock<IEntidadeRepository> _repo = new();
    private readonly Mock<IParametroRepository> _par = new();
    private readonly Mock<IContextoExecucao> _ctx = new();
    private readonly EntidadeService _service;

    public EntidadeParametrosTests()
    {
        _ctx.SetupGet(c => c.IdEmpresa).Returns(1);
        _ctx.SetupGet(c => c.IdFilial).Returns(IdFilial);
        _service = new EntidadeService(_repo.Object, _par.Object, new Mock<IGeradorSequencial>().Object, _ctx.Object,
            new Mock<ILogger<EntidadeService>>().Object, null!, new ServiceCollection().BuildServiceProvider());
    }

    private void Parametro(string chave, string? valor) =>
        _par.Setup(p => p.GetParametroValorAsync(chave, It.IsAny<CancellationToken>())).ReturnsAsync(valor);

    private void Duplicadas(params EntidadeCpfCnpjDuplicado[] lista) =>
        _repo.Setup(r => r.ListarCpfCnpjDuplicadoAsync(It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<string>(),
            It.IsAny<FiltroInscricaoDuplicado?>(), It.IsAny<CancellationToken>())).ReturnsAsync(lista);

    private static EntidadeCpfCnpjDuplicado Outra(int id = 5, bool funcionario = false) =>
        new(id, "JOSE", null, true, false, false, null, null, funcionario);

    private static Entidade Fisica(int id = 9, string cpf = Cpf, bool funcionario = false) => new()
    {
        IdEntidade = id, Nome = "X", TipoPessoa = EntidadeTipoPessoa.Fisica, IsFuncionario = funcionario,
        PessoaFisica = new DadosPessoaFisica { IdEntidade = id, Cpf = cpf }
    };

    private async Task<List<ValidationError>> Validar(Entidade e, bool isNew, string? anterior = null)
    {
        var erros = new List<ValidationError>();
        await _service.ValidarCpfCnpjCadastradoAsync(e, isNew, anterior, erros, CancellationToken.None);
        return erros;
    }

    // ---- mensagem do legado

    [Fact]
    public void Mensagem_PessoaFisica_ComoNoLegado()
    {
        var msg = EntidadeService.MensagemCpfCnpjDuplicado(true, new[] { Outra(5), new(6, "ANA", null, false, false, false, null, null, false) });
        Assert.Equal("CPF já informado para a(s) seguinte(s) entidade(s):\r\n\r\n5 - JOSE  Ativo      \r\n6 - ANA  Inativo      \r\n", msg);
    }

    [Fact]
    public void Mensagem_PessoaJuridica_TrazRazaoSocialIeEIm()
    {
        var msg = EntidadeService.MensagemCpfCnpjDuplicado(false, new[] { new EntidadeCpfCnpjDuplicado(8, "LOJA", "LOJA LTDA", true, true, false, "123", null, false) });
        Assert.Equal("CNPJ já informado para a(s) seguinte(s) entidade(s):\r\n\r\n8 - LOJA (LOJA LTDA)  Ativo  IE: 123   \r\n", msg);
    }

    [Fact]
    public void Mensagem_SemDuplicadas_Null() => Assert.Null(EntidadeService.MensagemCpfCnpjDuplicado(true, []));

    // ---- EP-01 TipoBloqueioCpfCnpjDuplicado (NaoValidar / Avisar / BloquearSalvar / sem valor)

    [Fact]
    public async Task EP01_NaoValidar_NaoConfere()
    {
        Parametro("TipoBloqueioCpfCnpjDuplicado", "NaoValidar");
        Duplicadas(Outra());
        var e = Fisica();
        Assert.Empty(await Validar(e, isNew: true));
        Assert.Null(e.AvisoBloqueioCpfCnpj);
    }

    [Fact]
    public async Task EP01_SemValor_NaoConfere()
    {
        Parametro("TipoBloqueioCpfCnpjDuplicado", null);
        Duplicadas(Outra());
        var e = Fisica();
        Assert.Empty(await Validar(e, isNew: true));
        Assert.Null(e.AvisoBloqueioCpfCnpj);
    }

    [Fact]
    public async Task EP01_Avisar_GravaEDevolveOAviso()
    {
        Parametro("TipoBloqueioCpfCnpjDuplicado", "Avisar");
        Duplicadas(Outra());
        var e = Fisica();
        Assert.Empty(await Validar(e, isNew: true));
        Assert.StartsWith("CPF já informado para a(s) seguinte(s) entidade(s):", e.AvisoBloqueioCpfCnpj);
    }

    [Fact]
    public async Task EP01_BloquearSalvar_Recusa()
    {
        Parametro("TipoBloqueioCpfCnpjDuplicado", "BloquearSalvar");
        Duplicadas(Outra());
        var erro = Assert.Single(await Validar(Fisica(), isNew: true));
        Assert.Equal("Cpf", erro.Campo);
        Assert.StartsWith("CPF já informado", erro.Mensagem);
    }

    [Fact]
    public async Task EP01_BloquearSalvar_NaAlteracao_NaoBarra()
    {
        Parametro("TipoBloqueioCpfCnpjDuplicado", "BloquearSalvar");
        Duplicadas(Outra());
        Assert.Empty(await Validar(Fisica(), isNew: false, anterior: Cpf));
    }

    [Fact]
    public async Task EP01_FiltraFisicaTipoJuridicaIeEIm()
    {
        Parametro("TipoBloqueioCpfCnpjDuplicado", "BloquearSalvar");
        Duplicadas();
        var e = Fisica();
        e.PessoaFisica!.FisicaTipoJuridica = true;
        e.InscricaoEstadual = "111";
        e.InscricaoMunicipal = "222";
        Assert.Empty(await Validar(e, isNew: true));
        _repo.Verify(r => r.ListarCpfCnpjDuplicadoAsync(9, true, Cpf,
            It.Is<FiltroInscricaoDuplicado?>(f => f != null && f.FisicaTipoJuridica && f.InscricaoEstadual == "111" && f.InscricaoMunicipal == "222"),
            It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task EP01_PessoaJuridica_ConfereOCnpj()
    {
        Parametro("TipoBloqueioCpfCnpjDuplicado", "BloquearSalvar");
        Duplicadas(new EntidadeCpfCnpjDuplicado(8, "LOJA", "LOJA LTDA", true, true, false, null, null, false));
        var e = new Entidade { IdEntidade = 9, Nome = "Y", TipoPessoa = EntidadeTipoPessoa.Juridica, PessoaJuridica = new DadosPessoaJuridica { Cnpj = Cnpj } };
        var erro = Assert.Single(await Validar(e, isNew: true));
        Assert.Equal("Cnpj", erro.Campo);
        Assert.StartsWith("CNPJ já informado", erro.Mensagem);
    }

    [Fact]
    public async Task EP01_FuncionarioDemitido_NaoContaQuandoAEntidadeEFuncionario()
    {
        Parametro("TipoBloqueioCpfCnpjDuplicado", "BloquearSalvar");
        Duplicadas(Outra(5, funcionario: true));
        _repo.Setup(r => r.FuncionarioDemitidoAsync(5, IdFilial, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        Assert.Empty(await Validar(Fisica(funcionario: true), isNew: true));
    }

    [Fact]
    public async Task EP01_FuncionarioDemitido_ContaQuandoAEntidadeNaoEFuncionario()
    {
        Parametro("TipoBloqueioCpfCnpjDuplicado", "BloquearSalvar");
        Duplicadas(Outra(5, funcionario: true));
        _repo.Setup(r => r.FuncionarioDemitidoAsync(5, IdFilial, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        Assert.Single(await Validar(Fisica(funcionario: false), isNew: true));
    }

    // ---- EP-02 VerificarCpfCnpjCadastrado (True / False)

    [Fact]
    public async Task EP02_Desligado_NaoConfere()
    {
        Parametro("VerificarCpfCnpjCadastrado", "False");
        Duplicadas(Outra());
        Assert.Empty(await Validar(Fisica(), isNew: false, anterior: "11111111111"));
    }

    [Fact]
    public async Task EP02_Ligado_CpfNovoDuplicado_Recusa()
    {
        Parametro("VerificarCpfCnpjCadastrado", "True");
        Duplicadas(Outra());
        var erro = Assert.Single(await Validar(Fisica(), isNew: true));
        Assert.StartsWith("CPF já informado", erro.Mensagem);
        _repo.Verify(r => r.ListarCpfCnpjDuplicadoAsync(9, true, Cpf, null, It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task EP02_Ligado_AlteracaoComCpfIgual_NaoConfere()
    {
        Parametro("VerificarCpfCnpjCadastrado", "True");
        Duplicadas(Outra());
        Assert.Empty(await Validar(Fisica(), isNew: false, anterior: Cpf));
    }

    [Fact]
    public async Task EP02_Ligado_AlteracaoComCpfNovoDuplicado_Recusa()
    {
        Parametro("VerificarCpfCnpjCadastrado", "true");
        Duplicadas(Outra());
        Assert.Single(await Validar(Fisica(), isNew: false, anterior: "11111111111"));
    }

    // ---- EP-04 ClienteConsumidor (sem valor / outra entidade / a própria)

    private void Consumidor(string? valor) =>
        _par.Setup(p => p.GetParametroValorAsync("ClienteConsumidor", 1, IdFilial, It.IsAny<CancellationToken>())).ReturnsAsync(valor);

    [Fact]
    public async Task EP04_SemValor_Permite()
    {
        Consumidor(null);
        Assert.Null(await _service.MotivoBloqueioAlteracaoAsync(9));
    }

    [Fact]
    public async Task EP04_OutraEntidade_Permite()
    {
        Consumidor("3");
        Assert.Null(await _service.MotivoBloqueioAlteracaoAsync(9));
    }

    [Fact]
    public async Task EP04_AProprioClienteConsumidor_Recusa()
    {
        Consumidor("9");
        Assert.Equal(EntidadeService.MsgClienteConsumidor, await _service.MotivoBloqueioAlteracaoAsync(9));
    }

    // ---- leitura dos parâmetros pela tela: escopo da empresa e filial do usuário

    [Fact]
    public async Task ParametroService_LeNoEscopoDoUsuario()
    {
        _par.Setup(p => p.GetParametroValorAsync("TipoPessoaPadraoEntidade", 1, IdFilial, It.IsAny<CancellationToken>())).ReturnsAsync("Juridica");
        var svc = new ParametroService(_par.Object, null!, new Mock<IGeradorSequencial>().Object, _ctx.Object);
        Assert.Equal("Juridica", await svc.ObterValorAsync("TipoPessoaPadraoEntidade"));
    }

    [Fact]
    public async Task ParametroService_NivelPerfil_Null()
    {
        _par.Setup(p => p.GetParametroValorAsync("ConceitoPadraoClienteNovo", 1, IdFilial, It.IsAny<CancellationToken>())).ThrowsAsync(new NotSupportedException());
        var svc = new ParametroService(_par.Object, null!, new Mock<IGeradorSequencial>().Object, _ctx.Object);
        Assert.Null(await svc.ObterValorAsync("ConceitoPadraoClienteNovo"));
    }
}
