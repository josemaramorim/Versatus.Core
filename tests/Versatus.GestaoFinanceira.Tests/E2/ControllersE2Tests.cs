using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.Framework.Pagination;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Api.Controllers;
using Versatus.GestaoFinanceira.Application.Handlers.Periodo;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Domain.Dominio;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E2;

/// <summary>
/// E2-T06 — controllers E2 (contracts/dominio-periodo.md): mapeamento HTTP (200/201/204/400/404) com o
/// serviço mockado e, nas operações de período, DTO → comando → handler real (InMemory) → DTO de resposta.
/// As regras (VAL/OP) já têm teste próprio no E2-T04/T05; aqui só se prova que o contrato chega a elas.
/// </summary>
public class ControllersE2Tests
{
    private static readonly ValidationError Erro = new("Campo", "Mensagem de negócio.");

    private static DominioDto DominioDto(int id = 1) => new(id, CenarioE2.Filial, 1, null, "Caixa", true, false, false, false, false,
        false, false, false, null, null, null, null, [], [], null, null, null, null, null, null);

    private static string Mensagem(IActionResult r)
    {
        var corpo = r.Should().BeOfType<BadRequestObjectResult>().Subject.Value!;
        return (string)corpo.GetType().GetProperty("message")!.GetValue(corpo)!;
    }

    private static T Corpo<T>(IActionResult r) => (T)r.Should().BeOfType<OkObjectResult>().Subject.Value!;

    // ======================= DominioController (serviço mockado) ===================================

