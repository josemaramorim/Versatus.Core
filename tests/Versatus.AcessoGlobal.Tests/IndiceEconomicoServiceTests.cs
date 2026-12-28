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
using Versatus.Framework.Sequences;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// E5-T09b0c0 — Índice econômico: VAL-IE-01..05, OP-IE-01..03, IE-D1 (em uso) e as consultas da tela
/// (spec docs/spec_findiceeconomico.md).
/// </summary>
public class IndiceEconomicoServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly Mock<IGeradorSequencial> _sequencial = new();
    private readonly Mock<IIndiceEconomicoValores> _valores = new();
    private readonly Mock<ITabelaReferencias> _referencias = new();
    private readonly IndiceEconomicoService _service;
    private int _proximoId = 2;

    public IndiceEconomicoServiceTests()
    {
        _connection = new SqliteConnection("Filename=:memory:");
        _connection.Open();

        _context = new AcessoGlobalDbContext(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _read = new AcessoGlobalReadDbContext(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>().UseSqlite(_connection).Options);

        // Recorte do GLOTIPOENUMERADO do banco de dev (pais 102, 108, 105 e o 0), na ORDEM do banco
        _context.TiposEnumerados.AddRange(
            new TipoEnumerado { IdTipoEnumerado = 0, IdTipoEnumeradoPai = null, Descricao = "Não informado", Ordem = 0 },
            new TipoEnumerado { IdTipoEnumerado = 102, IdTipoEnumeradoPai = null, Descricao = "Tipo índice econômico", Ordem = 0 },
            new TipoEnumerado { IdTipoEnumerado = 103, IdTipoEnumeradoPai = 102, Descricao = "Indicador", Ordem = 1 },
            new TipoEnumerado { IdTipoEnumerado = 104, IdTipoEnumeradoPai = 102, Descricao = "Moeda", Ordem = 2 },
            new TipoEnumerado { IdTipoEnumerado = 108, IdTipoEnumeradoPai = null, Descricao = "Tipo correção", Ordem = 0 },
            new TipoEnumerado { IdTipoEnumerado = 109, IdTipoEnumeradoPai = 108, Descricao = "Diária", Ordem = 1 },
            new TipoEnumerado { IdTipoEnumerado = 110, IdTipoEnumeradoPai = 108, Descricao = "Mensal", Ordem = 2 },
            new TipoEnumerado { IdTipoEnumerado = 105, IdTipoEnumeradoPai = null, Descricao = "Modo correção", Ordem = 0 },
            new TipoEnumerado { IdTipoEnumerado = 210, IdTipoEnumeradoPai = 105, Descricao = "Usar valor do dia", Ordem = 1 },
            new TipoEnumerado { IdTipoEnumerado = 106, IdTipoEnumeradoPai = 105, Descricao = "Usar valor anterior", Ordem = 2 },
            new TipoEnumerado { IdTipoEnumerado = 107, IdTipoEnumeradoPai = 105, Descricao = "Usar valor posterior", Ordem = 3 });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();

        _sequencial.Setup(s => s.ProximoAsync("IndiceEconomico", SequencialTipo.Geral, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => _proximoId++);

        _service = new IndiceEconomicoService(_context, _read, _sequencial.Object, _valores.Object, _referencias.Object);
    }

    public void Dispose()
    {
        _read.Dispose();
        _context.Dispose();
        _connection.Dispose();
    }

    private static SalvarIndiceEconomicoDto Dto(string descricao = "Dólar", string sigla = "US$", bool ativo = true,
        int? tipoIndice = 104, int? tipoCorrecao = 109, int? modoCorrecao = 106, int casas = 2)
        => new(descricao, sigla, ativo, tipoIndice, tipoCorrecao, modoCorrecao, casas);

    /// <summary>A linha do "Real" como está no banco de dev: 0 no tipo e no modo de correção.</summary>
    private async Task SemearRealAsync()
    {
        _context.IndicesEconomicos.Add(new IndiceEconomico
        {
            IdIndiceEconomico = 1, Descricao = "Real", Sigla = "R$", Ativo = true, IdTipoIndice = 104, IdTipoCorrecao = 0,
            IdModoCorrecao = 0, CasasDecimais = 2, MoedaSingular = "real", MoedaPlural = "reais",
        });
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
    }

    // ---- OP-IE-01 inclusão ----

    [Fact]
    public async Task Criar_UsaOSequencialIndiceEconomico_EGrava()
    {
        var r = await _service.CriarAsync(Dto());

        Assert.True(r.IsSuccess);
        Assert.Equal(2, r.Value!.IdIndiceEconomico);
        var gravado = await _read.IndicesEconomicos.AsNoTracking().SingleAsync();
        Assert.Equal(("Dólar", "US$", 104, 109, 106, 2), (gravado.Descricao, gravado.Sigla, gravado.IdTipoIndice,
            gravado.IdTipoCorrecao, gravado.IdModoCorrecao, gravado.CasasDecimais));
        Assert.Equal("Moeda", r.Value.DescricaoTipoIndice);
        Assert.False(r.Value.PossuiValores);
    }

    [Fact]
    public void NovoIndice_TemOsPadroesDoConstrutorDoLegado()
    {
        var i = new IndiceEconomico();
        Assert.Equal((true, 104, 109, 106, 0), (i.Ativo, i.IdTipoIndice, i.IdTipoCorrecao, i.IdModoCorrecao, i.CasasDecimais));
    }

    // ---- VAL-IE-01 / 02 ----

    [Theory]
    [InlineData("", "US$", "Descricao", IndiceEconomicoService.MsgDescricaoObrigatoria)]
    [InlineData("   ", "US$", "Descricao", IndiceEconomicoService.MsgDescricaoObrigatoria)]
    [InlineData("Dólar", "", "Sigla", IndiceEconomicoService.MsgSiglaObrigatoria)]
    [InlineData("123456789012345678901234567890123456789012345678901", "US$", "Descricao", IndiceEconomicoService.MsgDescricaoTamanho)]
    [InlineData("Dólar", "12345678901", "Sigla", IndiceEconomicoService.MsgSiglaTamanho)]
    public async Task VAL_IE_01_02_DescricaoESigla(string descricao, string sigla, string campo, string mensagem)
    {
        var r = await _service.CriarAsync(Dto(descricao, sigla));

        Assert.False(r.IsSuccess);
        Assert.Contains(r.Errors, e => e.Campo == campo && e.Mensagem == mensagem);
        _sequencial.Verify(s => s.ProximoAsync(It.IsAny<string>(), It.IsAny<SequencialTipo>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ---- VAL-IE-03 ----

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(5, true)]
    [InlineData(6, false)]
    public async Task VAL_IE_03_Decimais_EntreZeroECinco(int casas, bool aceita)
    {
        var r = await _service.CriarAsync(Dto(casas: casas));

        Assert.Equal(aceita, r.IsSuccess);
        if (!aceita)
            Assert.Contains(r.Errors, e => e.Campo == "CasasDecimais" && e.Mensagem == IndiceEconomicoService.MsgDecimais);
    }

    // ---- VAL-IE-04 (Regra 19) ----

    [Theory]
    [InlineData(109, 109, 106, "IdTipoIndice", IndiceEconomicoService.MsgTipoIndiceInvalido)]
    [InlineData(104, 104, 106, "IdTipoCorrecao", IndiceEconomicoService.MsgTipoCorrecaoInvalido)]
    [InlineData(104, 109, 110, "IdModoCorrecao", IndiceEconomicoService.MsgModoCorrecaoInvalido)]
    [InlineData(999, 109, 106, "IdTipoIndice", IndiceEconomicoService.MsgTipoIndiceInvalido)]
    public async Task VAL_IE_04_CodigoForaDoPai_Recusado(int tipoIndice, int tipoCorrecao, int modo, string campo, string mensagem)
    {
        var r = await _service.CriarAsync(Dto(tipoIndice: tipoIndice, tipoCorrecao: tipoCorrecao, modoCorrecao: modo));

        Assert.False(r.IsSuccess);
        Assert.Contains(r.Errors, e => e.Campo == campo && e.Mensagem == mensagem);
    }

    [Fact]
    public async Task VAL_IE_04_ZeroENulo_SaoNaoInformado_EAceitos()
    {
        Assert.True((await _service.CriarAsync(Dto(tipoIndice: 0, tipoCorrecao: 0, modoCorrecao: 0))).IsSuccess);
        Assert.True((await _service.CriarAsync(Dto(tipoIndice: null, tipoCorrecao: null, modoCorrecao: null))).IsSuccess);
    }

    // ---- OP-IE-02 alteração / VAL-IE-05 ----

    [Fact]
    public async Task Atualizar_RealDoBanco_PreservaOsZeros_EAMoeda()
    {
        await SemearRealAsync();

        var r = await _service.AtualizarAsync(1, Dto("Real", "R$", tipoIndice: 104, tipoCorrecao: 0, modoCorrecao: 0, casas: 2));

        Assert.True(r.IsSuccess);
        var gravado = await _read.IndicesEconomicos.AsNoTracking().SingleAsync();
        Assert.Equal((0, 0, "real", "reais"), (gravado.IdTipoCorrecao, gravado.IdModoCorrecao, gravado.MoedaSingular, gravado.MoedaPlural));
        Assert.Equal("Não informado", r.Value!.DescricaoTipoCorrecao);
    }

    [Fact]
    public async Task VAL_IE_05_TrocarTipoCorrecao_ComValores_Recusado()
    {
        await SemearRealAsync();
        _valores.Setup(v => v.ExistemAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var r = await _service.AtualizarAsync(1, Dto("Real", "R$", tipoCorrecao: 110, modoCorrecao: 0));

        Assert.False(r.IsSuccess);
        var erro = Assert.Single(r.Errors);
        Assert.Equal(("IdTipoCorrecao", IndiceEconomicoService.MsgTipoCorrecaoComValores), (erro.Campo, erro.Mensagem));
        Assert.Equal(0, (await _read.IndicesEconomicos.AsNoTracking().SingleAsync()).IdTipoCorrecao);
    }

    [Fact]
    public async Task VAL_IE_05_TrocarTipoCorrecao_SemValores_Aceito()
    {
        await SemearRealAsync();
        _valores.Setup(v => v.ExistemAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var r = await _service.AtualizarAsync(1, Dto("Real", "R$", tipoCorrecao: 110, modoCorrecao: 0));

        Assert.True(r.IsSuccess);
        Assert.Equal(110, (await _read.IndicesEconomicos.AsNoTracking().SingleAsync()).IdTipoCorrecao);
    }

    [Fact]
    public async Task VAL_IE_05_MesmoTipoCorrecao_ComValores_NaoConfere()
    {
        await SemearRealAsync();
        _valores.Setup(v => v.ExistemAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var r = await _service.AtualizarAsync(1, Dto("Real (BRL)", "R$", tipoCorrecao: 0, modoCorrecao: 0));

        Assert.True(r.IsSuccess);
        Assert.True(r.Value!.PossuiValores);
    }

    [Fact]
    public async Task Atualizar_Inexistente_Recusado()
    {
        var r = await _service.AtualizarAsync(77, Dto());
        Assert.False(r.IsSuccess);
        Assert.Contains("77", r.Errors[0].Mensagem);
    }

    // ---- OP-IE-03 exclusão / IE-D1 ----

    [Fact]
    public async Task IE_D1_EmUso_Recusado_IgnorandoOsValoresDoIndice()
    {
        await SemearRealAsync();
        _referencias.Setup(r => r.EmUsoAsync("GLOINDICEECONOMICO", 1,
                It.Is<IReadOnlyCollection<string>>(c => c.Single() == "GLOINDICEECONOMICOVALOR"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var r = await _service.ExcluirAsync(1);

        Assert.False(r.IsSuccess);
        Assert.Equal(IndiceEconomicoService.MsgEmUso, r.Errors[0].Mensagem);
        Assert.Equal(1, await _read.IndicesEconomicos.CountAsync());
        _valores.Verify(v => v.RemoverAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task OP_IE_03_Excluir_RemoveOsValoresEOIndice()
    {
        await SemearRealAsync();
        _referencias.Setup(r => r.EmUsoAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<IReadOnlyCollection<string>>(),
            It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var r = await _service.ExcluirAsync(1);

        Assert.True(r.IsSuccess);
        _valores.Verify(v => v.RemoverAsync(1, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(0, await _read.IndicesEconomicos.CountAsync());
    }

    [Fact]
    public async Task Excluir_Inexistente_Recusado()
    {
        var r = await _service.ExcluirAsync(77);
        Assert.False(r.IsSuccess);
    }

    // ---- consultas ----

    [Fact]
    public async Task Enumerados_PelaOrdemDoBanco_SemOZero()
    {
        var e = await _service.ListarEnumeradosAsync();

        Assert.Equal(new[] { 103, 104 }, e.TiposIndice.Select(o => o.Id));
        Assert.Equal(new[] { 109, 110 }, e.TiposCorrecao.Select(o => o.Id));
        Assert.Equal(new[] { 210, 106, 107 }, e.ModosCorrecao.Select(o => o.Id));
    }

    [Fact]
    public async Task Paginado_FiltraPorTextoEAtivo_EOrdenaPelaDescricao()
    {
        await SemearRealAsync();
        await _service.CriarAsync(Dto("Dólar", "US$"));
        await _service.CriarAsync(Dto("IGP-M", "IGPM", ativo: false, tipoIndice: 103, tipoCorrecao: 110));

        var todos = await _service.ListarPaginadoAsync(1, 10, null, null);
        Assert.Equal(new[] { "Dólar", "IGP-M", "Real" }, todos.Items.Select(i => i.Descricao));
        Assert.Equal(3, todos.Total);

        Assert.Equal(new[] { "IGP-M" }, (await _service.ListarPaginadoAsync(1, 10, null, false)).Items.Select(i => i.Descricao));
        Assert.Equal(new[] { "Real" }, (await _service.ListarPaginadoAsync(1, 10, "R$", null)).Items.Select(i => i.Descricao));

        var pagina2 = await _service.ListarPaginadoAsync(2, 2, null, null);
        Assert.Equal(new[] { "Real" }, pagina2.Items.Select(i => i.Descricao));
    }

    [Fact]
    public async Task Lookup_SoAtivos_PorIdDescricaoOuSigla()
    {
        await SemearRealAsync();
        await _service.CriarAsync(Dto("IGP-M", "IGPM", ativo: false, tipoIndice: 103));

        Assert.Equal(new[] { 1 }, (await _service.LookupAsync(null)).Select(i => i.IdIndiceEconomico));
        Assert.Single(await _service.LookupAsync("1"));
        Assert.Empty(await _service.LookupAsync("IGP"));
    }

    [Fact]
    public async Task ObterPorId_InformaSeTemValores()
    {
        await SemearRealAsync();
        _valores.Setup(v => v.ExistemAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var i = await _service.ObterPorIdAsync(1);

        Assert.True(i!.PossuiValores);
        Assert.Null(await _service.ObterPorIdAsync(77));
    }
}
