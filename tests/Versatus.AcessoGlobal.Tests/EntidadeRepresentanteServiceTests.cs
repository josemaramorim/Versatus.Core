using System;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.AcessoGlobal.Domain.Classification;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Security;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Xunit;
using static Versatus.AcessoGlobal.Domain.Services.EntidadeRepresentanteService;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>spec docs/spec_entidade_representante.md v1.0 — VAL-RP-01, OP-RP-01..03, RP-D2, RP-D3, RP-D4.</summary>
public class EntidadeRepresentanteServiceTests : IDisposable
{
    private const int Usuario = 7;
    private const int Id = 500;
    private const int Outro = 501;
    private const int Sintetico = 33;
    private const int Analitico = 34;
    private static readonly DateTime Agora1 = new(2026, 12, 31, 9, 15, 0);

    private readonly SqliteConnection _connection;
    private readonly AcessoGlobalDbContext _context;
    private readonly Mock<IContextoExecucao> _ctx = new();
    private DateTime _agora = Agora1;

    private sealed class Relogio : EntidadeRepresentanteService
    {
        private readonly Func<DateTime> _agora;
        public Relogio(AcessoGlobalDbContext c, IContextoExecucao x, Func<DateTime> agora) : base(c, x) { _agora = agora; }
        protected override DateTime Agora() => _agora();
    }

