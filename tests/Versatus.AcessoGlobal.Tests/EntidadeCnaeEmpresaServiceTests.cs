using System;
using System.Collections.Generic;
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
using static Versatus.AcessoGlobal.Domain.Services.EntidadeCnaeEmpresaService;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// spec docs/spec_entidade_cnaes_empresas.md v1.0 — VAL-CN-01..03, OP-CN-03/04, VAL-EE-01..06, OP-EE-01/02 e o PAR-18
/// (DisponibilizaEntidadeEmpresa) nos dois valores (Regra 21).
/// </summary>
public class EntidadeCnaeEmpresaServiceTests : IDisposable
{
    private const int Usuario = 7;
    private const int EmpresaLogada = 1;

    private readonly SqliteConnection _connection;
    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly Mock<IParametroRepository> _par = new();
    private readonly Mock<IEntidadeEmpresaAcesso> _acesso = new();
    private readonly Mock<IContextoExecucao> _ctx = new();
    private readonly Mock<IGeradorSequencial> _sequencial = new();

    public EntidadeCnaeEmpresaServiceTests()
    {
        _connection = new SqliteConnection("Filename=:memory:;Foreign Keys=True");
        _connection.Open();
        _context = new AcessoGlobalDbContext(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _read = new AcessoGlobalReadDbContext(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>().UseSqlite(_connection).Options);

        _context.Cnaes.Add(new Cnae { IdCnae = 10, Classificacao = "0111-3/01", Descricao = "Cultivo de arroz" });
        _context.Cnaes.Add(new Cnae { IdCnae = 20, Classificacao = "4711-3/02", Descricao = "Comércio varejista" });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();

        _ctx.SetupGet(c => c.IdUsuario).Returns(Usuario);
        _ctx.SetupGet(c => c.IdEmpresa).Returns(EmpresaLogada);
        var seq = 900;
        _sequencial.Setup(s => s.ProximoAsync("EntidadeJuridicaCnae", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(() => ++seq);

        // Grupo 1: empresas 1, 2 e 3; grupo 2: empresa 9. O usuário tem acesso a 1, 2 e 9.
        _acesso.Setup(a => a.GrupoDaEmpresaAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) => id == 9 ? 2 : 1);
        _acesso.Setup(a => a.UsuarioTemEmpresaAsync(Usuario, It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int _, int id, CancellationToken _) => id is 1 or 2 or 9);
        _acesso.Setup(a => a.OutrasEmpresasDoGrupoAsync(1, Usuario, EmpresaLogada, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { 2 });
    }

    public void Dispose()
    {
        _read.Dispose();
        _context.Dispose();
        _connection.Dispose();
    }

    private EntidadeCnaeEmpresaService Svc() => new(_read, _par.Object, _acesso.Object, _ctx.Object);

    private void Disponibiliza(string? valor) =>
        _par.Setup(p => p.GetParametroValorAsync(ParDisponibilizaEntidadeEmpresa, It.IsAny<CancellationToken>())).ReturnsAsync(valor);

    private static EntidadeJuridicaCnae Cnae(int id, bool principal = false) => new() { IdCnae = id, CnaePrincipal = principal };

    private static EntidadeEmpresa Gravada(int idEmpresa, bool ativo = true) => new()
    {
        IdEmpresa = idEmpresa, IdEntidade = 5, Ativo = ativo,
        IdUsuarioInclusao = 3, DataInclusao = new DateTime(2020, 1, 2), HoraInclusao = new DateTime(2020, 1, 2, 8, 0, 0),
    };

    // ── CNAEs ────────────────────────────────────────────────────────────────

    [Fact]
    public void ListaVazia_NaoExigePrincipal()
    {
        Assert.Empty(ValidarCnaes([]));
    }

    [Fact]
    public void VAL_CN_01_CnaeRepetido()
    {
        var erros = ValidarCnaes([Cnae(10, true), Cnae(10)]);
        Assert.Contains(erros, e => e.Mensagem == MsgCnaeRepetido);
    }

    [Fact]
    public void VAL_CN_02_SemPrincipal()
    {
        var erros = ValidarCnaes([Cnae(10), Cnae(20)]);
        Assert.Equal(MsgCnaeSemPrincipal, Assert.Single(erros).Mensagem);
    }

    [Fact]
    public void VAL_CN_03_VariosPrincipais()
    {
        var erros = ValidarCnaes([Cnae(10, true), Cnae(20, true)]);
        Assert.Equal(MsgCnaeVariosPrincipais, Assert.Single(erros).Mensagem);
    }

    [Fact]
    public void UmPrincipal_Aceita()
    {
        Assert.Empty(ValidarCnaes([Cnae(10, true), Cnae(20)]));
    }

    [Fact]
    public async Task CnaeNaoCadastrado_Recusa()
    {
        var erros = await Svc().ValidarCnaesAsync([Cnae(99, true)]);
        Assert.Equal(CadastroRegras.MsgNaoCadastrado("CNAE"), Assert.Single(erros).Mensagem);
    }

    [Fact]
    public void OP_CN_03_PrincipalVaiParaAJuridica()
    {
        Assert.Equal(20, CnaePrincipal([Cnae(10), Cnae(20, true)]));
        Assert.Null(CnaePrincipal([]));
    }

    private EntidadeService Entidades()
    {
        var sp = new ServiceCollection().AddSingleton(Svc()).BuildServiceProvider();
        return new EntidadeService(new Mock<IEntidadeRepository>().Object, _par.Object, _sequencial.Object, _ctx.Object,
            NullLogger<EntidadeService>.Instance, _context, sp);
    }

    [Fact]
    public async Task OP_CN_04_NovoAlteradoExcluido()
    {
        var gravados = new[]
        {
            new EntidadeJuridicaCnae { IdEntidadeJuridicaCnae = 1, IdEntidade = 5, IdCnae = 10, CnaePrincipal = true },
            new EntidadeJuridicaCnae { IdEntidadeJuridicaCnae = 2, IdEntidade = 5, IdCnae = 20 },
        };
        var r = await Entidades().PrepararCnaesAsync(5,
            [new SalvarEntidadeCnaeDto { IdEntidadeJuridicaCnae = 1, IdCnae = 10, CnaePrincipal = false },
             new SalvarEntidadeCnaeDto { IdEntidadeJuridicaCnae = 77, IdCnae = 20, CnaePrincipal = true }],
            gravados, default);

        Assert.Empty(r.Erros);
        Assert.Equal(1, r.Lista[0].IdEntidadeJuridicaCnae);   // alterado
        Assert.Equal(901, r.Lista[1].IdEntidadeJuridicaCnae); // id 77 não é desta entidade: novo, pelo sequencial
        Assert.Equal(new[] { 2 }, r.Excluir);
    }

    [Fact]
    public async Task ListaDeCnaesInvalida_NaoGastaSequencial()
    {
        var r = await Entidades().PrepararCnaesAsync(5, [new SalvarEntidadeCnaeDto { IdCnae = 10 }], [], default);
        Assert.Equal(MsgCnaeSemPrincipal, Assert.Single(r.Erros).Mensagem);
        _sequencial.Verify(s => s.ProximoAsync(It.IsAny<string>(), It.IsAny<SequencialTipo>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── Empresas: inclusão (OP-EE-01, PAR-18) ────────────────────────────────

    [Theory]
    [InlineData("False")]
    [InlineData(null)]
    public async Task OP_EE_01_Par18Desligado_SoAEmpresaLogada(string? valor)
    {
        Disponibiliza(valor);
        var lista = await Svc().EmpresasDaInclusaoAsync(5);
        var e = Assert.Single(lista);
        Assert.Equal(EmpresaLogada, e.IdEmpresa);
        Assert.True(e.Ativo);
        Assert.Equal(Usuario, e.IdUsuarioInclusao);
        Assert.NotNull(e.DataInclusao);
        Assert.NotNull(e.HoraInclusao);
        Assert.Null(e.IdUsuarioAlteracao);
    }

    [Theory]
    [InlineData("True")]
    [InlineData("1")]
    public async Task OP_EE_01_Par18Ligado_TambemAsOutrasDoGrupoComAcesso(string valor)
    {
        Disponibiliza(valor);
        var lista = await Svc().EmpresasDaInclusaoAsync(5);
        Assert.Equal(new[] { EmpresaLogada, 2 }, lista.Select(e => e.IdEmpresa));
        Assert.All(lista, e => Assert.Equal(5, e.IdEntidade));
    }

    // ── Empresas: alteração ──────────────────────────────────────────────────

    [Fact]
    public async Task SemLista_AsGravadasFicam_EALogadaRecebeAAlteracao()
    {
        Disponibiliza("False");
        var r = await Svc().EmpresasDaAlteracaoAsync(5, null, [Gravada(1), Gravada(2)]);
        Assert.Empty(r.Erros);
        Assert.Empty(r.Excluir);
        var logada = r.Lista.Single(e => e.IdEmpresa == 1);
        Assert.Equal(Usuario, logada.IdUsuarioAlteracao); // OP-EE-02
        Assert.NotNull(logada.HoraAlteracao);
        Assert.Equal(3, logada.IdUsuarioInclusao);         // a inclusão gravada fica
        Assert.Null(r.Lista.Single(e => e.IdEmpresa == 2).IdUsuarioAlteracao);
    }

    [Fact]
    public async Task UI_EE_02_Par18Ligado_ListaDoDtoEIgnorada()
    {
        Disponibiliza("True");
        var r = await Svc().EmpresasDaAlteracaoAsync(5, [new SalvarEntidadeEmpresaDto { IdEmpresa = 2 }], [Gravada(1)]);
        Assert.Empty(r.Erros);
        Assert.Equal(new[] { 1 }, r.Lista.Select(e => e.IdEmpresa));
        Assert.Empty(r.Excluir);
    }

    [Fact]
    public async Task Par18Desligado_IncluiAlteraAtivoEExclui()
    {
        Disponibiliza("False");
        var r = await Svc().EmpresasDaAlteracaoAsync(5,
            [new SalvarEntidadeEmpresaDto { IdEmpresa = 1, Ativo = false }, new SalvarEntidadeEmpresaDto { IdEmpresa = 2 }],
            [Gravada(1), Gravada(9)]);
        Assert.Empty(r.Erros);
        Assert.False(r.Lista.Single(e => e.IdEmpresa == 1).Ativo);
        var nova = r.Lista.Single(e => e.IdEmpresa == 2);
        Assert.Equal(Usuario, nova.IdUsuarioInclusao);
        Assert.Equal(new[] { 9 }, r.Excluir);
    }

    [Fact]
    public async Task VAL_EE_01_SemNenhumaEmpresa()
    {
        Disponibiliza("False");
        var r = await Svc().EmpresasDaAlteracaoAsync(5, [], [Gravada(1)]);
        Assert.Equal(MsgSemEmpresa, Assert.Single(r.Erros).Mensagem);

        var semGravadas = await Svc().EmpresasDaAlteracaoAsync(5, null, []); // entidade incluída sem vínculo
        Assert.Equal(MsgSemEmpresa, Assert.Single(semGravadas.Erros).Mensagem);
    }

    [Fact]
    public async Task VAL_EE_02_EmpresaDeOutroGrupo()
    {
        Disponibiliza("False");
        var r = await Svc().EmpresasDaAlteracaoAsync(5, [new() { IdEmpresa = 1 }, new() { IdEmpresa = 9 }], [Gravada(1)]);
        Assert.Equal(MsgEmpresaOutroGrupo, Assert.Single(r.Erros).Mensagem);
    }

    [Fact]
    public async Task VAL_EE_03_EmpresaSemAcesso()
    {
        Disponibiliza("False");
        var r = await Svc().EmpresasDaAlteracaoAsync(5, [new() { IdEmpresa = 1 }, new() { IdEmpresa = 3 }], [Gravada(1)]);
        Assert.Equal(MsgEmpresaSemAcesso, Assert.Single(r.Erros).Mensagem);
    }

    [Fact]
    public async Task VAL_EE_04_EmpresaRepetida_ConfereTodosOsItens()
    {
        Disponibiliza("False");
        // ED-D3: o legado só comparava com o primeiro item; a repetida aqui é a segunda e a terceira.
        var r = await Svc().EmpresasDaAlteracaoAsync(5, [new() { IdEmpresa = 1 }, new() { IdEmpresa = 2 }, new() { IdEmpresa = 2 }], [Gravada(1)]);
        Assert.Equal(MsgEmpresaRepetida, Assert.Single(r.Erros).Mensagem);
    }

    [Fact]
    public async Task LinhaSemEmpresa_Recusa()
    {
        Disponibiliza("False");
        var r = await Svc().EmpresasDaAlteracaoAsync(5, [new() { IdEmpresa = 1 }, new() { IdEmpresa = null }], [Gravada(1)]);
        Assert.Equal(MsgEmpresaNaoInformada, Assert.Single(r.Erros).Mensagem);
    }

    [Fact]
    public async Task VAL_EE_06_ExcluirEmpresaSemPermissao()
    {
        Disponibiliza("False");
        var r = await Svc().EmpresasDaAlteracaoAsync(5, [new() { IdEmpresa = 1 }], [Gravada(1), Gravada(3)]);
        Assert.Equal(string.Format(MsgExcluirEmpresa, Usuario, 3), Assert.Single(r.Erros).Mensagem);
    }

    [Fact]
    public async Task VAL_EE_06_ExcluirEmpresaComPermissao()
    {
        Disponibiliza("False");
        var r = await Svc().EmpresasDaAlteracaoAsync(5, [new() { IdEmpresa = 1 }], [Gravada(1), Gravada(2)]);
        Assert.Empty(r.Erros);
        Assert.Equal(new[] { 2 }, r.Excluir);
    }
}
