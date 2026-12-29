using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Location;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Xunit;
using static Versatus.AcessoGlobal.Domain.Services.EntidadeEnderecoService;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// spec docs/spec_entidade_enderecos.md v1.0 — regras do servidor (VAL-EN-01, 02, 05..07, 10..14; OP-EN-01, 03..05,
/// 10..12) e os três parâmetros em todos os valores (Regra 21, §4).
/// </summary>
public class EntidadeEnderecoServiceTests : IDisposable
{
    private const int Empresa = 1;
    private const int Filial = 1;

    private readonly SqliteConnection _connection;
    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly Mock<IParametroRepository> _par = new();
    private readonly Mock<IContextoExecucao> _contexto = new();
    private readonly Mock<IEnderecoUsoVenda> _venda = new();
    private readonly Mock<IGeradorSequencial> _sequencial = new();

    public EntidadeEnderecoServiceTests()
    {
        _connection = new SqliteConnection("Filename=:memory:;Foreign Keys=True");
        _connection.Open();
        _context = new AcessoGlobalDbContext(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _read = new AcessoGlobalReadDbContext(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>().UseSqlite(_connection).Options);

        _contexto.Setup(c => c.IdEmpresa).Returns(Empresa);
        _contexto.Setup(c => c.IdFilial).Returns(Filial);
        var seq = 1000;
        _sequencial.Setup(s => s.ProximoAsync("EntidadeEndereco", SequencialTipo.Geral, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => ++seq);

        _context.Paises.Add(new Pais { IdPais = 1, Descricao = "Brasil", CodigoBACEN = "1058" });
        _context.Estados.Add(new Estado { Uf = "SP", Descricao = "São Paulo", CodigoIBGE = "35" });
        _context.TiposLogradouro.Add(new TipoLogradouro { IdTipoLogradouro = 1, Descricao = "Rua" });
        _context.TiposLogradouro.Add(new TipoLogradouro { IdTipoLogradouro = 159, Descricao = "Avenida" });
        _context.Cidades.Add(new Cidade { IdCidade = 1, IdPais = 1, Uf = "SP", Descricao = "São Paulo", Cep = "01000000" });
        _context.Cidades.Add(new Cidade { IdCidade = 2, IdPais = 1, Uf = "SP", Descricao = "Campinas", Cep = "13000000" });
        _context.Cidades.Add(new Cidade { IdCidade = 3, IdPais = 1, Uf = "SP", Descricao = "Inativa", Cep = "19000000", Ativo = false });
        _context.Bairros.Add(new Bairro { IdBairro = 1, IdCidade = 1, Descricao = "Centro" });
        _context.Bairros.Add(new Bairro { IdBairro = 2, IdCidade = 2, Descricao = "Cambuí" });
        _context.Enderecos.Add(new Endereco
        {
            IdEndereco = 1, IdCidade = 1, IdBairroInicial = 1, IdTipoLogradouro = 1, Cep = "01001000", Logradouro = "da Sé",
            Complemento = "lado ímpar",
        });
        _context.Enderecos.Add(new Endereco { IdEndereco = 2, IdCidade = 2, IdTipoLogradouro = null, Cep = "13010000", Logradouro = "Brasil" });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();
    }

    public void Dispose()
    {
        _read.Dispose();
        _context.Dispose();
        _connection.Dispose();
    }

    private EntidadeEnderecoService Svc() => new(_read, _par.Object, _contexto.Object, _venda.Object);

    private void Parametro(string chave, string? valor) =>
        _par.Setup(p => p.GetParametroValorAsync(chave, Empresa, Filial, It.IsAny<CancellationToken>())).ReturnsAsync(valor);

    private static EntidadeEndereco End(EnderecoTipo tipo = EnderecoTipo.ComercialResidencial, bool ativo = true, bool padrao = false,
        int? bairro = 1, int cidade = 1, string? logradouro = "Rua A", string? cep = "01001000") => new()
    {
        TipoEndereco = tipo, Ativo = ativo, Padrao = padrao, IdBairro = bairro, IdCidade = cidade, IdTipoLogradouro = 1,
        Logradouro = logradouro, Cep = cep,
    };

    // ── Parâmetros (§4) ──────────────────────────────────────────────────────

    [Theory]
    [InlineData("NaoValidar", AcaoBairro.NaoValidar)]
    [InlineData("naovalidar", AcaoBairro.NaoValidar)]
    [InlineData("Avisar", AcaoBairro.Avisar)]
    [InlineData("BloquearSalvar", AcaoBairro.BloquearSalvar)]
    [InlineData(null, AcaoBairro.Avisar)]  // sem valor: o legado lê 0, que age como Avisar
    [InlineData("", AcaoBairro.Avisar)]
    [InlineData("outro", AcaoBairro.Avisar)]
    public async Task AcaoBairroEntidade_TodosOsValores(string? valor, AcaoBairro esperado)
    {
        Parametro(ParAcaoBairro, valor);
        Assert.Equal(esperado, await Svc().AcaoBairroAsync());
    }

    [Theory]
    [InlineData("159", 159)]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("0", null)]
    public async Task TipoLogradouroPadrao_TodosOsValores(string? valor, int? esperado)
    {
        Parametro(ParTipoLogradouroPadrao, valor);
        Assert.Equal(esperado, await Svc().TipoLogradouroPadraoAsync());
    }

    [Theory]
    [InlineData("True", true)]
    [InlineData("1", true)]
    [InlineData("False", false)]
    [InlineData(null, false)]
    public async Task SugerirCepFilialEnderecoEntidade_TodosOsValores_OP_EN_01(string? valor, bool copia)
    {
        Parametro(ParSugerirCepFilial, valor);
        _context.Database.ExecuteSqlRaw("PRAGMA foreign_keys = OFF");
        _context.EntidadeEnderecos.Add(new EntidadeEndereco
        {
            IdEntidadeEndereco = 1, IdEntidade = Filial, IdCidade = 1, IdTipoLogradouro = 1, Logradouro = "da Sé", Cep = "01001000",
            TipoEndereco = EnderecoTipo.ComercialResidencial,
        });
        _context.SaveChanges();
        _context.Database.ExecuteSqlRaw("PRAGMA foreign_keys = ON");

        var novo = await Svc().NovoAsync();
        Assert.Equal(copia ? "01001000" : null, novo.Cep);
        Assert.Equal(copia ? 1 : 0, novo.IdCidade);
        Assert.Equal(copia ? "da Sé" : null, novo.Logradouro); // OP-EN-03 aplicado ao CEP copiado
    }

    [Fact]
    public async Task OP_EN_01_FilialSemEnderecoComercial_NovoVazio()
    {
        Parametro(ParSugerirCepFilial, "True");
        var novo = await Svc().NovoAsync();
        Assert.Null(novo.Cep);
        Assert.Equal(0, novo.IdCidade);
    }

    // ── Sugestão pelo CEP e pela cidade (OP-EN-03, 04, 05) ──────────────────

    [Fact]
    public async Task OP_EN_03_CepDaBase_PreencheTudo()
    {
        var r = await Svc().SugerirAsync(new EnderecoEdicao("01001-000", 0, null, null, null, null), trocouCep: true);
        Assert.Equal("01001000", r.Cep);
        Assert.Equal(1, r.IdCidade);
        Assert.Equal(1, r.IdTipoLogradouro);
        Assert.Equal("da Sé", r.Logradouro);
        Assert.Equal(1, r.IdBairro);
        Assert.Equal("lado ímpar", r.Complemento);
        Assert.Equal("São Paulo", r.DescricaoCidade);
        Assert.Equal("SP", r.Uf);
        Assert.Equal("Brasil", r.Pais);
        Assert.Equal("Centro", r.DescricaoBairro);
        Assert.Equal("Rua", r.DescricaoTipoLogradouro);
    }

    [Fact]
    public async Task OP_EN_03_CepSoDaCidade_PreencheACidade()
    {
        var r = await Svc().SugerirAsync(new EnderecoEdicao("13000000", 0, null, "Minha rua", null, null), trocouCep: true);
        Assert.Equal(2, r.IdCidade);
        Assert.Equal("Minha rua", r.Logradouro);
        Assert.Null(r.IdBairro);
    }

    [Fact]
    public async Task OP_EN_03_CepDesconhecido_Mantem()
    {
        var r = await Svc().SugerirAsync(new EnderecoEdicao("99999999", 1, 1, "Minha rua", null, 1), trocouCep: true);
        Assert.Equal("99999999", r.Cep);
        Assert.Equal(0, r.IdCidade); // o legado zera a cidade quando o CEP não acha nada
        Assert.Equal("Minha rua", r.Logradouro);
    }

    [Fact]
    public async Task OP_EN_03_CidadeInativa_NaoEhAchada()
    {
        var r = await Svc().SugerirAsync(new EnderecoEdicao("19000000", 0, null, null, null, null), trocouCep: true);
        Assert.Equal(0, r.IdCidade);
    }

    [Fact]
    public async Task OP_EN_04_TrocarCidade_LimpaBairro_E_PreencheCepVazio()
    {
        var r = await Svc().SugerirAsync(new EnderecoEdicao(null, 2, 1, "Minha rua", null, 1), trocouCep: false);
        Assert.Null(r.IdBairro);
        Assert.Equal("13000000", r.Cep); // sem endereço na base com o CEP da cidade: fica o CEP da cidade
        Assert.Equal(2, r.IdCidade);
        Assert.Equal("Minha rua", r.Logradouro); // trocar a cidade não carrega o logradouro da base
    }

    [Fact]
    public async Task OP_EN_04_TrocarCidade_ComCep_MantemOCep()
    {
        var r = await Svc().SugerirAsync(new EnderecoEdicao("01001000", 2, 1, null, null, 1), trocouCep: false);
        Assert.Equal("01001000", r.Cep);
        Assert.Null(r.IdBairro);
    }

    [Fact]
    public async Task OP_EN_05_TipoVazio_RecebeOPadrao()
    {
        Parametro(ParTipoLogradouroPadrao, "159");
        var r = await Svc().SugerirAsync(new EnderecoEdicao("13010000", 0, null, null, null, null), trocouCep: true);
        Assert.Equal(159, r.IdTipoLogradouro); // o endereço 2 da base não tem tipo
        Assert.Equal("Avenida", r.DescricaoTipoLogradouro);

        var comTipo = await Svc().SugerirAsync(new EnderecoEdicao("01001000", 0, null, null, null, null), trocouCep: true);
        Assert.Equal(1, comTipo.IdTipoLogradouro); // o tipo da base prevalece
    }

    [Fact]
    public async Task SemCepESemCidade_NaoProcura()
    {
        var r = await Svc().SugerirAsync(new EnderecoEdicao("", 0, null, "x", null, null), trocouCep: true);
        Assert.Equal(0, r.IdCidade);
        Assert.Equal("x", r.Logradouro);
    }

    // ── Itens (VAL-EN-01, 02, 05, 06, 07; OP-EN-11) ────────────────────────

    [Fact]
    public async Task VAL_EN_01_EntregaPadraoInativo()
    {
        var erros = await Svc().ValidarItensAsync([End(EnderecoTipo.Entrega, ativo: false, padrao: true)]);
        Assert.Contains(erros, e => e.Mensagem == MsgEntregaPadraoInativo);
        Assert.Empty(await Svc().ValidarItensAsync([End(EnderecoTipo.Entrega, ativo: false, padrao: false)]));
    }

    [Fact]
    public async Task VAL_EN_02_LogradouroVazio()
    {
        Assert.Contains(await Svc().ValidarItensAsync([End(logradouro: "")]), e => e.Mensagem == MsgLogradouro);
        Assert.Contains(await Svc().ValidarItensAsync([End(logradouro: null)]), e => e.Mensagem == MsgLogradouro);
    }

    [Fact]
    public async Task VAL_EN_05_BairroDeOutraCidade()
    {
        var erros = await Svc().ValidarItensAsync([End(bairro: 2, cidade: 1)]);
        Assert.Contains(erros, e => e.Mensagem == "O bairro 'Cambuí' informado NÃO pertence a cidade selecionada.");
    }

    [Fact]
    public async Task VAL_EN_06_Obrigatorios_E_NaoCadastrados()
    {
        var e = End(cidade: 0, cep: "");
        e.IdTipoLogradouro = 0;
        var erros = await Svc().ValidarItensAsync([e]);
        Assert.Contains(erros, x => x.Mensagem == CadastroRegras.MsgObrigatorio("Cidade"));
        Assert.Contains(erros, x => x.Mensagem == CadastroRegras.MsgObrigatorio("Tipo de logradouro"));
        Assert.Contains(erros, x => x.Campo == "Cep");

        var nc = End(cidade: 99, bairro: 99);
        nc.IdTipoLogradouro = 99;
        var erros2 = await Svc().ValidarItensAsync([nc]);
        Assert.Contains(erros2, x => x.Mensagem == CadastroRegras.MsgNaoCadastrado("Cidade"));
        Assert.Contains(erros2, x => x.Mensagem == CadastroRegras.MsgNaoCadastrado("Tipo de logradouro"));
        Assert.Contains(erros2, x => x.Mensagem == CadastroRegras.MsgNaoCadastrado("Bairro"));
    }

    [Fact]
    public async Task VAL_EN_07_Tamanhos()
    {
        var e = End(logradouro: new string('x', 61), cep: "123456789");
        e.Complemento = new string('x', 61);
        e.CaixaPostal = new string('x', 11);
        var erros = await Svc().ValidarItensAsync([e]);
        foreach (var campo in new[] { "Logradouro", "Cep", "Complemento", "CaixaPostal" })
            Assert.Contains(erros, x => x.Campo == campo);

        var ok = End(logradouro: new string('x', 60), cep: "12345678");
        ok.Complemento = new string('x', 60);
        ok.CaixaPostal = new string('x', 10);
        Assert.Empty(await Svc().ValidarItensAsync([ok]));
    }

    [Fact]
    public async Task Regra19_TipoForaDosCodigosDoLegado()
    {
        var erros = await Svc().ValidarItensAsync([End(tipo: (EnderecoTipo)13)]);
        Assert.Contains(erros, x => x.Campo == "TipoEndereco");
    }

    [Fact]
    public void OP_EN_11_ParaEntidade_LimpaOsCampos()
    {
        var e = ParaEntidade(5, new SalvarEntidadeEnderecoDto
        {
            Cep = "01001-000", Logradouro = "  Rua A  ", Complemento = "", CaixaPostal = "", IdBairro = 0, IdCidade = 1,
            IdTipoLogradouro = 1, TipoEndereco = 11,
        });
        Assert.Equal(5, e.IdEntidade);
        Assert.Equal("01001000", e.Cep);
        Assert.Equal("Rua A", e.Logradouro);
        Assert.Null(e.Complemento);
        Assert.Null(e.CaixaPostal);
        Assert.Null(e.IdBairro);
        Assert.Equal(EnderecoTipo.Cobranca, e.TipoEndereco);
    }

    [Theory]
    [InlineData(1, "Rua A", true)]
    [InlineData(null, "Rua A", false)]
    [InlineData(1, "...", false)]
    [InlineData(1, " - ", false)]
    [InlineData(1, "7", true)]
    public void OP_EN_10_EnderecoCompleto(int? bairro, string logradouro, bool completo) =>
        Assert.Equal(completo, EnderecoCompleto(End(bairro: bairro, logradouro: logradouro)));

    // ── Lista (VAL-EN-10..13) ───────────────────────────────────────────────

    [Fact]
    public void VAL_EN_10_SemComercialAtivo()
    {
        Assert.Equal(MsgSemComercial, ValidarLista([], AcaoBairro.Avisar).Erro);
        Assert.Equal(MsgSemComercial, ValidarLista([End(ativo: false), End(EnderecoTipo.Cobranca)], AcaoBairro.Avisar).Erro);
    }

    [Fact]
    public void VAL_EN_11_MaisDeUmComercial()
        => Assert.Equal(MsgMaisDeUmComercial, ValidarLista([End(), End()], AcaoBairro.Avisar).Erro);

    [Fact]
    public void VAL_EN_12_MaisDeUmaEntregaPadrao()
    {
        var lista = new[] { End(), End(EnderecoTipo.Entrega, padrao: true), End(EnderecoTipo.Entrega, padrao: true) };
        Assert.Equal(MsgMaisDeUmaEntregaPadrao, ValidarLista(lista, AcaoBairro.Avisar).Erro);
        Assert.Null(ValidarLista([End(), End(EnderecoTipo.Entrega, padrao: true), End(EnderecoTipo.Entrega, padrao: true, ativo: false)],
            AcaoBairro.Avisar).Erro);
    }

    [Fact]
    public void VAL_EN_10_E_12_JuntamAsMensagens()
    {
        var lista = new[] { End(ativo: false), End(EnderecoTipo.Entrega, padrao: true), End(EnderecoTipo.Entrega, padrao: true) };
        Assert.Equal(MsgSemComercial + MsgMaisDeUmaEntregaPadrao, ValidarLista(lista, AcaoBairro.Avisar).Erro);
    }

    [Theory]
    [InlineData(AcaoBairro.BloquearSalvar, MsgBairroBloquear, null)]
    [InlineData(AcaoBairro.Avisar, null, MsgBairroAviso)]
    [InlineData(AcaoBairro.NaoValidar, null, null)]
    public void VAL_EN_13_SemBairro_PorValorDoParametro(AcaoBairro acao, string? erro, string? aviso)
    {
        var (e, a) = ValidarLista([End(bairro: null)], acao);
        Assert.Equal(erro, e);
        Assert.Equal(aviso, a);
    }

    [Fact]
    public void VAL_EN_13_EnderecoInativoSemBairro_NaoConta()
    {
        var (e, a) = ValidarLista([End(), End(EnderecoTipo.Cobranca, ativo: false, bairro: null)], AcaoBairro.BloquearSalvar);
        Assert.Null(e);
        Assert.Null(a);
    }

    [Fact]
    public async Task VAL_EN_14_EnderecoUsadoNaVenda()
    {
        _venda.Setup(v => v.UsadoAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        Assert.Equal(MsgEmUsoVenda, await Svc().MotivoNaoExcluirAsync(10));
        Assert.Null(await Svc().MotivoNaoExcluirAsync(11));
    }

    // ── Gravação na Entidade (OP-EN-10, 12) ─────────────────────────────────

    private EntidadeService Entidades()
    {
        var sp = new ServiceCollection().AddSingleton(Svc()).BuildServiceProvider();
        return new EntidadeService(new Mock<IEntidadeRepository>().Object, _par.Object, _sequencial.Object, _contexto.Object,
            NullLogger<EntidadeService>.Instance, _context, sp);
    }

    private static SalvarEntidadeEnderecoDto Dto(int? id = null, int tipo = 10, int? bairro = 1, bool ativo = true) => new()
    {
        IdEntidadeEndereco = id, TipoEndereco = tipo, Ativo = ativo, Cep = "01001000", IdCidade = 1, IdTipoLogradouro = 1,
        Logradouro = "Rua A", IdBairro = bairro,
    };

    [Fact]
    public async Task OP_EN_12_NovoAlteradoExcluido()
    {
        var gravados = new[]
        {
            new EntidadeEndereco { IdEntidadeEndereco = 1, IdEntidade = 5, TipoEndereco = EnderecoTipo.ComercialResidencial },
            new EntidadeEndereco { IdEntidadeEndereco = 2, IdEntidade = 5, TipoEndereco = EnderecoTipo.Cobranca },
        };
        var r = await Entidades().PrepararEnderecosAsync(5, [Dto(id: 1), Dto(id: 77, tipo: 12, bairro: null)], gravados, default);

        Assert.Empty(r.Erros);
        Assert.Equal(new[] { 2 }, r.Excluir);                   // o 2 saiu da lista
        Assert.Equal(1, r.Lista[0].IdEntidadeEndereco);          // o 1 fica (alterado)
        Assert.Equal(1001, r.Lista[1].IdEntidadeEndereco);       // id 77 não é desta entidade: novo, pelo sequencial
        Assert.True(r.Lista[0].EnderecoCompleto);                // OP-EN-10
        Assert.False(r.Lista[1].EnderecoCompleto);
        Assert.Equal(MsgBairroAviso, r.Aviso);                   // parâmetro sem valor = Avisar
    }

    [Fact]
    public async Task OP_EN_12_ExcluirEnderecoDaVenda_Recusa()
    {
        _venda.Setup(v => v.UsadoAsync(2, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var gravados = new[] { new EntidadeEndereco { IdEntidadeEndereco = 1 }, new EntidadeEndereco { IdEntidadeEndereco = 2 } };
        var r = await Entidades().PrepararEnderecosAsync(5, [Dto(id: 1)], gravados, default);
        Assert.Equal(MsgEmUsoVenda, Assert.Single(r.Erros).Mensagem);
        _sequencial.Verify(s => s.ProximoAsync(It.IsAny<string>(), It.IsAny<SequencialTipo>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task OP_EN_12_ListaInvalida_NaoGastaSequencial()
    {
        Parametro(ParAcaoBairro, "BloquearSalvar");
        var r = await Entidades().PrepararEnderecosAsync(5, [Dto(bairro: null)], [], default);
        Assert.Equal(MsgBairroBloquear, Assert.Single(r.Erros).Mensagem);
        _sequencial.Verify(s => s.ProximoAsync(It.IsAny<string>(), It.IsAny<SequencialTipo>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task VAL_EN_10_EntidadeSemEndereco_Recusa()
    {
        var r = await Entidades().PrepararEnderecosAsync(5, [], [], default);
        Assert.Equal(MsgSemComercial, Assert.Single(r.Erros).Mensagem);
    }
}
