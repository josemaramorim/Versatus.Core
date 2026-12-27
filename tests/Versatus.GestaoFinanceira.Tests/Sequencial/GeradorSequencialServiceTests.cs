using System.Data.Common;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.Framework.Context;
using Versatus.Framework.Repositories;
using Versatus.Framework.Sequences;
using Versatus.Infra.Data.Context;
using Versatus.Infra.Data.Repositories;

namespace Versatus.GestaoFinanceira.Tests.Sequencial;

/// <summary>
/// fix/sequencial-transacao — o escopo do sequencial (GetWhereSequencialItem do legado) e a escolha da transação.
/// O SQL contra GLOSEQUENCIAL/GLOSEQUENCIALITEM está em SequenciaRepositoryBancoRealTests.
/// </summary>
public sealed class GeradorSequencialServiceTests
{
    private readonly Mock<ISequenciaRepository> _repositorio = new();
    private readonly Mock<IContextoExecucao> _contexto = new();

    public GeradorSequencialServiceTests()
    {
        _contexto.SetupGet(x => x.IdEmpresa).Returns(3);
        _contexto.SetupGet(x => x.IdFilial).Returns(10);
    }

    private GeradorSequencialService Gerador() => new(_repositorio.Object, _contexto.Object);

    [Fact]
    public async Task Filial_usa_so_a_filial_logada()
    {
        _repositorio.Setup(x => x.ProximoAsync("Documento", SequencialTipo.Filial, null, 10, It.IsAny<CancellationToken>())).ReturnsAsync(7);

        (await Gerador().ProximoAsync("Documento", SequencialTipo.Filial)).Should().Be(7);
    }

    [Fact]
    public async Task Empresa_usa_so_a_empresa_logada()
    {
        _repositorio.Setup(x => x.ProximoAsync("Cliente", SequencialTipo.Empresa, 3, null, It.IsAny<CancellationToken>())).ReturnsAsync(4);

        (await Gerador().ProximoAsync("Cliente", SequencialTipo.Empresa)).Should().Be(4);
    }

    [Fact]
    public async Task Geral_nao_filtra_empresa_nem_filial()
    {
        _repositorio.Setup(x => x.ProximoAsync("Sistema", SequencialTipo.Geral, null, null, It.IsAny<CancellationToken>())).ReturnsAsync(2);

        (await Gerador().ProximoAsync("Sistema", SequencialTipo.Geral)).Should().Be(2);
    }

    [Fact]
    public async Task SetValor_grava_o_valor_no_escopo()
    {
        await Gerador().SetValorAsync("Documento", SequencialTipo.Filial, 50);

        _repositorio.Verify(x => x.DefinirValorAsync("Documento", SequencialTipo.Filial, null, 10, 50, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Duas_transacoes_abertas_na_requisicao_recusam_com_erro_de_infraestrutura()
    {
        var a = new Mock<IParticipanteTransacao>();
        a.SetupGet(x => x.TransacaoAtiva).Returns(Mock.Of<DbTransaction>());
        var b = new Mock<IParticipanteTransacao>();
        b.SetupGet(x => x.TransacaoAtiva).Returns(Mock.Of<DbTransaction>());
        using var context = new VersatusDbContext(new DbContextOptionsBuilder<VersatusDbContext>().UseSqlServer("Server=.;Database=nenhum").Options);

        var acao = () => new SequenciaRepository(context, [a.Object, b.Object]).ProximoAsync("Documento", SequencialTipo.Filial, null, 1);

        await acao.Should().ThrowAsync<InvalidOperationException>().WithMessage("*mais de uma transação aberta*");
    }
}
