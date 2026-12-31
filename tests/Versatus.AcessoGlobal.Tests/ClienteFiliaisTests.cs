using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Organization;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.AcessoGlobal.Domain.Security;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Versatus.Framework.Validation;
using Versatus.SharedKernel.Enums;
using Xunit;
using static Versatus.AcessoGlobal.Domain.Services.ClienteListasRegras;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// spec docs/spec_entidade_cliente_parte3.md v1.0 — aba Filial do cliente: VAL-CF-01..04, OP-CF-01..03, CL3-D1..D4 e a
/// lista nula (não mexe).
/// </summary>
public class ClienteFiliaisTests : IDisposable
{
    private const int Empresa = 1;
    private const int Logada = 1;
    private const int Outra = 2;
    private const int SemAcesso = 3;
    private const int Usuario = 7;
    private const int Id = 500;

    private readonly SqliteConnection _connection;
    private readonly AcessoGlobalDbContext _context;
    private readonly Mock<IContextoExecucao> _ctx = new();

    public ClienteFiliaisTests()
    {
        _connection = new SqliteConnection("Filename=:memory:;Foreign Keys=True");
        _connection.Open();
        _context = new AcessoGlobalDbContext(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _context.Grupos.Add(new Grupo { IdGrupo = 1, Nome = "G" });
        _context.Empresas.Add(new Empresa { IdEmpresa = Empresa, IdGrupo = 1, Nome = "E1" });
        foreach (var f in new[] { Logada, Outra, SemAcesso })
        {
            _context.Filiais.Add(new Filial { IdFilial = f, IdEmpresa = Empresa, Ativo = true });
            _context.Entidades.Add(new Entidade { IdEntidade = f, Nome = $"Filial {f}" });
        }
        _context.Entidades.Add(new Entidade { IdEntidade = Id, Nome = "Cliente", IsCliente = true });
        _context.UsuariosFilial.Add(new UsuarioFilial { IdUsuario = Usuario, IdFilial = Logada, IdEmpresa = Empresa });
        _context.UsuariosFilial.Add(new UsuarioFilial { IdUsuario = Usuario, IdFilial = Outra, IdEmpresa = Empresa });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();

        _ctx.SetupGet(c => c.IdUsuario).Returns(Usuario);
        _ctx.SetupGet(c => c.IdEmpresa).Returns(Empresa);
        _ctx.SetupGet(c => c.IdFilial).Returns(Logada);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private EntidadeClienteService Svc()
    {
        var gerador = new Mock<IGeradorSequencial>();
        var proximo = 900;
        gerador.Setup(g => g.ProximoAsync(It.IsAny<string>(), It.IsAny<SequencialTipo>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => ++proximo);
        return new(_context, new Mock<IParametroRepository>().Object, new Mock<IProjetoConsulta>().Object, _ctx.Object, gerador.Object);
    }

    /// <summary>Cliente gravado com as filiais dadas (a logada e as outras), como a parte 1 deixa.</summary>
    private async Task ClienteCom(params int[] filiais)
    {
        (await Svc().SincronizarAsync(Id, true, new SalvarClienteDto())).Should().BeEmpty();
        _context.ChangeTracker.Clear();
        var atuais = await _context.ClientesFilial.Where(f => f.IdCliente == Id).ToListAsync();
        _context.ClientesFilial.RemoveRange(atuais.Where(a => !filiais.Contains(a.IdFilial)));
        foreach (var f in filiais.Where(f => atuais.All(a => a.IdFilial != f)))
            _context.ClientesFilial.Add(new ClienteFilial { IdCliente = Id, IdFilial = f, Ativo = true });
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
    }

    private async Task<List<ValidationError>> Gravar(params SalvarClienteFilialDto[] filiais)
    {
        var erros = await Svc().SincronizarAsync(Id, true, new SalvarClienteDto { Filiais = [.. filiais] });
        _context.ChangeTracker.Clear();
        return erros;
    }

    private static SalvarClienteFilialDto L(int? id, bool ativo = true) => new() { IdFilial = id, Ativo = ativo };

    private Task<List<ClienteFilial>> Gravadas() =>
        _context.ClientesFilial.AsNoTracking().Where(f => f.IdCliente == Id).OrderBy(f => f.IdFilial).ToListAsync();

    // ── Regras sem banco ──

    [Fact]
    public void VALCF01_MesmaFilialDuasVezes_Recusa() =>
        ValidarFiliais([L(Logada), L(Logada)]).Select(e => e.Mensagem).Should().Equal(MsgFilialRepetida);

    [Fact]
    public void VALCF04_FilialNaoInformada_Recusa() =>
        ValidarFiliais([L(null)]).Select(e => e.Mensagem).Should().Equal(MsgFilialObrigatoria);

    [Fact]
    public void VALCF01_FiliaisDiferentes_Aceita() => ValidarFiliais([L(Logada), L(Outra)]).Should().BeEmpty();

    // ── Gravação ──

    [Fact]
    public async Task OPCF01_IncluiOutraFilial_ComosPadroesDaParte1()
    {
        await ClienteCom(Logada);
        (await Gravar(L(Logada), L(Outra, ativo: false))).Should().BeEmpty();

        var nova = (await Gravadas()).Single(f => f.IdFilial == Outra);
        nova.Ativo.Should().BeFalse();
        nova.IdOrigem.Should().Be(Id);
        nova.IdProcessoOrigem.Should().Be((int)ProcessoOrigem.ClienteFilial);
        nova.IdUsuarioInclusao.Should().Be(Usuario);
        nova.SaldoFinanciado.Should().Be(0m);
        nova.IdRotaVenda.Should().BeNull();
    }

    [Fact]
    public async Task OPCF02_LinhaGravada_SoMudaOAtivo_EOsCamposDaParte1Continuam()
    {
        await ClienteCom(Logada, Outra);
        var dto = new SalvarClienteDto { IdRotaVenda = null, Filiais = [L(Logada, ativo: false), L(Outra)] };
        (await Svc().SincronizarAsync(Id, true, dto)).Should().BeEmpty();
        _context.ChangeTracker.Clear();

        var linhas = await Gravadas();
        linhas.Select(f => (f.IdFilial, f.Ativo)).Should().Equal((Logada, false), (Outra, true));
    }

    [Fact]
    public async Task OPCF03_TiraFilialComAcesso_Exclui()
    {
        await ClienteCom(Logada, Outra);
        (await Gravar(L(Logada))).Should().BeEmpty();
        (await Gravadas()).Select(f => f.IdFilial).Should().Equal(Logada);
    }

    [Fact]
    public async Task VALCF03_TiraFilialSemAcessoDoUsuario_Recusa()
    {
        await ClienteCom(Logada, SemAcesso);
        var erros = await Gravar(L(Logada));
        erros.Select(e => e.Mensagem).Should().Equal(string.Format(MsgFilialSemAcesso, Usuario, SemAcesso));
        (await Gravadas()).Select(f => f.IdFilial).Should().Equal(Logada, SemAcesso);
    }

    [Fact]
    public async Task CL3D1_TiraAFilialLogada_Recusa()
    {
        await ClienteCom(Logada, Outra);
        var erros = await Gravar(L(Outra));
        erros.Select(e => e.Mensagem).Should().Equal(MsgFilialLogada);
        (await Gravadas()).Select(f => f.IdFilial).Should().Equal(Logada, Outra);
    }

    [Fact]
    public async Task VALCF02_TrocarAFilialDeUmaLinhaGravada_ChegaComoExclusao_EPassaPelasRegras()
    {
        // A grade trava a filial de uma linha gravada; no servidor, trocar a filial é tirar a antiga e incluir a nova.
        await ClienteCom(Logada, SemAcesso);
        var erros = await Gravar(L(Logada), L(Outra));
        erros.Select(e => e.Mensagem).Should().Equal(string.Format(MsgFilialSemAcesso, Usuario, SemAcesso));
    }

    [Fact]
    public async Task VALCF04_FilialNaoCadastrada_Recusa()
    {
        await ClienteCom(Logada);
        (await Gravar(L(Logada), L(99))).Select(e => e.Mensagem).Should().Equal(MsgFilialNaoCadastrada);
        (await Gravadas()).Select(f => f.IdFilial).Should().Equal(Logada);
    }

    [Fact]
    public async Task VALCF01_Servidor_FilialRepetida_Recusa()
    {
        await ClienteCom(Logada);
        (await Gravar(L(Logada), L(Logada))).Select(e => e.Mensagem).Should().Equal(MsgFilialRepetida);
    }

    [Fact]
    public async Task ListaNula_NaoMexeNasFiliais()
    {
        await ClienteCom(Logada, SemAcesso);
        (await Svc().SincronizarAsync(Id, true, new SalvarClienteDto())).Should().BeEmpty();
        _context.ChangeTracker.Clear();
        (await Gravadas()).Select(f => f.IdFilial).Should().Equal(Logada, SemAcesso);
    }

    [Fact]
    public async Task CL3D4_ClienteNovo_IgnoraAGrade_EAParte1CriaAFilialLogada()
    {
        var erros = await Svc().SincronizarAsync(Id, true, new SalvarClienteDto { Filiais = [L(Outra)] });
        _context.ChangeTracker.Clear();
        erros.Should().BeEmpty();
        (await Gravadas()).Select(f => f.IdFilial).Should().Equal(Logada);
    }

    [Fact]
    public async Task ClienteSemNenhumaFilial_GradeComALogada_NaoDuplica()
    {
        await ClienteCom();   // cliente gravado sem filial (falha antiga): a parte 1 cria a logada
        (await Gravar(L(Logada, ativo: false))).Should().BeEmpty();
        (await Gravadas()).Select(f => (f.IdFilial, f.Ativo)).Should().Equal((Logada, false));
    }

    // ── Leitura ──

    [Fact]
    public async Task Leitura_TrazAsFiliaisComNome_ALogada_EAsFiliaisDoUsuario()
    {
        await ClienteCom(Logada, SemAcesso);
        var dados = await Svc().ObterAsync(Id);

        dados.Filiais.Should().BeEquivalentTo(new[]
        {
            new SalvarClienteFilialDto { IdFilial = Logada, Ativo = true, NomeFilial = "Filial 1", Gravada = true, Logada = true },
            new SalvarClienteFilialDto { IdFilial = SemAcesso, Ativo = true, NomeFilial = "Filial 3", Gravada = true, Logada = false },
        }, o => o.WithStrictOrdering());
        dados.FiliaisUsuario.Should().Equal(Logada, Outra);
        dados.IdUsuarioLogado.Should().Be(Usuario);
    }

    [Fact]
    public async Task Leitura_ClienteNovo_SemFiliais()
    {
        var dados = await Svc().ObterAsync(Id);
        dados.Filiais.Should().BeEmpty();
        dados.FiliaisUsuario.Should().Equal(Logada, Outra);
    }

    [Fact]
    public async Task Lookup_SoAsFiliaisAtivasComEntidadeAtiva()
    {
        var f = await _context.Filiais.SingleAsync(x => x.IdFilial == SemAcesso);
        f.Ativo = false;
        var e = await _context.Entidades.SingleAsync(x => x.IdEntidade == Outra);
        e.Ativo = false;
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var lista = await new OrganizacaoService(_context).ListarFiliaisLookupAsync();
        lista.Should().Equal(new FilialLookupDto(Logada, Empresa, "Filial 1"));
    }
}
