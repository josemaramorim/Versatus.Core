using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.AcessoGlobal.Domain.Classification;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Finance;
using Versatus.AcessoGlobal.Domain.Security;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Versatus.Framework.Validation;
using Xunit;
using static Versatus.AcessoGlobal.Domain.Services.EntidadeFornecedorService;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>spec docs/spec_entidade_fornecedor_parte1.md v1.0 — VAL-FN-01..05, OP-FN-01..04, FN-D2..D5.</summary>
public class EntidadeFornecedorServiceTests : IDisposable
{
    private const int Usuario = 7;
    private const int Id = 600;
    private const int Repr1 = 601;
    private const int Repr2 = 602;
    private const int NaoRepr = 603;
    private const int Sintetico = 33;
    private const int Analitico = 34;
    private static readonly DateTime Agora1 = new(2027, 1, 1, 10, 0, 0);

    private readonly SqliteConnection _connection;
    private readonly AcessoGlobalDbContext _context;
    private readonly Mock<IContextoExecucao> _ctx = new();
    private readonly Mock<IGeradorSequencial> _gerador = new();
    private int _seq = 900;
    private DateTime _agora = Agora1;

    private sealed class Relogio : EntidadeFornecedorService
    {
        private readonly Func<DateTime> _agora;
        public Relogio(AcessoGlobalDbContext c, IContextoExecucao x, IGeradorSequencial g, Func<DateTime> agora) : base(c, x, g) { _agora = agora; }
        protected override DateTime Agora() => _agora();
    }

