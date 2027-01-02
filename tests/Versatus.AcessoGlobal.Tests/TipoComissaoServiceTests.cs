using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>Tipo de comissão — spec docs/spec_ftipocomissao.md v1.0 (TC-01..08, TR-01..04, TC-D2..D7).</summary>
public class TipoComissaoServiceTests : IDisposable
{
    private const int Usuario = 7;
    private static readonly DateTime Hoje = new(2027, 1, 2, 10, 30, 0);

    private readonly SqliteConnection _connection;
    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly Mock<IGeradorSequencial> _seq = new();
    private readonly Mock<ITabelaReferencias> _ref = new();
    private readonly Mock<IParametroRepository> _par = new();
    private readonly Mock<IContextoExecucao> _ctx = new();
    private readonly TipoComissaoService _service;
    private int _id = 10, _idRegra = 100;
    private string? _calculo;

    private sealed class Relogio : TipoComissaoService
    {
        public Relogio(AcessoGlobalDbContext c, AcessoGlobalReadDbContext r, IGeradorSequencial g, ITabelaReferencias t,
            IParametroRepository p, IContextoExecucao x) : base(c, r, g, t, p, x) { }
        protected override DateTime Agora() => Hoje;
    }

    public TipoComissaoServiceTests()
    {
        _connection = new SqliteConnection("Filename=:memory:");
        _connection.Open();
        _context = new AcessoGlobalDbContext(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _read = new AcessoGlobalReadDbContext(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>().UseSqlite(_connection).Options);
        _context.Usuarios.Add(new Versatus.AcessoGlobal.Domain.Security.Usuario { IdUsuario = Usuario, Login = "u7", Nome = "Beltrano" });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();

        _ctx.SetupGet(c => c.IdUsuario).Returns(Usuario);
        _ctx.SetupGet(c => c.IdEmpresa).Returns(1);
        _ctx.SetupGet(c => c.IdFilial).Returns(11);
        _seq.Setup(s => s.ProximoAsync("TipoComissao", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(() => _id++);
        _seq.Setup(s => s.ProximoAsync("TipoComissaoRegra", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(() => _idRegra++);
        _par.Setup(p => p.GetParametroValorAsync("CalculoComissao", 1, 11, It.IsAny<CancellationToken>())).ReturnsAsync(() => _calculo);
        _service = new Relogio(_context, _read, _seq.Object, _ref.Object, _par.Object, _ctx.Object);
    }

    public void Dispose()
    {
        _read.Dispose();
        _context.Dispose();
        _connection.Dispose();
    }

    private static SalvarTipoComissaoDto Dto(decimal venda = 100, decimal receb = 0, decimal pedido = 0, string? descricao = "Venda",
        List<TipoComissaoRegraDto>? regras = null) => new()
    {
        Descricao = descricao, PercentualVenda = venda, PercentualRecebimento = receb, PercentualPedido = pedido, Regras = regras,
    };

    [Fact]
    public void TC01_NovoNasceAtivoCom100NaVenda()
    {
        var t = new TipoComissao();
        Assert.True(t.Ativo);
        Assert.Equal(100m, t.PercentualVenda);
        Assert.Equal(0m, t.PercentualRecebimento + t.PercentualPedido);
    }

    [Theory]
    [InlineData(-1, 0, 0, "PercentualVenda")]
    [InlineData(0, 101, 0, "PercentualRecebimento")]
    [InlineData(100, 0, -0.01, "PercentualPedido")]
    public async Task TC02_PercentualForaDaFaixaRecusa(decimal v, decimal r, decimal p, string campo)
    {
        var res = await _service.CriarAsync(Dto(v, r, p));
        Assert.False(res.IsSuccess);
        var e = Assert.Single(res.Errors);
        Assert.Equal(campo, e.Campo);
        Assert.Equal(TipoComissaoService.MsgValorForaFaixa, e.Mensagem);
    }

    [Theory]
    [InlineData(50, 40, 0)]
    [InlineData(50, 50, 10)] // TC-06: o pedido escondido entra na soma
    [InlineData(0, 0, 0)]
    public async Task TC03_SomaDiferenteDe100Recusa(decimal v, decimal r, decimal p)
    {
        var res = await _service.CriarAsync(Dto(v, r, p));
        Assert.Equal(TipoComissaoService.MsgSoma, Assert.Single(res.Errors).Mensagem);
    }

    [Theory]
    [InlineData(100, 0, 0)]
    [InlineData(50, 50, 0)]
    [InlineData(33.3333, 33.3333, 33.3334)]
    public async Task TC03_SomaIgualA100Grava(decimal v, decimal r, decimal p)
    {
        _calculo = "897";
        var res = await _service.CriarAsync(Dto(v, r, p));
        Assert.True(res.IsSuccess);
        var t = await _read.TiposComissao.SingleAsync();
        Assert.Equal(((decimal?)v, (decimal?)r, (decimal?)p), (t.PercentualVenda, t.PercentualRecebimento, t.PercentualPedido));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task TC05_DescricaoObrigatoria(string? d)
    {
        var res = await _service.CriarAsync(Dto(descricao: d));
        Assert.Equal(TipoComissaoService.MsgDescricaoObrigatoria, Assert.Single(res.Errors).Mensagem);
    }

    [Fact]
    public async Task TCD3_DescricaoCortadaEm100()
    {
        _calculo = "898";
        var res = await _service.CriarAsync(Dto(descricao: " " + new string('x', 120)));
        Assert.Equal(100, res.Value!.Descricao.Length);
    }

    [Fact]
    public async Task TC04_AuditoriaNaInclusaoENaAlteracao()
    {
        var criado = (await _service.CriarAsync(Dto())).Value!;
        Assert.Equal("7 - Beltrano", criado.UsuarioInclusao);
        Assert.Equal(Hoje.Date, criado.DataInclusao);
        Assert.Equal(Hoje, criado.HoraInclusao);
        Assert.Null(criado.UsuarioAlteracao);
        _context.ChangeTracker.Clear();

        var alterado = (await _service.AtualizarAsync(criado.IdTipoComissao, Dto(50, 50, descricao: "Metade"))).Value!;
        Assert.Equal("Metade", alterado.Descricao);
        Assert.Equal("7 - Beltrano", alterado.UsuarioInclusao);
        Assert.Equal("7 - Beltrano", alterado.UsuarioAlteracao);
        Assert.Equal(Hoje.Date, alterado.DataAlteracao);
    }

    [Theory]
    [InlineData(null, true)]   // sem valor: avisa
    [InlineData("896", true)]  // Simples: avisa
    [InlineData("897", false)] // Intermediário
    [InlineData("898", false)] // Avançado
    public async Task TC08_AvisoDoCalculoComissao_NaoImpedeGravar(string? valor, bool avisa)
    {
        _calculo = valor;
        var res = await _service.CriarAsync(Dto());
        Assert.True(res.IsSuccess);
        Assert.Equal(avisa ? TipoComissaoService.AvisoCalculo : null, res.Value!.Aviso);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("896", false)]
    [InlineData("897", false)]
    [InlineData("898", true)]
    public async Task TC07_AbaTipoRegraSoComAvancado(string? valor, bool mostra)
    {
        _calculo = valor;
        var c = await _service.ContextoAsync();
        Assert.Equal(mostra, c.MostraRegras);
        Assert.Equal(valor == null ? null : int.Parse(valor), c.CalculoComissao);
    }

    [Theory]
    [InlineData(nameof(TipoComissaoRegraDto.UsaComissionado), 2)]
    [InlineData(nameof(TipoComissaoRegraDto.UsaEstoque), 4)]
    [InlineData(nameof(TipoComissaoRegraDto.UsaTabelaPreco), 8)]
    [InlineData(nameof(TipoComissaoRegraDto.UsaGrupo), 16)]
    [InlineData(nameof(TipoComissaoRegraDto.UsaEstado), 32)]
    [InlineData(nameof(TipoComissaoRegraDto.UsaQtde), 64)]
    [InlineData(nameof(TipoComissaoRegraDto.UsaValor), 128)]
    [InlineData(nameof(TipoComissaoRegraDto.UsaCondicaoPagamento), 256)]
    [InlineData(nameof(TipoComissaoRegraDto.UsaAreaVenda), 512)]
    [InlineData(nameof(TipoComissaoRegraDto.UsaTipoComissao), 1024)]
    [InlineData(nameof(TipoComissaoRegraDto.UsaDesconto), 2048)]
    [InlineData(nameof(TipoComissaoRegraDto.UsaAcrescimo), 4096)]
    [InlineData(nameof(TipoComissaoRegraDto.UsaLinha), 8192)]
    [InlineData(nameof(TipoComissaoRegraDto.UsaFabricante), 16384)]
    public void TR03_ValorBinarioDeCadaFiltro(string marca, int valor)
    {
        var r = new TipoComissaoRegraDto();
        typeof(TipoComissaoRegraDto).GetProperty(marca)!.SetValue(r, true);
        Assert.Equal(valor, TipoComissaoService.ValorBinario(r));
        Assert.True(TipoComissaoService.TemFiltro(r));
    }

    [Fact]
    public void TR03_ValorBinarioSomaOsFiltros_EMarcasDeAplicacaoNaoContam()
    {
        var r = new TipoComissaoRegraDto { UsaComissionado = true, UsaFabricante = true, AssumirPercentual = true,
            UtilizaPercentualPadrao = true, SairRegraComissao = true };
        Assert.Equal(2 + 16384, TipoComissaoService.ValorBinario(r));
        Assert.False(TipoComissaoService.TemFiltro(new TipoComissaoRegraDto { AssumirPercentual = true }));
    }

    [Fact]
    public async Task TR02_RegraSemFiltroRecusa()
    {
        var res = await _service.CriarAsync(Dto(regras: [new TipoComissaoRegraDto { Prioridade = 1, SairRegraComissao = true }]));
        Assert.Equal(TipoComissaoService.MsgFiltroRegra, Assert.Single(res.Errors).Mensagem);
    }

    [Fact]
    public async Task TRD6_RegrasIncluidasAlteradasExcluidasPelaLista_OrdemPorPrioridade_EquipeZero()
    {
        var criado = (await _service.CriarAsync(Dto(regras:
        [
            new TipoComissaoRegraDto { Prioridade = 2, UsaGrupo = true },
            new TipoComissaoRegraDto { Prioridade = 1, UsaEstado = true, UsaValor = true },
        ]))).Value!;
        Assert.Equal([1, 2], criado.Regras.Select(r => r.Prioridade));
        Assert.Equal([32 + 128, 16], criado.Regras.Select(r => r.ValorBinario));
        Assert.All(await _read.TiposComissaoRegra.ToListAsync(), r => Assert.False(r.UsaEquipe));
        _context.ChangeTracker.Clear();

        var primeira = criado.Regras[0];
        var alterado = (await _service.AtualizarAsync(criado.IdTipoComissao, Dto(regras:
        [
            primeira with { UsaEstado = false }, // fica, alterada
            new TipoComissaoRegraDto { Prioridade = 3, UsaLinha = true }, // nova
        ]))).Value!; // a de prioridade 2 sai
        Assert.Equal([(primeira.IdTipoComissaoRegra, 128), (102, 8192)],
            alterado.Regras.Select(r => (r.IdTipoComissaoRegra, r.ValorBinario)));
    }

    [Fact]
    public async Task TRD6_ListaAusenteNaoMexeNasRegras()
    {
        var criado = (await _service.CriarAsync(Dto(regras: [new TipoComissaoRegraDto { Prioridade = 1, UsaGrupo = true }]))).Value!;
        _context.ChangeTracker.Clear();
        var alterado = (await _service.AtualizarAsync(criado.IdTipoComissao, Dto(descricao: "Outro"))).Value!;
        Assert.Single(alterado.Regras);
    }

    [Fact]
    public async Task TCD6_ExcluirTipoExcluiAsRegras()
    {
        var criado = (await _service.CriarAsync(Dto(regras: [new TipoComissaoRegraDto { Prioridade = 1, UsaGrupo = true }]))).Value!;
        _context.ChangeTracker.Clear();
        var res = await _service.ExcluirAsync(criado.IdTipoComissao);
        Assert.True(res.IsSuccess);
        Assert.Empty(await _read.TiposComissao.ToListAsync());
        Assert.Empty(await _read.TiposComissaoRegra.ToListAsync());
        _ref.Verify(r => r.EmUsoAsync("GLOTIPOCOMISSAO", criado.IdTipoComissao,
            It.Is<IReadOnlyCollection<string>>(i => i.Single() == "GLOTIPOCOMISSAOREGRA"), It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task TCD7_TipoEmUsoNaoPodeSerExcluido()
    {
        var criado = (await _service.CriarAsync(Dto())).Value!;
        _ref.Setup(r => r.EmUsoAsync("GLOTIPOCOMISSAO", criado.IdTipoComissao, It.IsAny<IReadOnlyCollection<string>>(),
            It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var res = await _service.ExcluirAsync(criado.IdTipoComissao);
        Assert.Equal(TipoComissaoService.MsgEmUso, Assert.Single(res.Errors).Mensagem);
        Assert.Single(await _read.TiposComissao.ToListAsync());
    }

    [Fact]
    public async Task TCD8_LookupSoAtivos_CodigoExatoAchaInativo()
    {
        _context.TiposComissao.AddRange(
            new TipoComissao { IdTipoComissao = 1, Descricao = "Venda", Ativo = true },
            new TipoComissao { IdTipoComissao = 2, Descricao = "Venda antiga", Ativo = false });
        await _context.SaveChangesAsync();
        Assert.Equal(["1"], (await _service.LookupAsync("Venda")).Select(l => l.Id));
        Assert.Equal(["2"], (await _service.LookupAsync("2")).Select(l => l.Id));
    }

    [Fact]
    public async Task Lista_PaginadaPelaDescricao()
    {
        _context.TiposComissao.AddRange(
            new TipoComissao { IdTipoComissao = 1, Descricao = "B" },
            new TipoComissao { IdTipoComissao = 2, Descricao = "A" },
            new TipoComissao { IdTipoComissao = 3, Descricao = "C", Ativo = false });
        await _context.SaveChangesAsync();
        var p = await _service.ListarPaginadoAsync(1, 2, null, true);
        Assert.Equal(2, p.Total);
        Assert.Equal(["A", "B"], p.Items.Select(i => i.Descricao));
    }
}
