using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.AcessoGlobal.Domain.Classification;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>spec docs/spec_cadastro_categoria.md v1.0 — VAL-CT-01..06, OP-CT-01 (CT-D2, CT-D3).</summary>
public class CategoriaServiceTests : IDisposable
{
    private const int S = CategoriaService.Sintetico;
    private const int A = CategoriaService.Analitico;
    private readonly SqliteConnection _connection;
    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly Mock<IGeradorSequencial> _sequencial = new();
    private readonly Mock<IContextoExecucao> _contexto = new();
    private readonly Mock<IViolacaoChaveEstrangeira> _fk = new();
    private readonly Mock<ICategoriaUso> _uso = new();

    public CategoriaServiceTests()
    {
        _connection = new SqliteConnection("Filename=:memory:");
        _connection.Open();
        _context = new AcessoGlobalDbContext(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _read = new AcessoGlobalReadDbContext(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>().UseSqlite(_connection).Options);
        _contexto.Setup(c => c.IdUsuario).Returns(7);
        _contexto.Setup(c => c.IdFilial).Returns(1);
        _sequencial.Setup(s => s.ProximoAsync("Categoria", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(100);

        _context.TiposEnumerados.AddRange(
            new TipoEnumerado { IdTipoEnumerado = 32, Descricao = "Sintética/Analítica" },
            new TipoEnumerado { IdTipoEnumerado = 33, IdTipoEnumeradoPai = 32, Descricao = "Sintética" },
            new TipoEnumerado { IdTipoEnumerado = 34, IdTipoEnumeradoPai = 32, Descricao = "Analítica" });
        // 1 Clientes (sintética) → 2 Varejo (sintética) → 3 Loja (analítica); 4 Atacado (sintética, sem filhas); 5 Avulsa (analítica)
        _context.Categorias.AddRange(
            new Categoria { IdCategoria = 1, Descricao = "Clientes", IdSinteticoAnalitico = S },
            new Categoria { IdCategoria = 2, Descricao = "Varejo", IdSinteticoAnalitico = S, IdCategoriaPai = 1 },
            new Categoria { IdCategoria = 3, Descricao = "Loja", IdSinteticoAnalitico = A, IdCategoriaPai = 2 },
            new Categoria { IdCategoria = 4, Descricao = "Atacado", IdSinteticoAnalitico = S },
            new Categoria { IdCategoria = 5, Descricao = "Avulsa", IdSinteticoAnalitico = A });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();
    }

    public void Dispose()
    {
        _read.Dispose();
        _context.Dispose();
        _connection.Dispose();
    }

    private CategoriaService Service() => new(_context, _read, _sequencial.Object, _contexto.Object, _fk.Object, _uso.Object);

    private async Task<string?> Erro(Task<Versatus.Framework.Validation.Result<CategoriaResponseDto>> r) => (await r).Errors.FirstOrDefault()?.Mensagem;

    [Fact]
    public async Task VAL_CT_01_DescricaoObrigatoria_ETamanho20()
    {
        Assert.Equal("O campo Descrição é obrigatório", await Erro(Service().CriarAsync(new SalvarCategoriaDto("", true, null, null))));
        Assert.Equal("O campo Descrição deve ter no máximo 20 caracteres.",
            await Erro(Service().CriarAsync(new SalvarCategoriaDto(new string('a', 21), true, null, null))));
    }

    [Fact]
    public async Task Inclusao_TipoVazioValeAnalitica_AuditoriaEDescricaoDoPai()
    {
        var r = await Service().CriarAsync(new SalvarCategoriaDto("Nova", true, 4, null));
        Assert.True(r.IsSuccess);
        Assert.Equal(100, r.Value!.IdCategoria);
        Assert.Equal(A, r.Value.IdSinteticoAnalitico);
        Assert.Equal("Atacado", r.Value.DescricaoPai);
        Assert.Equal(7, r.Value.IdUsuarioInclusao);
        Assert.Equal("Clientes", (await Service().ObterPorIdAsync(2))!.DescricaoPai);
    }

    [Fact]
    public async Task Regra19_TipoForaDoEnumerado_Recusa()
    {
        Assert.Equal("O campo Tipo é obrigatório", await Erro(Service().CriarAsync(new SalvarCategoriaDto("X", true, null, 35))));
    }

    [Fact]
    public async Task VAL_CT_02_PaiIgualAPropria_TextoDoLegado()
    {
        Assert.Equal("O IdCategoria pai '4' informado deve diferente do IdCategoria (4).",
            await Erro(Service().AtualizarAsync(4, new SalvarCategoriaDto("Atacado", true, 4, S))));
    }

    [Fact]
    public async Task VAL_CT_03_PaiAnalitico_Recusa_NaInclusaoENaAlteracao()
    {
        Assert.Equal(CategoriaService.MsgPaiAnalitico, await Erro(Service().CriarAsync(new SalvarCategoriaDto("X", true, 5, null))));
        Assert.Equal("A conta informada é analítica e não pode ser usada como conta pai.",
            await Erro(Service().AtualizarAsync(5, new SalvarCategoriaDto("Avulsa", true, 3, A))));
        Assert.Equal(CadastroRegras.MsgNaoCadastrado("Categoria pai"), await Erro(Service().CriarAsync(new SalvarCategoriaDto("X", true, 99, null))));
    }

    [Fact]
    public async Task VAL_CT_04_SinteticaQueAgrupa_NaoTrocaOPai_CTD3()
    {
        // A Varejo (sintética) agrupa a Loja: não troca o pai, mesmo para um pai sem filhas (o legado deixava passar).
        Assert.Equal(CategoriaService.MsgSinteticaJaUtilizada, await Erro(Service().AtualizarAsync(2, new SalvarCategoriaDto("Varejo", true, 4, S))));
        // A Atacado (sintética, sem filhas) troca para um pai que tem filhas (o legado recusava).
        Assert.True((await Service().AtualizarAsync(4, new SalvarCategoriaDto("Atacado", true, 1, S))).IsSuccess);
        // Sem mudar o pai, nada é conferido; o pai vazio passa sempre.
        _context.ChangeTracker.Clear();
        Assert.True((await Service().AtualizarAsync(2, new SalvarCategoriaDto("Varejo 2", true, 1, S))).IsSuccess);
        _context.ChangeTracker.Clear();
        Assert.True((await Service().AtualizarAsync(2, new SalvarCategoriaDto("Varejo 2", true, null, S))).IsSuccess);
    }

    [Fact]
    public async Task VAL_CT_05_SinteticaQueAgrupa_NaoViraAnalitica()
    {
        Assert.Equal(CategoriaService.MsgSinteticoParaAnalitico, await Erro(Service().AtualizarAsync(2, new SalvarCategoriaDto("Varejo", true, 1, A))));
        Assert.True((await Service().AtualizarAsync(4, new SalvarCategoriaDto("Atacado", true, null, A))).IsSuccess);
    }

    [Fact]
    public async Task VAL_CT_06_AnaliticaUsada_NaoViraSintetica()
    {
        _uso.Setup(u => u.UsadaAsync(5, 1, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        Assert.Equal(CategoriaService.MsgAnaliticoParaSintetico, await Erro(Service().AtualizarAsync(5, new SalvarCategoriaDto("Avulsa", true, null, S))));
        Assert.True((await Service().AtualizarAsync(3, new SalvarCategoriaDto("Loja", true, 2, S))).IsSuccess);
    }

    [Fact]
    public async Task Lookup_SoAtivas_ECodigoExatoAchaInativa()
    {
        _context.Categorias.Add(new Categoria { IdCategoria = 9, Descricao = "Inativa", Ativo = false, IdSinteticoAnalitico = A });
        await _context.SaveChangesAsync();
        Assert.DoesNotContain(await Service().LookupAsync(null), x => x.Id == "9");
        Assert.Contains(await Service().LookupAsync("9"), x => x.Id == "9");
    }
}
