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
using static Versatus.AcessoGlobal.Domain.Services.EntidadeTelefoneContatoService;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// spec docs/spec_entidade_telefones_contatos.md v1.0 — VAL-TE-01..02, VAL-CO-01..06, OP-TE-02/03, OP-CO-02/03 e o
/// PAR-03 (AceitaCnpjCpfInvalido) nos dois valores (Regra 21).
/// </summary>
public class EntidadeTelefoneContatoServiceTests : IDisposable
{
    private const string CpfValido = "52998224725";
    private const string CpfInvalido = "12345678900";
    private static readonly DateTime Hoje = new(2026, 12, 29);

    private readonly SqliteConnection _connection;
    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly Mock<IParametroRepository> _par = new();
    private readonly Mock<IGeradorSequencial> _sequencial = new();

    public EntidadeTelefoneContatoServiceTests()
    {
        _connection = new SqliteConnection("Filename=:memory:;Foreign Keys=True");
        _connection.Open();
        _context = new AcessoGlobalDbContext(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _read = new AcessoGlobalReadDbContext(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>().UseSqlite(_connection).Options);

        var tel = 500;
        var cont = 800;
        _sequencial.Setup(s => s.ProximoAsync("EntidadeTelefone", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(() => ++tel);
        _sequencial.Setup(s => s.ProximoAsync("EntidadeContato", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(() => ++cont);

        _context.TiposContato.Add(new TipoContato { IdTipoContato = 1, Descricao = "Comercial" });
        _context.TiposContato.Add(new TipoContato { IdTipoContato = 2, Descricao = "Financeiro" });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();
    }

    public void Dispose()
    {
        _read.Dispose();
        _context.Dispose();
        _connection.Dispose();
    }

    private EntidadeTelefoneContatoService Svc() => new(_read, _par.Object);

    private void AceitaInvalido(string? valor) =>
        _par.Setup(p => p.GetParametroValorAsync(ParAceitaCnpjCpfInvalido, It.IsAny<CancellationToken>())).ReturnsAsync(valor);

    private static EntidadeTelefone Fone(string? numero = "999998888", TelefoneTipo? tipo = TelefoneTipo.Celular) =>
        new() { TipoTelefone = tipo, Telefone = numero };

    private static EntidadeContato Contato(int tipo = 1, string nome = "Ana", string? cpf = null, DateTime? nascimento = null,
        string? email = null) =>
        new() { IdTipoContato = tipo, Nome = nome, Cpf = cpf, DataNascimento = nascimento, Email = email };

    // ── Telefone ─────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(TelefoneTipo.Comercial, 14)]
    [InlineData(TelefoneTipo.Residencial, 15)]
    [InlineData(TelefoneTipo.Fax, 16)]
    [InlineData(TelefoneTipo.Celular, 17)]
    public void TipoTelefone_UsaOsCodigosDoLegado_Regra19(TelefoneTipo tipo, int codigo) => Assert.Equal(codigo, (int)tipo);

    [Fact]
    public void TipoTelefone_SoTemOsQuatroValoresDoBanco() =>
        Assert.Equal(new[] { 14, 15, 16, 17 }, Enum.GetValues<TelefoneTipo>().Select(v => (int)v).OrderBy(v => v));

    [Fact]
    public void VAL_TE_01_ListaAsLinhasForaDe6a14()
    {
        var msg = ValidarTamanhoTelefones([Fone("12345"), Fone("123456"), Fone(null), Fone("12345678901234"), Fone("123456789012345")]);
        Assert.Equal("O telefone deve conter no mínimo 6 e no máximo 14 caracteres.\r\nVerifique na(s) linha(s) abaixo:\r\n\r\nLin:1\r\nLin:5\r\n", msg);
    }

    [Fact]
    public void VAL_TE_01_TelefoneVazioNaoConta_ComoNosImportadosDoDev()
    {
        // No dev o número está na Observação e o Telefone está vazio: grava.
        var importado = new EntidadeTelefone { TipoTelefone = TelefoneTipo.Celular, Observacao = "(65)9688-5229" };
        Assert.Empty(ValidarTelefones([importado]));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(13)]
    [InlineData(18)]
    public void VAL_TE_02_TipoObrigatorioEntre14e17(int? tipo)
    {
        var erros = ValidarTelefones([Fone(tipo: tipo is int t ? (TelefoneTipo)t : null)]);
        Assert.Equal(MsgTipoTelefone, Assert.Single(erros).Mensagem);
    }

    [Fact]
    public void OP_TE_02_TextoSoComEspacosViraNulo()
    {
        var t = ParaEntidade(5, new SalvarEntidadeTelefoneDto { TipoTelefone = 14, Ddd = "  ", Telefone = "999998888", Observacao = " " });
        Assert.Null(t.Ddd);
        Assert.Null(t.Observacao);
        Assert.Equal(TelefoneTipo.Comercial, t.TipoTelefone);
        Assert.Equal(5, t.IdEntidade);
    }

    // ── Contato ──────────────────────────────────────────────────────────────

    [Fact]
    public void VAL_CO_01_MesmoTipoEMesmoNome_SemDiferenciarMaiusculas()
    {
        var erros = ValidarContatos([Contato(1, "Ana"), Contato(1, "ANA"), Contato(2, "Ana")], false, Hoje);
        Assert.Equal(MsgContatoRepetido, Assert.Single(erros).Mensagem);
    }

    [Theory]
    [InlineData("False", CpfInvalido, true)]
    [InlineData(null, CpfInvalido, true)]
    [InlineData("True", CpfInvalido, false)]
    [InlineData("False", CpfValido, false)]
    [InlineData("False", null, false)]
    public async Task VAL_CO_02_CpfInvalido_SegueOPar03(string? par, string? cpf, bool recusa)
    {
        AceitaInvalido(par);
        var erros = await Svc().ValidarContatosAsync([Contato(cpf: cpf)]);
        if (recusa) Assert.Equal(MsgCpfInvalido, Assert.Single(erros).Mensagem);
        else Assert.Empty(erros);
    }

    [Fact]
    public void VAL_CO_04_NascimentoTemDeSerAnteriorAHoje()
    {
        Assert.Null(ValidarNascimento(Hoje.AddDays(-1), Hoje));
        Assert.Null(ValidarNascimento(null, Hoje));
        Assert.Equal("A data nascimento '29/12/2026' informada deve ser INFERIOR a data atual (29/12/2026).", ValidarNascimento(Hoje, Hoje));
        Assert.Equal("A data nascimento '30/12/2026' informada deve ser INFERIOR a data atual (29/12/2026).", ValidarNascimento(Hoje.AddDays(1), Hoje));
    }

    [Theory]
    [InlineData("ana@empresa.com.br", true)]
    [InlineData("ana@empresa.com.br;financeiro@empresa.com", true)]
    [InlineData("ana@empresa.com.br; financeiro@empresa.com", false)] // o legado não tira o espaço depois do ";"
    [InlineData("ana@empresa", false)]
    [InlineData("ana empresa.com", false)]
    public void VAL_CO_05_Email_ExpressaoDoLegado(string email, bool valido) => Assert.Equal(valido, EmailValido(email));

    [Fact]
    public void VAL_CO_05_RT_D2_ValidaOEmailNovo()
    {
        // Legado: validava o e-mail antigo e recusava qualquer e-mail num contato novo. Aqui vale o informado.
        Assert.Empty(ValidarContatos([Contato(email: "ana@empresa.com.br")], false, Hoje));
        Assert.Equal("O endereço de e-mail informado 'ana@empresa' NÃO está preenchido corretamente.",
            Assert.Single(ValidarContatos([Contato(email: "ana@empresa")], false, Hoje)).Mensagem);
    }

    [Fact]
    public void VAL_CO_06_TipoENomeObrigatorios_RT_D3()
    {
        var erros = ValidarContatos([new EntidadeContato()], false, Hoje).Select(e => e.Mensagem).ToList();
        Assert.Contains(MsgTipoContato, erros);
        Assert.Contains(MsgNomeContato, erros);
    }

    [Fact]
    public async Task TipoContatoNaoCadastrado_Recusa()
    {
        var erros = await Svc().ValidarContatosAsync([Contato(tipo: 99)]);
        Assert.Equal(CadastroRegras.MsgNaoCadastrado("Tipo de contato"), Assert.Single(erros).Mensagem);
    }

    [Fact]
    public void OP_CO_02_CpfSoDigitos_ETextoVazioViraNulo()
    {
        var c = ParaEntidade(5, new SalvarEntidadeContatoDto { IdTipoContato = 1, Nome = "Ana", Cpf = "529.982.247-25", Rg = " ", Email = "" });
        Assert.Equal(CpfValido, c.Cpf);
        Assert.Null(c.Rg);
        Assert.Null(c.Email);
    }

    // ── Gravação na Entidade (OP-TE-03 / OP-CO-03) ───────────────────────────

    private EntidadeService Entidades()
    {
        var sp = new ServiceCollection().AddSingleton(Svc()).BuildServiceProvider();
        return new EntidadeService(new Mock<IEntidadeRepository>().Object, _par.Object, _sequencial.Object, new Mock<IContextoExecucao>().Object,
            NullLogger<EntidadeService>.Instance, _context, sp);
    }

    [Fact]
    public async Task OP_TE_03_OP_CO_03_NovoAlteradoExcluido()
    {
        var fones = new[] { new EntidadeTelefone { IdEntidadeTelefone = 1, IdEntidade = 5 }, new EntidadeTelefone { IdEntidadeTelefone = 2, IdEntidade = 5 } };
        var contatos = new[] { new EntidadeContato { IdEntidadeContato = 3, IdEntidade = 5 } };
        var r = await Entidades().PrepararTelefonesContatosAsync(5,
            [new SalvarEntidadeTelefoneDto { IdEntidadeTelefone = 1, TipoTelefone = 14, Telefone = "33334444" },
             new SalvarEntidadeTelefoneDto { IdEntidadeTelefone = 77, TipoTelefone = 17, Telefone = "999998888" }],
            [new SalvarEntidadeContatoDto { IdTipoContato = 1, Nome = "Ana" }],
            fones, contatos, default);

        Assert.Empty(r.Erros);
        Assert.Equal(1, r.Telefones[0].IdEntidadeTelefone);    // alterado
        Assert.Equal(501, r.Telefones[1].IdEntidadeTelefone);  // id 77 não é desta entidade: novo, pelo sequencial
        Assert.Equal(new[] { 2 }, r.ExcluirTelefones);
        Assert.Equal(801, Assert.Single(r.Contatos).IdEntidadeContato);
        Assert.Equal(new[] { 3 }, r.ExcluirContatos);
    }

    [Fact]
    public async Task ListaInvalida_NaoGastaSequencial()
    {
        var r = await Entidades().PrepararTelefonesContatosAsync(5,
            [new SalvarEntidadeTelefoneDto { TipoTelefone = 17, Telefone = "123" }], [], [], [], default);
        Assert.Single(r.Erros);
        _sequencial.Verify(s => s.ProximoAsync(It.IsAny<string>(), It.IsAny<SequencialTipo>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
