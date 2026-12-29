using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Location;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// RV-38a2 — spec docs/spec_cadastro_bairro_cidade.md v1.0: OP-CR-02, 03, 12..15, VAL-CR-01..03 e CR-D1/CR-D2.
/// </summary>
public class CadastroCidadeBairroServiceTests : IDisposable
{
    private const int Filial = 1;
    private const int Usuario = 7;
    private const int Brasil = 1;
    private const int Argentina = 2;

    private readonly SqliteConnection _connection;
    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly Mock<IGeradorSequencial> _sequencial = new();
    private readonly Mock<IContextoExecucao> _contexto = new();
    private readonly Mock<IViolacaoChaveEstrangeira> _fk = new();

    public CadastroCidadeBairroServiceTests()
    {
        _connection = new SqliteConnection("Filename=:memory:;Foreign Keys=True");
        _connection.Open();
        _context = new AcessoGlobalDbContext(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _read = new AcessoGlobalReadDbContext(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>().UseSqlite(_connection).Options);

        _contexto.Setup(c => c.IdUsuario).Returns(Usuario);
        _contexto.Setup(c => c.IdFilial).Returns(Filial);
        _sequencial.Setup(s => s.ProximoAsync("Cidade", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(11856);
        _sequencial.Setup(s => s.ProximoAsync("Bairro", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(67575);

        _context.Paises.Add(new Pais { IdPais = Brasil, Descricao = "Brasil", CodigoBACEN = "1058" });
        _context.Paises.Add(new Pais { IdPais = Argentina, Descricao = "Argentina", CodigoBACEN = "0639" });
        _context.Estados.Add(new Estado { Uf = "SP", Descricao = "São Paulo", CodigoIBGE = "35" });
        _context.Estados.Add(new Estado { Uf = "RJ", Descricao = "Rio de Janeiro", CodigoIBGE = "33" });
        _context.Estados.Add(new Estado { Uf = "EX", Descricao = "Exterior", CodigoIBGE = "99" });
        _context.TiposLogradouro.Add(new TipoLogradouro { IdTipoLogradouro = 1, Descricao = "Rua" });
        _context.Cidades.Add(new Cidade { IdCidade = 1, IdPais = Brasil, Uf = "SP", Descricao = "São Paulo", Cep = "01000000", CodigoIBGE = "3550308" });
        _context.Cidades.Add(new Cidade { IdCidade = 3, IdPais = Brasil, Uf = "RJ", Descricao = "Niterói" });
        _context.Cidades.Add(new Cidade { IdCidade = 4, IdPais = Argentina, Uf = "EX", Descricao = "Buenos Aires", Cep = "00000000", CodigoIBGE = "9999999" });
        _context.Bairros.Add(new Bairro { IdBairro = 1, IdCidade = 1, Descricao = "Centro" });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();
    }

    public void Dispose()
    {
        _read.Dispose();
        _context.Dispose();
        _connection.Dispose();
    }

    private CadastroCidadeBairroService Servico() => new(_context, _read, _sequencial.Object, _contexto.Object,
        new CidadeService(_context, _read, _sequencial.Object, _contexto.Object, _fk.Object),
        new BairroService(_context, _read, _sequencial.Object, _contexto.Object, _fk.Object));

    /// <summary>Endereço da entidade da filial (RetornarEnderecoComercial / GetEntidadePaisFilialLogado).</summary>
    private void EnderecoDaFilial(int idCidade, EnderecoTipo tipo = EnderecoTipo.ComercialResidencial, bool ativo = true, int id = 1)
    {
        _context.Database.ExecuteSqlRaw("PRAGMA foreign_keys = OFF");
        _context.EntidadeEnderecos.Add(new EntidadeEndereco
        {
            IdEntidadeEndereco = id, IdEntidade = Filial, IdCidade = idCidade, IdTipoLogradouro = 1, TipoEndereco = tipo, Ativo = ativo,
            Logradouro = "RUA A", Cep = "01001000",
        });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();
        _context.Database.ExecuteSqlRaw("PRAGMA foreign_keys = ON");
    }

    private static SalvarCidadeComBairroDto Nova(string descricao = "Santos", string uf = "SP", int? idPais = Brasil,
        string? cep = "11010000", string? ibge = "3548500", string? bairro = "Gonzaga") => new(descricao, uf, idPais, cep, ibge, bairro);

    // ── Valores iniciais (CR-D2) ──────────────────────────────────────────────

    [Fact]
    public async Task OP_CR_02_ModoBairro_SemCidade_Recusa()
    {
        var r = await Servico().PadroesAsync(cadastroCidade: false, idCidade: null);

        Assert.False(r.IsSuccess);
        Assert.Equal(CadastroCidadeBairroService.MsgBairroSemCidade, r.Errors[0].Mensagem);
    }

    [Fact]
    public async Task OP_CR_11_ModoBairro_CamposDaCidadeEscolhida()
    {
        EnderecoDaFilial(1);

        var r = await Servico().PadroesAsync(false, 1);

        Assert.True(r.IsSuccess);
        Assert.Equal(new CadastroRapidoDto(1, "São Paulo", "SP", Brasil, "01000000", "3550308", null), r.Value);
    }

    [Fact]
    public async Task OP_CR_13_ModoBairro_CidadeDoExterior_BairroExterior()
    {
        EnderecoDaFilial(1);

        var r = await Servico().PadroesAsync(false, 4);

        Assert.Equal(CadastroCidadeBairroService.BairroExterior, r.Value!.Bairro);
        Assert.Equal("Buenos Aires", r.Value.Cidade);
    }

    [Fact]
    public async Task OP_CR_12_ModoCidade_PaisEUfDaCidadeDoEndereco_SemDescricao()
    {
        EnderecoDaFilial(1);

        var r = await Servico().PadroesAsync(true, 3);

        // SetBairroPaisDefault: só o país e a UF; país da filial → descrição e bairro vazios (OP-CR-13).
        Assert.Equal(new CadastroRapidoDto(null, null, "RJ", Brasil, null, null, null), r.Value);
    }

    [Fact]
    public async Task OP_CR_03_ModoCidade_SemCidade_UsaOEnderecoComercialDaFilial_MesmoInativo()
    {
        EnderecoDaFilial(4, EnderecoTipo.Cobranca, id: 1);        // não é comercial: ignorado
        EnderecoDaFilial(3, ativo: false, id: 2);                 // RetornarEnderecoComercial não olha o Ativo

        var r = await Servico().PadroesAsync(true, null);

        Assert.Equal("RJ", r.Value!.Uf);
        Assert.Equal(Brasil, r.Value.IdPais);
        Assert.Null(r.Value.Bairro);
    }

    [Fact]
    public async Task OP_CR_03_ModoCidade_SemCidadeESemEnderecoDaFilial_TudoVazio()
    {
        var r = await Servico().PadroesAsync(true, null);

        Assert.True(r.IsSuccess);
        Assert.Equal(new CadastroRapidoDto(null, null, null, null, null, null, null), r.Value);
    }

    [Fact]
    public async Task OP_CR_13_ModoCidade_PaisDeForaComUfEx_BairroExterior()
    {
        EnderecoDaFilial(1);

        var r = await Servico().PadroesAsync(true, 4);

        Assert.Equal(new CadastroRapidoDto(null, null, "EX", Argentina, null, null, "EXTERIOR"), r.Value);
    }

    // ── Trocar o país (OP-CR-13/14) ───────────────────────────────────────────

    [Fact]
    public async Task OP_CR_14_TrocaParaPaisDeFora_InfoPaisEBairroExterior()
    {
        EnderecoDaFilial(1);

        var r = await Servico().TrocaPaisAsync(Argentina);

        Assert.Equal(new TrocaPaisRapidoDto(CidadeService.CepExterior, CidadeService.IbgeExterior, "EX", false, "EXTERIOR"), r);
    }

    [Fact]
    public async Task OP_CR_13_TrocaParaPaisDaFilial_LimpaCidadeEBairro()
    {
        EnderecoDaFilial(1);

        var r = await Servico().TrocaPaisAsync(Brasil);

        Assert.Equal(new TrocaPaisRapidoDto(null, null, null, true, null), r);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(Argentina)]
    public async Task OP_CR_13_SemPaisOuSemFilial_NadaMuda(int? idPais)
    {
        var r = await Servico().TrocaPaisAsync(idPais);       // sem endereço da filial

        Assert.Equal(new TrocaPaisRapidoDto(null, null, null, false, null), r);
    }

    // ── Aviso da UF (VAL-CR-01) ───────────────────────────────────────────────

    [Theory]
    [InlineData(Brasil, "EX", "O estado (EX) informado NÃO está coerente com o país informado.")]
    [InlineData(Brasil, "ex", "O estado (ex) informado NÃO está coerente com o país informado.")]
    [InlineData(Argentina, "EX", null)]
    [InlineData(Brasil, "SP", null)]
    [InlineData(Brasil, null, null)]
    public async Task VAL_CR_01_AvisoUf(int idPais, string? uf, string? mensagem)
    {
        EnderecoDaFilial(1);

        var r = await Servico().AvisoUfAsync(idPais, uf);

        Assert.Equal(mensagem, r.Mensagem);
    }

    [Fact]
    public async Task VAL_CR_01_SemEnderecoDaFilial_SemAviso()
    {
        Assert.Null((await Servico().AvisoUfAsync(Brasil, "EX")).Mensagem);
    }

    // ── Gravar cidade com bairro (OP-CR-15, CR-D1) ────────────────────────────

    [Fact]
    public async Task OP_CR_15_GravaCidadeEBairroJuntos()
    {
        var r = await Servico().CriarCidadeComBairroAsync(Nova(descricao: " Santos ", bairro: "  Gonzaga  "));

        Assert.True(r.IsSuccess);
        var c = await _read.Cidades.AsNoTracking().SingleAsync(x => x.IdCidade == 11856);
        Assert.Equal("Santos", c.Descricao);                                                    // OP-CI-01
        Assert.True(c.Ativo);
        Assert.Equal(Cidade.TipoCidadePadrao, c.IdTipoCidade);
        Assert.Equal(Usuario, c.IdUsuarioInclusao);
        var b = await _read.Bairros.AsNoTracking().SingleAsync(x => x.IdBairro == 67575);
        Assert.Equal("Gonzaga", b.Descricao);
        Assert.Equal(11856, b.IdCidade);
        Assert.True(b.Ativo);
        Assert.Equal(Usuario, b.IdUsuarioInclusao);
        Assert.Equal(11856, r.Value!.Cidade.IdCidade);
        Assert.Equal(67575, r.Value.Bairro.IdBairro);
        Assert.Equal("Santos", r.Value.Bairro.DescricaoCidade);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task VAL_CR_02_BairroVazio_Recusa(string? bairro)
    {
        var r = await Servico().CriarCidadeComBairroAsync(Nova(bairro: bairro));

        Assert.Equal(CadastroCidadeBairroService.MsgBairroObrigatorio, r.Errors[0].Mensagem);
        Assert.False(await _read.Cidades.AnyAsync(x => x.IdCidade == 11856));
    }

    [Fact]
    public async Task VAL_CR_03_RegraDaCidadeValePelaRotaNova()
    {
        var r = await Servico().CriarCidadeComBairroAsync(Nova(descricao: "São Paulo", cep: null, ibge: null));

        Assert.Equal(string.Format(CidadeService.MsgCidadeCadastrada, "São Paulo", 1), r.Errors[0].Mensagem); // VAL-CI-06
        Assert.False(await _read.Bairros.AnyAsync(x => x.IdBairro == 67575));
    }

    [Theory]
    [InlineData("A.", BairroService.MsgDescricaoMinimo)]                                     // VAL-BA-03
    [InlineData(null, "O campo Descrição deve ter no máximo 100 caracteres.")]               // VAL-BA-02
    public async Task CR_D1_BairroRecusado_NaoDeixaACidadeGravada(string? bairro, string mensagem)
    {
        var r = await Servico().CriarCidadeComBairroAsync(Nova(bairro: bairro ?? new string('b', 101)));

        Assert.Equal(mensagem, r.Errors[0].Mensagem);
        Assert.False(await _read.Cidades.AnyAsync(x => x.IdCidade == 11856));
        _sequencial.Verify(s => s.ProximoAsync(It.IsAny<string>(), It.IsAny<SequencialTipo>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task VAL_CR_03_CidadeDoExterior_ComOsValoresDoInfoPais()
    {
        EnderecoDaFilial(1);

        var r = await Servico().CriarCidadeComBairroAsync(Nova("Montevidéu", "EX", Argentina, CidadeService.CepExterior,
            CidadeService.IbgeExterior, CadastroCidadeBairroService.BairroExterior));

        Assert.True(r.IsSuccess);
        Assert.Equal("EXTERIOR", r.Value!.Bairro.Descricao);
    }
}
