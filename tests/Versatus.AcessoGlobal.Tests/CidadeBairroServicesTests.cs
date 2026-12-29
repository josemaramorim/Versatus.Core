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
/// spec docs/spec_cadastro_cidade_bairro.md v1.0 — Cidade (VAL-CI-01..09, OP-CI-01..05), Bairro (VAL-BA-01..04,
/// OP-BA-01..04) e a exclusão em uso (OP-CD-01).
/// </summary>
public class CidadeBairroServicesTests : IDisposable
{
    private const int Filial = 1;
    private const int Usuario = 7;

    private readonly SqliteConnection _connection;
    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly Mock<IGeradorSequencial> _sequencial = new();
    private readonly Mock<IContextoExecucao> _contexto = new();
    private readonly Mock<IViolacaoChaveEstrangeira> _fk = new();

    public CidadeBairroServicesTests()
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
        _fk.Setup(f => f.Eh(It.IsAny<DbUpdateException>())).Returns(true); // no SQLite a recusa da FK é outra exceção

        _context.Paises.Add(new Pais { IdPais = 1, Descricao = "Brasil", CodigoBACEN = "1058" });
        _context.Paises.Add(new Pais { IdPais = 2, Descricao = "Argentina", CodigoBACEN = "0639" });
        _context.Estados.Add(new Estado { Uf = "SP", Descricao = "São Paulo", CodigoIBGE = "35" });
        _context.Estados.Add(new Estado { Uf = "RJ", Descricao = "Rio de Janeiro", CodigoIBGE = "33" });
        _context.TiposLogradouro.Add(new TipoLogradouro { IdTipoLogradouro = 1, Descricao = "Rua" });
        _context.Cidades.Add(new Cidade { IdCidade = 1, IdPais = 1, Uf = "SP", Descricao = "São Paulo", CodigoIBGE = "3550308" });
        _context.Cidades.Add(new Cidade { IdCidade = 2, IdPais = 1, Uf = "SP", Descricao = "Campinas", Sistema = true });
        _context.Cidades.Add(new Cidade { IdCidade = 3, IdPais = 1, Uf = "RJ", Descricao = "Niterói" });
        _context.Bairros.Add(new Bairro { IdBairro = 1, IdCidade = 1, Descricao = "Centro" });
        _context.Bairros.Add(new Bairro { IdBairro = 2, IdCidade = 2, Descricao = "Cambuí", Sistema = true });
        _context.Bairros.Add(new Bairro { IdBairro = 3, IdCidade = 3, Descricao = "Icaraí" });
        _context.Enderecos.Add(new Endereco { IdEndereco = 1, IdCidade = 1, IdTipoLogradouro = 1, Cep = "01001000", Complemento = "" });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();
    }

    public void Dispose()
    {
        _read.Dispose();
        _context.Dispose();
        _connection.Dispose();
    }

    private CidadeService Cidade() => new(_context, _read, _sequencial.Object, _contexto.Object, _fk.Object);
    private BairroService Bairro() => new(_context, _read, _sequencial.Object, _contexto.Object, _fk.Object);

    private static SalvarCidadeDto NovaCidade(string descricao = "Santos", string uf = "SP", int? idPais = 1, string? cep = "11010000",
        string? ibge = "3548500") => new(descricao, uf, idPais, cep, ibge, true);

    /// <summary>Endereço Comercial ativo da entidade da filial (GetEntidadePaisFilialLogado), sem montar a Entidade inteira.</summary>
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

    // ── Cidade ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Cidade_Inclusao_GravaComoOLegado()
    {
        var r = await Cidade().CriarAsync(NovaCidade(descricao: "  Santos  "));

        Assert.True(r.IsSuccess);
        var c = await _read.Cidades.AsNoTracking().SingleAsync(x => x.IdCidade == 11856);
        Assert.Equal("Santos", c.Descricao);                                                   // OP-CI-01
        Assert.Equal(Domain.Location.Cidade.TipoCidadePadrao, c.IdTipoCidade);                 // construtor: 1795
        Assert.Equal(0m, c.Latitude);
        Assert.Equal(0m, c.Longitude);
        Assert.Null(c.CodigoCidade);
        Assert.Null(c.Chave);
        Assert.False(c.Sistema);
        Assert.Equal(Usuario, c.IdUsuarioInclusao);                                            // OP-CI-05
        Assert.NotNull(c.DataInclusao);
        Assert.Null(c.IdUsuarioAlteracao);
        Assert.Equal("Brasil", r.Value!.DescricaoPais);
        Assert.True(r.Value.PermiteAlterar);
    }

    [Theory]
    [InlineData("", "SP", 1, "O campo Descrição é obrigatório")]                              // VAL-CI-01
    [InlineData("Santos", "", 1, "O campo UF é obrigatório")]
    [InlineData("Santos", "SP", null, "O campo País é obrigatório")]
    [InlineData("Santos", "SPX", 1, "O campo UF deve ter no máximo 2 caracteres.")]           // VAL-CI-02
    public async Task Cidade_Obrigatorios_e_Tamanhos(string descricao, string uf, int? idPais, string mensagem)
    {
        var r = await Cidade().CriarAsync(NovaCidade(descricao, uf, idPais));
        Assert.Equal(mensagem, r.Errors[0].Mensagem);
    }

    [Fact]
    public async Task Cidade_TamanhoDescricao_VAL_CI_02()
    {
        var r = await Cidade().CriarAsync(NovaCidade(new string('a', 51)));
        Assert.Equal("O campo Descrição deve ter no máximo 50 caracteres.", r.Errors[0].Mensagem);
    }

    [Theory]
    [InlineData("S.", CidadeService.MsgDescricaoMinimo, "11010000", "3548500")]              // VAL-CI-03 (sem ponto: 1 caractere)
    [InlineData("Santos", CidadeService.MsgCepNumerico, "1101000a", "3548500")]               // VAL-CI-04
    [InlineData("Santos", CidadeService.MsgCepTamanho, "1101000", "3548500")]                 // VAL-CI-05
    [InlineData("Santos", CidadeService.MsgIbgeNumerico, "11010000", "35485a0")]              // VAL-CI-07
    [InlineData("Santos", CidadeService.MsgIbgeTamanho, "11010000", "354850")]                // VAL-CI-08
    public async Task Cidade_Regras(string descricao, string mensagem, string cep, string ibge)
    {
        var r = await Cidade().CriarAsync(NovaCidade(descricao, cep: cep, ibge: ibge));
        Assert.Equal(mensagem, r.Errors[0].Mensagem);
    }

    [Fact]
    public async Task Cidade_CepEIbgeVazios_Passam()
    {
        var r = await Cidade().CriarAsync(NovaCidade(cep: "", ibge: null));
        Assert.True(r.IsSuccess);
        Assert.Null(r.Value!.Cep);
    }

    [Fact]
    public async Task Cidade_Repetida_VAL_CI_06()
    {
        var r = await Cidade().CriarAsync(NovaCidade("São Paulo", ibge: "3550308"));
        Assert.Equal("Para a cidade 'São Paulo' informada já EXISTE um cadastro com ID: 1.", r.Errors[0].Mensagem);

        // mesma descrição em outra UF passa; a própria cidade na alteração não conta
        Assert.True((await Cidade().CriarAsync(NovaCidade("São Paulo", "RJ", ibge: "3304557"))).IsSuccess);
        Assert.True((await Cidade().AtualizarAsync(1, NovaCidade("São Paulo", ibge: "3550308"))).IsSuccess);
    }

    [Fact]
    public async Task Cidade_IbgeDiferenteDoEstado_VAL_CI_09()
    {
        var r = await Cidade().CriarAsync(NovaCidade(ibge: "3304557"));
        Assert.Equal("O código do IBGE informado na cidade é inválido em relação ao do estado.\r\nNo campo IBGE está '33' e no cadastro do Estado '35'.",
            r.Errors[0].Mensagem);
    }

    [Fact]
    public async Task Cidade_IbgeSemEspacosNasPontas_OP_CI_02()
    {
        // " 354850" cabe na coluna (7); sem o trim cairia na VAL-CI-09 (" 3" ≠ "35"); com o trim fica com 6 dígitos.
        var r = await Cidade().CriarAsync(NovaCidade(ibge: " 354850"));
        Assert.Equal(CidadeService.MsgIbgeTamanho, r.Errors[0].Mensagem);
    }

    [Fact]
    public async Task Cidade_PaisOuUfNaoCadastrados_Recusa()
    {
        Assert.Equal("O campo País informado não está cadastrado.", (await Cidade().CriarAsync(NovaCidade(idPais: 9))).Errors[0].Mensagem);
        Assert.Equal("O campo UF informado não está cadastrado.", (await Cidade().CriarAsync(NovaCidade(uf: "XX"))).Errors[0].Mensagem);
    }

    [Fact]
    public async Task Cidade_Alteracao_Auditoria_OP_CI_05()
    {
        var r = await Cidade().AtualizarAsync(3, NovaCidade("Niterói", "RJ", ibge: "3303302"));
        Assert.True(r.IsSuccess);
        var c = await _read.Cidades.AsNoTracking().SingleAsync(x => x.IdCidade == 3);
        Assert.Equal(Usuario, c.IdUsuarioAlteracao);
        Assert.NotNull(c.HoraAlteracao);
    }

    [Fact]
    public async Task Cidade_DoSistema_SoOMasterAlteraOuExclui_OP_CI_04()
    {
        var alterar = await Cidade().AtualizarAsync(2, NovaCidade("Campinas", ibge: null));
        Assert.Equal(CadastroRegras.MsgRegistroSistema, alterar.Errors[0].Mensagem);
        Assert.Equal(CadastroRegras.MsgRegistroSistema, (await Cidade().ExcluirAsync(2)).Errors[0].Mensagem);
        Assert.False((await Cidade().ObterPorIdAsync(2))!.PermiteAlterar);
        Assert.True((await Cidade().ObterPorIdAsync(3))!.PermiteAlterar);

        _contexto.Setup(c => c.IdUsuario).Returns(CadastroRegras.UsuarioMaster);
        Assert.True((await Cidade().ObterPorIdAsync(2))!.PermiteAlterar);
        Assert.True((await Cidade().AtualizarAsync(2, NovaCidade("Campinas", ibge: null))).IsSuccess);
    }

    [Fact]
    public async Task Cidade_EmUso_OP_CD_01()
    {
        var r = await Cidade().ExcluirAsync(1);
        Assert.Equal(CadastroRegras.MsgEmUso, r.Errors[0].Mensagem);
        Assert.True(await _read.Cidades.AnyAsync(c => c.IdCidade == 1));
    }

    [Fact]
    public async Task Cidade_InfoPais_PaisEstrangeiro_PreencheExterior_OP_CI_03()
    {
        EnderecoDaFilial(idCidade: 1); // filial no Brasil
        _context.Estados.Add(new Estado { Uf = "EX", Descricao = "EXTERIOR", CodigoIBGE = "99" });
        _context.SaveChanges();

        Assert.Equal(new InfoPaisCidadeDto("00000000", "9999999", "EX"), await Cidade().InfoPaisAsync(2));
    }

    [Fact]
    public async Task Cidade_InfoPais_SemEstadoEX_UfVazia()
    {
        EnderecoDaFilial(idCidade: 1);
        Assert.Equal(new InfoPaisCidadeDto("00000000", "9999999", null), await Cidade().InfoPaisAsync(2));
    }

    [Fact]
    public async Task Cidade_InfoPais_PaisDaFilial_Limpa_CB_D3()
    {
        EnderecoDaFilial(idCidade: 1);
        Assert.Equal(new InfoPaisCidadeDto(null, null, null), await Cidade().InfoPaisAsync(1));
    }

    [Fact]
    public async Task Cidade_InfoPais_SemPaisOuFilialSemEnderecoComercial_Limpa()
    {
        Assert.Equal(new InfoPaisCidadeDto(null, null, null), await Cidade().InfoPaisAsync(null));
        Assert.Equal(new InfoPaisCidadeDto(null, null, null), await Cidade().InfoPaisAsync(9)); // país inexistente
        Assert.Equal(new InfoPaisCidadeDto(null, null, null), await Cidade().InfoPaisAsync(2)); // filial sem endereço

        EnderecoDaFilial(idCidade: 1, tipo: EnderecoTipo.Cobranca);                            // só Comercial conta
        EnderecoDaFilial(idCidade: 1, ativo: false, id: 2);                                    // só ativo conta
        Assert.Equal(new InfoPaisCidadeDto(null, null, null), await Cidade().InfoPaisAsync(2));
    }

    [Fact]
    public async Task Cidade_Lookup_MostraAUf_CB_D2()
    {
        var l = await Cidade().LookupAsync("Camp");
        Assert.Equal("Campinas - SP", Assert.Single(l).Descricao);
    }

    [Fact]
    public async Task Cidade_Lista_FiltraPorUf()
    {
        var r = await Cidade().ListarPaginadoAsync(1, 10, null, null, "RJ");
        Assert.Equal("Niterói", Assert.Single(r.Items).Descricao);
    }

    // ── Bairro ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Bairro_Inclusao_GravaComoOLegado()
    {
        var r = await Bairro().CriarAsync(new SalvarBairroDto("  Vila Mariana  ", 1, true));

        Assert.True(r.IsSuccess);
        var b = await _read.Bairros.AsNoTracking().SingleAsync(x => x.IdBairro == 67575);
        Assert.Equal("Vila Mariana", b.Descricao);                                             // OP-BA-01
        Assert.False(b.Sistema);
        Assert.Equal(Usuario, b.IdUsuarioInclusao);                                            // OP-BA-04
        Assert.Equal("SP", r.Value!.Uf);                                                       // OP-BA-02
        Assert.Equal("São Paulo", r.Value.DescricaoCidade);
    }

    [Theory]
    [InlineData("", 1, "O campo Descrição é obrigatório")]                                    // VAL-BA-01
    [InlineData("Vila", null, "O campo Cidade é obrigatório")]
    [InlineData("V-", 1, BairroService.MsgDescricaoMinimo)]                                   // VAL-BA-03
    [InlineData("Vila", 99, "O campo Cidade informado não está cadastrado.")]
    public async Task Bairro_Regras(string descricao, int? idCidade, string mensagem)
    {
        var r = await Bairro().CriarAsync(new SalvarBairroDto(descricao, idCidade, true));
        Assert.Equal(mensagem, r.Errors[0].Mensagem);
    }

    [Fact]
    public async Task Bairro_TamanhoDescricao_VAL_BA_02()
    {
        var r = await Bairro().CriarAsync(new SalvarBairroDto(new string('a', 101), 1, true));
        Assert.Equal("O campo Descrição deve ter no máximo 100 caracteres.", r.Errors[0].Mensagem);
    }

    [Fact]
    public async Task Bairro_Repetido_VAL_BA_04()
    {
        var r = await Bairro().CriarAsync(new SalvarBairroDto("Centro", 1, true));
        Assert.Equal("O bairro/cidade (Centro/São Paulo) informado já foi cadastrado. Verifique.", r.Errors[0].Mensagem);

        Assert.True((await Bairro().CriarAsync(new SalvarBairroDto("Centro", 3, true))).IsSuccess); // outra cidade
        Assert.True((await Bairro().AtualizarAsync(1, new SalvarBairroDto("Centro", 1, false))).IsSuccess); // o próprio
    }

    [Fact]
    public async Task Bairro_DoSistema_SoOMasterAlteraOuExclui_OP_BA_03()
    {
        Assert.Equal(CadastroRegras.MsgRegistroSistema, (await Bairro().AtualizarAsync(2, new SalvarBairroDto("Cambuí", 2, true))).Errors[0].Mensagem);
        Assert.Equal(CadastroRegras.MsgRegistroSistema, (await Bairro().ExcluirAsync(2)).Errors[0].Mensagem);

        _contexto.Setup(c => c.IdUsuario).Returns(CadastroRegras.UsuarioMaster);
        Assert.True((await Bairro().ExcluirAsync(2)).IsSuccess);
    }

    [Fact]
    public async Task Bairro_Exclusao_e_Auditoria()
    {
        Assert.True((await Bairro().AtualizarAsync(3, new SalvarBairroDto("Icaraí", 3, false))).IsSuccess);
        Assert.Equal(Usuario, (await _read.Bairros.AsNoTracking().SingleAsync(x => x.IdBairro == 3)).IdUsuarioAlteracao);
        Assert.True((await Bairro().ExcluirAsync(3)).IsSuccess);
        Assert.False(await _read.Bairros.AnyAsync(b => b.IdBairro == 3));
    }

    [Fact]
    public async Task Bairro_Lookup_MostraCidadeEUf_e_FiltraPorCidade()
    {
        var l = await Bairro().LookupAsync("Ica", null);
        Assert.Equal("Icaraí - Niterói/RJ", Assert.Single(l).Descricao);
        Assert.Empty(await Bairro().LookupAsync("Ica", 1));
        Assert.Equal("Cambuí", Assert.Single((await Bairro().ListarPaginadoAsync(1, 10, null, null, 2)).Items).Descricao);
    }
}