    public EntidadeRepresentanteServiceTests()
    {
        _connection = new SqliteConnection("Filename=:memory:;Foreign Keys=True");
        _connection.Open();
        _context = new AcessoGlobalDbContext(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _context.Entidades.Add(new Entidade { IdEntidade = Id, Nome = "Fulano Repr", IsRepresentante = true });
        _context.Entidades.Add(new Entidade { IdEntidade = Outro, Nome = "Ciclano Repr", IsRepresentante = true });
        _context.Usuarios.Add(new Usuario { IdUsuario = Usuario, Login = "u7", Nome = "Beltrano" });
        _context.Categorias.Add(new Categoria { IdCategoria = 1, Descricao = "Grupo", IdSinteticoAnalitico = Sintetico });
        _context.Categorias.Add(new Categoria { IdCategoria = 2, Descricao = "Folha", IdSinteticoAnalitico = Analitico, IdCategoriaPai = 1 });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();
        _ctx.SetupGet(c => c.IdUsuario).Returns(Usuario);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private EntidadeRepresentanteService Svc() => new Relogio(_context, _ctx.Object, () => _agora);

    private async Task<System.Collections.Generic.List<Versatus.Framework.Validation.ValidationError>> Sync(bool marcado,
        SalvarRepresentanteDto? dto, int id = Id)
    {
        var r = await Svc().SincronizarAsync(id, marcado, dto);
        _context.ChangeTracker.Clear();
        return r;
    }

    private Task<Representante?> Gravado(int id = Id) =>
        _context.Representantes.AsNoTracking().FirstOrDefaultAsync(r => r.IdRepresentante == id);

    [Fact]
    public async Task OPRP01_Inclusao_SemBloco_GravaComOsPadroes()
    {
        (await Sync(true, null)).Should().BeEmpty();
        var r = await Gravado();
        r.Should().NotBeNull();
        r!.Ativo.Should().BeTrue();
        r.IdCategoria.Should().BeNull();
        r.IdUsuarioInclusao.Should().Be(Usuario);
        r.DataInclusao.Should().Be(Agora1.Date);
        r.HoraInclusao.Should().Be(Agora1);
        r.IdUsuarioAlteracao.Should().BeNull();
    }

    [Fact]
    public async Task OPRP01_Inclusao_ComCategoriaEInativo()
    {
        (await Sync(true, new SalvarRepresentanteDto { IdCategoria = 2, Ativo = false })).Should().BeEmpty();
        var r = await Gravado();
        r!.IdCategoria.Should().Be(2);
        r.Ativo.Should().BeFalse();
    }

    [Fact]
    public async Task OPRP02_Alteracao_GravaCamposEAuditoria()
    {
        await Sync(true, null);
        _agora = Agora1.AddHours(2);
        (await Sync(true, new SalvarRepresentanteDto { IdCategoria = 2, Ativo = false })).Should().BeEmpty();
        var r = await Gravado();
        r!.IdCategoria.Should().Be(2);
        r.Ativo.Should().BeFalse();
        r.IdUsuarioAlteracao.Should().Be(Usuario);
        r.DataAlteracao.Should().Be(Agora1.Date);
        r.HoraAlteracao.Should().Be(Agora1.AddHours(2));
        r.HoraInclusao.Should().Be(Agora1);
    }

    [Fact]
    public async Task RPD2_BlocoAusente_NaoMexeNoGravado()
    {
        await Sync(true, new SalvarRepresentanteDto { IdCategoria = 2, Ativo = false });
        (await Sync(true, null)).Should().BeEmpty();
        var r = await Gravado();
        r!.IdCategoria.Should().Be(2);
        r.Ativo.Should().BeFalse();
        r.IdUsuarioAlteracao.Should().BeNull();
    }

    [Fact]
    public async Task VALRP01_CategoriaSintetica_Recusa()
    {
        var erros = await Sync(true, new SalvarRepresentanteDto { IdCategoria = 1 });
        erros.Select(e => e.Mensagem).Should().ContainSingle().Which.Should().Be(MsgCategoriaSintetica);
        (await Gravado()).Should().BeNull();
    }

    [Fact]
    public async Task VALRP01_CategoriaInexistente_Recusa()
    {
        var erros = await Sync(true, new SalvarRepresentanteDto { IdCategoria = 99 });
        erros.Select(e => e.Mensagem).Should().ContainSingle().Which.Should().Be(CadastroRegras.MsgNaoCadastrado("Categoria"));
    }

    [Fact]
    public async Task OPRP03_Desmarcar_Exclui()
    {
        await Sync(true, null);
        (await Sync(false, null)).Should().BeEmpty();
        (await Gravado()).Should().BeNull();
    }

    [Fact]
    public async Task OPRP03_DesmarcarSemRepresentante_NaoFazNada() =>
        (await Sync(false, null)).Should().BeEmpty();

    [Fact]
    public async Task RPD3_DesmarcarComFornecedor_RecusaComMensagem()
    {
        await Sync(true, null);
        _context.Entidades.Add(new Entidade { IdEntidade = 600, Nome = "Forn", IsFornecedor = true });
        _context.Fornecedores.Add(new Fornecedor { IdFornecedor = 600 });
        _context.FornecedoresRepresentante.Add(new FornecedorRepresentante { IdFornecedor = 600, IdRepresentante = Id });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();

        var erros = await Sync(false, null);
        erros.Select(e => e.Mensagem).Should().ContainSingle().Which.Should().Be(MsgVinculadoFornecedor);
        (await Gravado()).Should().NotBeNull();
        (await Svc().MotivoNaoExcluirAsync(Id)).Should().Be(MsgVinculadoFornecedor);
        (await Svc().MotivoNaoExcluirAsync(Outro)).Should().BeNull();
    }

    [Fact]
    public async Task RPD4_Obter_SemRepresentante_TrazPadroes()
    {
        var d = await Svc().ObterAsync(Id);
        d.Existe.Should().BeFalse();
        d.Ativo.Should().BeTrue();
    }

    [Fact]
    public async Task RPD4_Obter_TrazNomeDoUsuario()
    {
        await Sync(true, new SalvarRepresentanteDto { IdCategoria = 2 });
        var d = await Svc().ObterAsync(Id);
        d.Existe.Should().BeTrue();
        d.IdCategoria.Should().Be(2);
        d.UsuarioInclusao.Should().Be("7 - Beltrano");
        d.UsuarioAlteracao.Should().BeNull();
    }

    [Fact]
    public async Task RPD4_Lookup_PorNome_SoAtivos_ECodigoExatoAchaInativo()
    {
        await Sync(true, null);
        await Sync(true, new SalvarRepresentanteDto { Ativo = false }, Outro);

        var todos = await Svc().LookupAsync("Repr");
        todos.Select(x => x.Id).Should().Equal(Id.ToString());
        (await Svc().LookupAsync(Outro.ToString())).Select(x => x.Descricao).Should().Equal("Ciclano Repr");
    }

    [Fact]
    public async Task Excluir_TiraALinha()
    {
        await Sync(true, null);
        await Svc().ExcluirAsync(Id);
        (await Gravado()).Should().BeNull();
    }
}