    [Fact]
    public async Task Dominio_Paginado_RepassaFiltroERetorna200()
    {
        var service = new Mock<IDominioService>();
        var filtro = new FiltroDominioDto("cx", true, 2, 5);
        service.Setup(x => x.ListarPaginadoAsync(filtro, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PagedResult<DominioListaDto>([new(1, CenarioE2.Filial, "Caixa", 1, true, null)], 1));

        var r = await new DominioController(service.Object).ListarPaginado(filtro, default);

        Corpo<PagedResult<DominioListaDto>>(r).Items.Should().ContainSingle();
    }

    [Fact]
    public async Task Dominio_Get_Inexistente_Retorna404()
    {
        var r = await new DominioController(Mock.Of<IDominioService>()).ObterPorId(CenarioE2.Filial, 9, default);

        r.Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task Dominio_Post_Valido_Retorna201ComRotaDoRecurso()
    {
        var service = new Mock<IDominioService>();
        service.Setup(x => x.CriarAsync(It.IsAny<SalvarDominioDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<DominioDto>.Ok(DominioDto(100)));

        var r = await new DominioController(service.Object).Criar(CenarioE2.Dto(), default);

        var criado = r.Should().BeOfType<CreatedAtActionResult>().Subject;
        criado.ActionName.Should().Be(nameof(DominioController.ObterPorId));
        criado.RouteValues.Should().Contain("id", 100).And.Contain("idFilial", CenarioE2.Filial);
    }

    [Fact]
    public async Task Dominio_Post_FalhaDeNegocio_Retorna400ComMensagem()
    {
        var service = new Mock<IDominioService>();
        service.Setup(x => x.CriarAsync(It.IsAny<SalvarDominioDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<DominioDto>.Fail(Erro));

        var r = await new DominioController(service.Object).Criar(CenarioE2.Dto(), default);

        Mensagem(r).Should().Be(Erro.Mensagem);
    }

    [Fact]
    public async Task Dominio_PutEDelete_Inexistente_Retorna404SemChamarOServico()
    {
        var service = new Mock<IDominioService>(MockBehavior.Loose);
        var controller = new DominioController(service.Object);

        (await controller.Atualizar(CenarioE2.Filial, 9, CenarioE2.Dto(), default)).Should().BeOfType<NotFoundResult>();
        (await controller.Excluir(CenarioE2.Filial, 9, default)).Should().BeOfType<NotFoundResult>();
        service.Verify(x => x.AtualizarAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<SalvarDominioDto>(), It.IsAny<CancellationToken>()), Times.Never);
        service.Verify(x => x.ExcluirAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Dominio_Put_Valido_Retorna200EFalha_Retorna400()
    {
        var service = new Mock<IDominioService>();
        service.Setup(x => x.ObterPorIdAsync(1, CenarioE2.Filial, It.IsAny<CancellationToken>())).ReturnsAsync(DominioDto());
        service.SetupSequence(x => x.AtualizarAsync(1, CenarioE2.Filial, It.IsAny<SalvarDominioDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<DominioDto>.Ok(DominioDto()))
            .ReturnsAsync(Result<DominioDto>.Fail(Erro));
        var controller = new DominioController(service.Object);

        Corpo<DominioDto>(await controller.Atualizar(CenarioE2.Filial, 1, CenarioE2.Dto(), default)).IdDominio.Should().Be(1);
        Mensagem(await controller.Atualizar(CenarioE2.Filial, 1, CenarioE2.Dto(), default)).Should().Be(Erro.Mensagem);
    }

    [Fact]
    public async Task Dominio_Delete_Valido_Retorna204EComVinculo_Retorna400()
    {
        var service = new Mock<IDominioService>();
        service.Setup(x => x.ObterPorIdAsync(1, CenarioE2.Filial, It.IsAny<CancellationToken>())).ReturnsAsync(DominioDto());
        service.SetupSequence(x => x.ExcluirAsync(1, CenarioE2.Filial, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ValidationResult.Ok())
            .ReturnsAsync(ValidationResult.Fail(Erro));
        var controller = new DominioController(service.Object);

        (await controller.Excluir(CenarioE2.Filial, 1, default)).Should().BeOfType<NoContentResult>();
        Mensagem(await controller.Excluir(CenarioE2.Filial, 1, default)).Should().Be(Erro.Mensagem);
    }

    [Fact]
    public async Task Dominio_UltimoFechamentoEDoUsuario_SemDado_Retorna404()
    {
        var controller = new DominioController(Mock.Of<IDominioService>());

        (await controller.ObterUltimoFechamento(CenarioE2.Filial, 1, default)).Should().BeOfType<NotFoundResult>();
        (await controller.ObterDoUsuario(null, default)).Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task Dominio_DoUsuario_RepassaUsuarioInformado()
    {
        var service = new Mock<IDominioService>();
        service.Setup(x => x.ObterDominioDoUsuarioAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(DominioDto(3));

        var r = await new DominioController(service.Object).ObterDoUsuario(7, default);

        Corpo<DominioDto>(r).IdDominio.Should().Be(3);
    }

    [Fact]
    public async Task Dominio_UsuarioPadrao_Ok200EFalha400()
    {
        var service = new Mock<IDominioService>();
        service.SetupSequence(x => x.ObterUsuarioPadraoAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<int?>.Ok(9))
            .ReturnsAsync(Result<int?>.Fail(Erro));
        var controller = new DominioController(service.Object);

        Corpo<UsuarioPadraoDto>(await controller.ObterUsuarioPadrao(default)).IdUsuario.Should().Be(9);
        Mensagem(await controller.ObterUsuarioPadrao(default)).Should().Be(Erro.Mensagem);
    }

    [Fact]
    public async Task Dominio_Central_Retorna200()
    {
        var service = new Mock<IDominioService>();
        service.Setup(x => x.ObterCentralAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new CentralDominioDto(true, false, [], [], []));

        var r = await new DominioController(service.Object).ObterCentral(default);

        Corpo<CentralDominioDto>(r).PodeAbrir.Should().BeTrue();
    }

    // ======================= DominioPeriodoController — consultas ==================================

    [Fact]
    public async Task Periodo_StatusAtualCaixasEPermissao_Retornam200()
    {
        var periodos = new Mock<IPeriodosAbertosService>();
        periodos.Setup(x => x.PeriodoAbertoAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(PeriodoStatus.Aberto);
        periodos.Setup(x => x.RetornarIdPeriodoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Result<int?>.Ok(20));
        periodos.Setup(x => x.ListarCaixasComPeriodoAbertoAsync(It.IsAny<CancellationToken>())).ReturnsAsync([1, 3]);
        periodos.Setup(x => x.PodeEditarCaixaBancoAsync(true, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var controller = new DominioPeriodoController(periodos.Object);

        Corpo<PeriodoStatusDto>(await controller.ObterStatus(7, default)).Status.Should().Be(PeriodoStatus.Aberto);
        Corpo<PeriodoAtualDto>(await controller.ObterAtual(default)).IdDominioPeriodo.Should().Be(20);
        Corpo<IReadOnlyList<int>>(await controller.ListarCaixasAbertos(default)).Should().Equal(1, 3);
        Corpo<PodeEditarCaixaBancoDto>(await controller.PodeEditarCaixaBanco(true, default)).Pode.Should().BeTrue();
    }

    [Fact]
    public async Task Periodo_Atual_Falha_Retorna400()
    {
        var periodos = new Mock<IPeriodosAbertosService>();
        periodos.Setup(x => x.RetornarIdPeriodoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Result<int?>.Fail(Erro));

        Mensagem(await new DominioPeriodoController(periodos.Object).ObterAtual(default)).Should().Be(Erro.Mensagem);
    }

    [Fact]
    public async Task Periodo_InfoEValorAbertura_Retornam200()
    {
        var periodos = new Mock<IPeriodosAbertosService>();
        periodos.Setup(x => x.ObterInfoPeriodoAsync(20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InfoPeriodoDto(PeriodoStatus.Aberto, 5, 2, "Usuário 5", "Caixa 2"));
        var dominios = new Mock<IDominioService>();
        dominios.Setup(x => x.ObterValorAberturaAsync(20, It.IsAny<CancellationToken>())).ReturnsAsync(150m);
        var controller = new DominioPeriodoController(periodos.Object);

        Corpo<InfoPeriodoDto>(await controller.ObterInfo(20, default)).IdCaixaBanco.Should().Be(2);
        Corpo<ValorAberturaDto>(await controller.ObterValorAbertura(20, dominios.Object, default)).Valor.Should().Be(150m);
    }

    [Fact]
    public async Task Periodo_ConferenciaDoFechamento_MapeiaFormasInformadasETotais()
    {
        using var c = new CenarioE2();
        c.Resumos.Setup(x => x.ListarAsync(20, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new ResumoFormaPagto(20, "Dinheiro", FormaPagtoTipo.Dinheiro, 300m, 0m)]);

        var r = await new DominioPeriodoController(Mock.Of<IPeriodosAbertosService>())
            .ConferirFechamento(20, [new FormaInformadaDto((int)FormaPagtoTipo.Dinheiro, 0, 290m)], c.FechamentoService(), default);

        var dto = Corpo<FechamentoPeriodoDto>(r);
        var forma = dto.Formas.Single();
        (forma.TipoFormaPagto, forma.Saldo, forma.ValorCalculado, forma.ValorInformado, forma.ValorConferencia, forma.Diferenca)
            .Should().Be((122, 300m, 300m, 290m, 290m, -10m));
        dto.Divergentes.Should().ContainSingle();
        (dto.TotalCalculado, dto.TotalConferencia).Should().Be((300m, 290m));
    }

    [Fact]
    public async Task Periodo_ConferenciaDoFechamento_ChequePendenteDoE9_Retorna400()
    {
        using var c = new CenarioE2();
        c.Resumos.Setup(x => x.ListarAsync(20, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new ResumoFormaPagto(20, "Cheque", FormaPagtoTipo.ChequeEmpresa, 0m, 0m)]);
        c.Cheques.Setup(x => x.ListarFolhasTalaoDoPeriodoAsync(20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<IReadOnlyList<ChequePeriodo>>.Fail(Erro));

        var r = await new DominioPeriodoController(Mock.Of<IPeriodosAbertosService>()).ConferirFechamento(20, null, c.FechamentoService(), default);

        Mensagem(r).Should().Be(Erro.Mensagem);
    }

    // ======================= DominioPeriodoController — operações (handler real) ====================
    // Hierarquia (a mesma de PeriodoOperationTests): domínio 1 = padrão (usuário 9, caixa 1, período 10,
    // R$ 500); domínio 2 = do logado (5, caixa 2, pai = 1); domínio 3 = filho do 2 (usuário 7, caixa 3).

    private static async Task<CenarioE2> HierarquiaAsync(Action<Dominio>? logado = null, int? periodoLogado = null, int? periodoFilho = null)
    {
        var c = new CenarioE2();
        c.ConfigurarDominioEOperacoes();

        var padrao = CenarioE2.NovoDominio(1, idCaixa: 1, idPeriodo: 10, usuarios: 9);
        padrao.SaldoDinheiro = 500m;
        var dois = CenarioE2.NovoDominio(2, idCaixa: 2, idPeriodo: periodoLogado, usuarios: CenarioE2.Usuario);
        dois.AdicionarResponsavel(CenarioE2.Responsavel(2, 1));
        logado?.Invoke(dois);
        var tres = CenarioE2.NovoDominio(3, idCaixa: 3, idPeriodo: periodoFilho, usuarios: 7);
        tres.AdicionarResponsavel(CenarioE2.Responsavel(3, 2));

        var entidades = new List<object> { CenarioE2.Caixa(1), CenarioE2.Caixa(2), CenarioE2.Caixa(3), padrao, dois, tres, CenarioE2.Periodo(10, 1) };
        if (periodoLogado is int p2)
            entidades.Add(CenarioE2.Periodo(p2, 2));
        if (periodoFilho is int p3)
            entidades.Add(CenarioE2.Periodo(p3, 3));
        await c.SemearAsync([.. entidades]);
        return c;
    }

    private static DominioPeriodoController Controller() => new(Mock.Of<IPeriodosAbertosService>());

    [Fact]
    public async Task Periodo_Abrir_Valido_Retorna200ComPeriodoGravado()
    {
        using var c = await HierarquiaAsync(d => d.AbrirPeriodo = true);

        var r = await Controller().Abrir(new AbrirPeriodoDto(CenarioE2.Usuario, 9, 100m), c.AbrirPeriodo(), default);

        var id = Corpo<OperacaoPeriodoDto>(r).IdDominioPeriodo;
        (await c.ReadContext.DominioPeriodos.SingleAsync(p => p.IdDominioPeriodo == id)).IdDominio.Should().Be(2);
        (await c.ReadContext.DominioPeriodoLactos.SingleAsync()).Valor.Should().Be(100m);
    }

    [Fact]
    public async Task Periodo_Abrir_FalhaDeNegocio_Retorna400ComMensagemDoLegado()
    {
        using var c = await HierarquiaAsync(d => d.AbrirPeriodo = true);

        var r = await Controller().Abrir(new AbrirPeriodoDto(CenarioE2.Usuario, CenarioE2.Usuario, 0m), c.AbrirPeriodo(), default);

        Mensagem(r).Should().Be(MensagensPeriodo.CaixaIgualSangria);
        (await c.ReadContext.DominioPeriodos.CountAsync()).Should().Be(1, "nada gravado além do período do padrão");
    }

    [Fact]
    public async Task Periodo_Fechar_Valido_LevaAsFormasInformadasAoFechamento()
    {
        using var c = await HierarquiaAsync(d => { d.FecharPeriodo = true; d.SaldoDinheiro = 300m; }, periodoLogado: 20);
        c.Resumos.Setup(x => x.ListarAsync(20, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new ResumoFormaPagto(20, "Dinheiro", FormaPagtoTipo.Dinheiro, 300m, 0m)]);

        var r = await Controller().Fechar(new FecharPeriodoDto(CenarioE2.Usuario, 9, [new FormaInformadaDto((int)FormaPagtoTipo.Dinheiro, 0, 290m)]),
            c.FecharPeriodo(), default);

        Corpo<OperacaoPeriodoDto>(r).IdDominioPeriodo.Should().Be(20);
        var fechamento = (await c.ReadContext.DominioPeriodos.Include(p => p.Fechamentos).SingleAsync(p => p.IdDominioPeriodo == 20)).Fechamentos.Single();
        (fechamento.TipoForma, fechamento.ValorCalculado, fechamento.ValorInformado).Should().Be((FormaPagtoTipo.Dinheiro, 300m, 290m));
    }

    [Fact]
    public async Task Periodo_Fechar_PeriodoDoLogadoSemAbertura_Retorna400()
    {
        using var c = await HierarquiaAsync(d => d.FecharPeriodo = true);

        var r = await Controller().Fechar(new FecharPeriodoDto(CenarioE2.Usuario, 9, null), c.FecharPeriodo(), default);

        r.Should().BeOfType<BadRequestObjectResult>("o período do logado não está aberto");
    }

    [Fact]
    public async Task Periodo_SuprimentoDinheiro_Valido_Retorna200ComLancto()
    {
        using var c = await HierarquiaAsync(d => d.SaldoDinheiro = 300m, periodoLogado: 20, periodoFilho: 30);
        c.Periodos.Setup(x => x.ObterInfoPeriodoAsync(30, It.IsAny<CancellationToken>())).ReturnsAsync(new InfoPeriodoDto(PeriodoStatus.Aberto, 7, 3, "", ""));

        var r = await Controller().SuprimentoDinheiro(new SuprimentoDinheiroDto(7, 50m), c.SuprimentoDinheiro(), default);

        var id = Corpo<LanctoPeriodoDto>(r).IdDominioPeriodoLacto;
        (await c.ReadContext.DominioPeriodoLactos.SingleAsync()).Should().Match<DominioPeriodoLacto>(l => l.IdDominioPeriodoLacto == id && l.Valor == 50m);
    }

    [Fact]
    public async Task Periodo_SuprimentoDinheiro_ValorZero_Retorna400()
    {
        using var c = await HierarquiaAsync(d => d.SaldoDinheiro = 300m, periodoLogado: 20, periodoFilho: 30);
        c.Periodos.Setup(x => x.ObterInfoPeriodoAsync(30, It.IsAny<CancellationToken>())).ReturnsAsync(new InfoPeriodoDto(PeriodoStatus.Aberto, 7, 3, "", ""));

        var r = await Controller().SuprimentoDinheiro(new SuprimentoDinheiroDto(7, 0m), c.SuprimentoDinheiro(), default);

        Mensagem(r).Should().Be(MensagensPeriodo.SuprimentoValorZero);
    }

    [Fact]
    public async Task Periodo_AbrirPadrao_LevaDescricaoEUsuariosAoHandler()
    {
        using var c = new CenarioE2();
        c.ConfigurarDominioEOperacoes();
        await c.SemearAsync(CenarioE2.Caixa(1));

        var r = await Controller().AbrirPadrao(new AbrirDominioPadraoDto(null, " ", 1, [new DominioUsuarioItemDto(9, true)], null),
            c.AbrirPadrao(), default);

        Mensagem(r).Should().Be(MensagensPeriodo.PadraoInformarDescricao);
    }

    [Fact]
    public async Task Periodo_FecharPadrao_SemDominioPadrao_Retorna400()
    {
        using var c = new CenarioE2();
        c.Parametro("DOMINIOPADRAO", "0");

        var r = await Controller().FecharPadrao(c.FecharPadrao(), default);

        Mensagem(r).Should().Be(MensagensPeriodo.AbrirPadrao);
    }
}