    public EntidadeFornecedorServiceTests()
    {
        _connection = new SqliteConnection("Filename=:memory:;Foreign Keys=True");
        _connection.Open();
        _context = new AcessoGlobalDbContext(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _context.Entidades.Add(new Entidade { IdEntidade = Id, Nome = "Fornecedor Teste", IsFornecedor = true });
        _context.Entidades.Add(new Entidade { IdEntidade = Repr1, Nome = "Ana Repr", IsRepresentante = true });
        _context.Entidades.Add(new Entidade { IdEntidade = Repr2, Nome = "Bia Repr", IsRepresentante = true });
        _context.Entidades.Add(new Entidade { IdEntidade = NaoRepr, Nome = "Sem papel" });
        _context.Representantes.Add(new Representante { IdRepresentante = Repr1 });
        _context.Representantes.Add(new Representante { IdRepresentante = Repr2 });
        _context.Representantes.Add(new Representante { IdRepresentante = Id }); // a própria entidade também é representante
        _context.Usuarios.Add(new Usuario { IdUsuario = Usuario, Login = "u7", Nome = "Beltrano" });
        _context.Categorias.Add(new Categoria { IdCategoria = 1, Descricao = "Grupo", IdSinteticoAnalitico = Sintetico });
        _context.Categorias.Add(new Categoria { IdCategoria = 2, Descricao = "Folha", IdSinteticoAnalitico = Analitico, IdCategoriaPai = 1 });
        _context.Bancos.Add(new Banco { IdBanco = 1, Descricao = "Banco do Brasil S.A.", Ativo = true });
        _context.Bancos.Add(new Banco { IdBanco = 341, Descricao = "Itaú Unibanco S.A.", Ativo = true });
        _context.Bancos.Add(new Banco { IdBanco = 999, Descricao = "Banco Antigo", Ativo = false });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();
        _ctx.SetupGet(c => c.IdUsuario).Returns(Usuario);
        _gerador.Setup(g => g.ProximoAsync(SeqConta, SequencialTipo.Geral, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => ++_seq);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private EntidadeFornecedorService Svc() => new Relogio(_context, _ctx.Object, _gerador.Object, () => _agora);

    private async Task<List<ValidationError>> Sync(bool marcado, SalvarFornecedorDto? dto)
    {
        var r = await Svc().SincronizarAsync(Id, marcado, dto);
        _context.ChangeTracker.Clear();
        return r;
    }

    private Task<Fornecedor?> Gravado() => _context.Fornecedores.AsNoTracking().FirstOrDefaultAsync(f => f.IdFornecedor == Id);

    private static SalvarFornecedorContaDto Conta(int banco = 1, string? favorecido = "Fornecedor Teste", int? id = null) => new()
    {
        IdFornecedorConta = id, IdBanco = banco, Agencia = "1234", DigitoAgencia = "5", ContaCorrente = "987654", DigitoConta = "0",
        TipoConta = "Corrente", Favorecido = favorecido, CpfCnpjFavorecido = "12345678000199",
    };

    [Fact]
    public async Task OPFN01_Inclusao_SemBloco_NasceComCotacaoEAtivo()
    {
        (await Sync(true, null)).Should().BeEmpty();
        var f = await Gravado();
        f.Should().NotBeNull();
        f!.IsFornecedorCotacao.Should().BeTrue();
        f.Ativo.Should().BeTrue();
        f.IdUsuarioInclusao.Should().Be(Usuario);
        f.DataInclusao.Should().Be(Agora1.Date);
        f.HoraInclusao.Should().Be(Agora1);
        f.IdUsuarioAlteracao.Should().BeNull();
    }

    [Fact]
    public async Task OPFN01_DtoPadrao_CotacaoUm()
    {
        new SalvarFornecedorDto().FornecedorCotacao.Should().BeTrue();
        (await Sync(true, new SalvarFornecedorDto { CodigoAlternativo = " ABC " })).Should().BeEmpty();
        var f = await Gravado();
        f!.IsFornecedorCotacao.Should().BeTrue();
        f.CodigoAlternativo.Should().Be("ABC");
    }

    [Fact]
    public async Task OPFN02_Alteracao_GravaCamposEAuditoria()
    {
        await Sync(true, null);
        _agora = Agora1.AddHours(2);
        (await Sync(true, new SalvarFornecedorDto { IdCategoria = 2, FornecedorCotacao = false, Ativo = false })).Should().BeEmpty();
        var f = await Gravado();
        f!.IdCategoria.Should().Be(2);
        f.IsFornecedorCotacao.Should().BeFalse();
        f.Ativo.Should().BeFalse();
        f.IdUsuarioAlteracao.Should().Be(Usuario);
        f.HoraAlteracao.Should().Be(Agora1.AddHours(2));
        f.HoraInclusao.Should().Be(Agora1);
    }

    [Fact]
    public async Task FND2_Gravado_SemBloco_NaoMexe()
    {
        await Sync(true, new SalvarFornecedorDto { IdCategoria = 2, Representantes = new() { Repr1 }, Contas = new() { Conta() } });
        (await Sync(true, null)).Should().BeEmpty();
        var f = await Gravado();
        f!.IdCategoria.Should().Be(2);
        f.IdUsuarioAlteracao.Should().BeNull();
        (await _context.FornecedoresRepresentante.CountAsync()).Should().Be(1);
        (await _context.FornecedoresConta.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task FND2_ListasNulas_NaoMexemNoGravado()
    {
        await Sync(true, new SalvarFornecedorDto { Representantes = new() { Repr1 }, Contas = new() { Conta() } });
        (await Sync(true, new SalvarFornecedorDto { CodigoAlternativo = "X" })).Should().BeEmpty();
        (await _context.FornecedoresRepresentante.CountAsync()).Should().Be(1);
        (await _context.FornecedoresConta.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task VALFN01_CategoriaSintetica_Recusa()
    {
        var erros = await Sync(true, new SalvarFornecedorDto { IdCategoria = 1 });
        erros.Should().ContainSingle(e => e.Campo == "Fornecedor.IdCategoria" && e.Mensagem == MsgCategoriaSintetica);
        (await Gravado()).Should().BeNull();
    }

    [Fact]
    public async Task VALFN01_CategoriaInexistente_Recusa()
    {
        var erros = await Sync(true, new SalvarFornecedorDto { IdCategoria = 77 });
        erros.Should().ContainSingle(e => e.Campo == "Fornecedor.IdCategoria" && e.Mensagem == CadastroRegras.MsgNaoCadastrado("Categoria"));
    }

    [Fact]
    public async Task CondicaoInexistente_Recusa()
    {
        var erros = await Sync(true, new SalvarFornecedorDto { IdCondicaoPagamento = 77 });
        erros.Should().ContainSingle(e => e.Campo == "Fornecedor.IdCondicaoPagamento");
    }

    [Fact]
    public async Task Representantes_IncluiEDepoisTira()
    {
        (await Sync(true, new SalvarFornecedorDto { Representantes = new() { Repr1, Repr2 } })).Should().BeEmpty();
        (await _context.FornecedoresRepresentante.Select(r => r.IdRepresentante).OrderBy(i => i).ToListAsync())
            .Should().Equal(Repr1, Repr2);
        (await Sync(true, new SalvarFornecedorDto { Representantes = new() { Repr2 } })).Should().BeEmpty();
        (await _context.FornecedoresRepresentante.Select(r => r.IdRepresentante).ToListAsync()).Should().Equal(Repr2);
    }

    [Fact]
    public async Task VALFN02_RepresentanteIgualEntidade_Recusa()
    {
        var erros = await Sync(true, new SalvarFornecedorDto { Representantes = new() { Id } });
        erros.Should().ContainSingle(e => e.Mensagem == string.Format(MsgRepresentanteIgualEntidade, Id));
        erros[0].Mensagem.Should().Be("O representante informado deve ser diferente do cadastro da entidade (600) selecionada.");
    }

    [Fact]
    public async Task VALFN03_RepresentanteRepetido_Recusa()
    {
        var erros = await Sync(true, new SalvarFornecedorDto { Representantes = new() { Repr1, Repr1 } });
        erros.Should().ContainSingle(e => e.Mensagem == MsgRepresentanteRepetido);
    }

    [Fact]
    public async Task FND3_RepresentanteNaoCadastrado_Recusa()
    {
        var erros = await Sync(true, new SalvarFornecedorDto { Representantes = new() { NaoRepr } });
        erros.Should().ContainSingle(e => e.Mensagem == CadastroRegras.MsgNaoCadastrado("Representante"));
    }

    [Fact]
    public async Task OPFN04_Contas_NovaRecebeSequencial_GravadaAtualiza_TiradaSai()
    {
        (await Sync(true, new SalvarFornecedorDto { Contas = new() { Conta(), Conta(banco: 341) } })).Should().BeEmpty();
        var ids = await _context.FornecedoresConta.OrderBy(c => c.IdFornecedorConta).Select(c => c.IdFornecedorConta).ToListAsync();
        ids.Should().Equal(901, 902);

        var alterada = Conta(banco: 341, id: 902) with { Agencia = "4321", TipoConta = " " };
        (await Sync(true, new SalvarFornecedorDto { Contas = new() { alterada } })).Should().BeEmpty();
        var c = await _context.FornecedoresConta.AsNoTracking().SingleAsync();
        c.IdFornecedorConta.Should().Be(902);
        c.Agencia.Should().Be("4321");
        c.TipoConta.Should().BeNull();
    }

    [Fact]
    public async Task OPFN04_ContaComIdDeOutro_ContaComoNova()
    {
        (await Sync(true, new SalvarFornecedorDto { Contas = new() { Conta(id: 12345) } })).Should().BeEmpty();
        (await _context.FornecedoresConta.AsNoTracking().SingleAsync()).IdFornecedorConta.Should().Be(901);
    }

    [Fact]
    public async Task VALFN05_FavorecidoCortadoEm50()
    {
        var longo = new string('x', 60);
        (await Sync(true, new SalvarFornecedorDto { Contas = new() { Conta(favorecido: longo) } })).Should().BeEmpty();
        (await _context.FornecedoresConta.AsNoTracking().SingleAsync()).Favorecido.Should().Be(new string('x', 50));
    }

    [Fact]
    public async Task FND4_CamposObrigatoriosDaConta()
    {
        var vazia = new SalvarFornecedorContaDto { IdBanco = 0, Agencia = " ", DigitoAgencia = null, ContaCorrente = "", DigitoConta = null };
        var erros = await Sync(true, new SalvarFornecedorDto { Contas = new() { vazia, vazia } });
        erros.Select(e => e.Mensagem).Should().BeEquivalentTo(new[] { MsgBanco, MsgAgencia, MsgDigitoAgencia, MsgConta, MsgDigitoConta });
        (await Gravado()).Should().BeNull();
    }

    [Fact]
    public async Task FND4_BancoNaoCadastrado_Recusa()
    {
        var erros = await Sync(true, new SalvarFornecedorDto { Contas = new() { Conta(banco: 5) } });
        erros.Should().ContainSingle(e => e.Mensagem == CadastroRegras.MsgNaoCadastrado("Banco"));
    }

    [Fact]
    public async Task OPFN03_Desmarcar_ExcluiFornecedorContasERepresentantes()
    {
        await Sync(true, new SalvarFornecedorDto { Representantes = new() { Repr1 }, Contas = new() { Conta() } });
        (await Sync(false, null)).Should().BeEmpty();
        (await Gravado()).Should().BeNull();
        (await _context.FornecedoresConta.CountAsync()).Should().Be(0);
        (await _context.FornecedoresRepresentante.CountAsync()).Should().Be(0);
        (await _context.Representantes.CountAsync()).Should().Be(3); // o representante em si fica
    }

    [Fact]
    public async Task Obter_SemFornecedor_Padroes()
    {
        var d = await Svc().ObterAsync(Id);
        d.Existe.Should().BeFalse();
        d.FornecedorCotacao.Should().BeTrue();
        d.Ativo.Should().BeTrue();
    }

    [Fact]
    public async Task Obter_Gravado_TrazListasComNomesEUsuario()
    {
        await Sync(true, new SalvarFornecedorDto { IdCategoria = 2, Representantes = new() { Repr2, Repr1 }, Contas = new() { Conta(banco: 341) } });
        var d = await Svc().ObterAsync(Id);
        d.Existe.Should().BeTrue();
        d.IdCategoria.Should().Be(2);
        d.Representantes.Select(r => r.Nome).Should().Equal("Ana Repr", "Bia Repr");
        d.Contas.Should().ContainSingle(c => c.IdBanco == 341 && c.DescricaoBanco == "Itaú Unibanco S.A.");
        d.UsuarioInclusao.Should().Be("7 - Beltrano");
    }

    [Fact]
    public async Task FND5_LookupBancos_SoAtivos_CodigoExatoAchaInativo()
    {
        (await Svc().LookupBancosAsync(null)).Select(b => b.Id).Should().Equal("1", "341");
        (await Svc().LookupBancosAsync("Itaú")).Should().ContainSingle(b => b.Id == "341");
        (await Svc().LookupBancosAsync("999")).Should().ContainSingle(b => b.Id == "999" && b.Descricao == "Banco Antigo");
        (await Svc().LookupBancosAsync("Antigo")).Should().BeEmpty();
    }
}
