using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.AcessoGlobal.Domain.Classification;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Finance;
using Versatus.AcessoGlobal.Domain.Organization;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.AcessoGlobal.Domain.Security;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Validation;
using Xunit;
using static Versatus.AcessoGlobal.Domain.Services.EntidadePapeisSimplesService;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// spec docs/spec_entidade_intermediador_agencia.md v1.0 — VAL-IC-01/02, OP-IC-01..03, VAL-AG-01, OP-AG-01..03,
/// IA-D2..D5.
/// </summary>
public class EntidadeIntermediadorAgenciaTests : IDisposable
{
    private const int Usuario = 7;
    private const int Id = 700;
    private const int Logada = 11;
    private const int Outra = 12;
    private static readonly DateTime Agora1 = new(2027, 1, 2, 9, 15, 0);
    private static readonly DateTime Agora2 = new(2027, 1, 3, 10, 30, 0);

    private readonly SqliteConnection _connection;
    private readonly AcessoGlobalDbContext _context;
    private readonly Mock<IContextoExecucao> _ctx = new();
    private DateTime _agora = Agora1;

    private sealed class Relogio : EntidadePapeisSimplesService
    {
        private readonly Func<DateTime> _agora;
        public Relogio(AcessoGlobalDbContext c, IContextoExecucao x, Func<DateTime> agora) : base(c, x, new Mock<IParametroRepository>().Object) { _agora = agora; }
        protected override DateTime Agora() => _agora();
    }

    public EntidadeIntermediadorAgenciaTests()
    {
        _connection = new SqliteConnection("Filename=:memory:;Foreign Keys=True");
        _connection.Open();
        _context = new AcessoGlobalDbContext(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _context.Grupos.Add(new Grupo { IdGrupo = 1, Nome = "G" });
        _context.Empresas.Add(new Empresa { IdEmpresa = 1, IdGrupo = 1, Nome = "E" });
        foreach (var f in new[] { Logada, Outra })
        {
            _context.Entidades.Add(new Entidade { IdEntidade = f, Nome = $"Filial {f}" });
            _context.Filiais.Add(new Filial { IdFilial = f, IdEmpresa = 1, Ativo = true });
        }
        _context.Entidades.Add(new Entidade { IdEntidade = Id, Nome = "Banco X Agência Centro", Ativo = true, TipoPessoa = EntidadeTipoPessoa.Juridica });
        _context.Usuarios.Add(new Usuario { IdUsuario = Usuario, Login = "u7", Nome = "Beltrano" });
        _context.Categorias.Add(new Categoria { IdCategoria = 1, Descricao = "Grupo", IdSinteticoAnalitico = 33 });
        _context.Categorias.Add(new Categoria { IdCategoria = 2, Descricao = "Folha", IdSinteticoAnalitico = 34, IdCategoriaPai = 1 });
        _context.Bancos.Add(new Banco { IdBanco = 341, Descricao = "Itaú Unibanco S.A.", Ativo = true });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();
        _ctx.SetupGet(c => c.IdUsuario).Returns(Usuario);
        _ctx.SetupGet(c => c.IdFilial).Returns(Logada);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private EntidadePapeisSimplesService Svc() => new Relogio(_context, _ctx.Object, () => _agora);

    private async Task<List<ValidationError>> Limpo(Task<List<ValidationError>> t)
    {
        var r = await t;
        _context.ChangeTracker.Clear();
        return r;
    }

    private static SalvarAgenciaDto Agencia(string? digito = "5") =>
        new() { IdBanco = 341, Numero = "1234", Digito = digito, Descricao = "Centro" };

    // ── Intermediador comercial ──

    [Fact]
    public async Task OPIC01_02_SemBloco_GravaOPapel_EALinhaDaFilialLogadaDesmarcada()
    {
        (await Limpo(Svc().SincronizarIntermediadorAsync(Id, true, null))).Should().BeEmpty();
        var p = await _context.Intermediadores.AsNoTracking().SingleAsync();
        p.Ativo.Should().BeTrue();
        p.IdUsuarioInclusao.Should().Be(Usuario);
        p.HoraInclusao.Should().Be(Agora1);
        var f = await _context.IntermediadoresFilial.AsNoTracking().SingleAsync();
        f.IdFilial.Should().Be(Logada);
        f.Ativo.Should().BeFalse();
        f.IdentificacaoIntermediador.Should().BeNull();
    }

    [Fact]
    public async Task OPIC02_AtivoNaFilial_GravaAIdentificacao_CortadaEm60()
    {
        var dto = new SalvarIntermediadorDto { IdCategoria = 2, AtivoFilial = true, IdentificacaoIntermediador = new string('X', 70) };
        (await Limpo(Svc().SincronizarIntermediadorAsync(Id, true, dto))).Should().BeEmpty();
        (await _context.Intermediadores.AsNoTracking().SingleAsync()).IdCategoria.Should().Be(2);
        var f = await _context.IntermediadoresFilial.AsNoTracking().SingleAsync();
        f.Ativo.Should().BeTrue();
        f.IdentificacaoIntermediador.Should().HaveLength(TamanhoIdentificacao);
    }

    [Theory]
    [InlineData(null, MsgIdentificacaoObrigatoria)]
    [InlineData(" ", MsgIdentificacaoObrigatoria)]
    [InlineData("A", MsgIdentificacaoMinimo)]
    public async Task VALIC02_AtivoNaFilial_IdentificacaoVaziaOuCurta_Recusa(string? identificacao, string msg)
    {
        var erros = await Limpo(Svc().SincronizarIntermediadorAsync(Id, true,
            new SalvarIntermediadorDto { AtivoFilial = true, IdentificacaoIntermediador = identificacao }));
        erros.Should().ContainSingle().Which.Mensagem.Should().Be(msg);
        (await _context.Intermediadores.AnyAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task VALIC02_DesmarcarAtivoNaFilial_LimpaAIdentificacao_EAlteraComAuditoria()
    {
        await Limpo(Svc().SincronizarIntermediadorAsync(Id, true, new SalvarIntermediadorDto { AtivoFilial = true, IdentificacaoIntermediador = "LOJA01" }));
        _agora = Agora2;
        (await Limpo(Svc().SincronizarIntermediadorAsync(Id, true,
            new SalvarIntermediadorDto { AtivoFilial = false, IdentificacaoIntermediador = "LOJA01", Ativo = false }))).Should().BeEmpty();
        var f = await _context.IntermediadoresFilial.AsNoTracking().SingleAsync();
        f.Ativo.Should().BeFalse();
        f.IdentificacaoIntermediador.Should().BeNull();
        var p = await _context.Intermediadores.AsNoTracking().SingleAsync();
        p.Ativo.Should().BeFalse();
        p.HoraAlteracao.Should().Be(Agora2);
    }

    [Fact]
    public async Task VALIC01_CategoriaSintetica_Recusa()
    {
        var erros = await Limpo(Svc().SincronizarIntermediadorAsync(Id, true, new SalvarIntermediadorDto { IdCategoria = 1 }));
        erros.Should().ContainSingle().Which.Mensagem.Should().Be(MsgCategoriaSintetica);
    }

    [Fact]
    public async Task IAD2_BlocoAusente_NaoMexeNoGravado()
    {
        await Limpo(Svc().SincronizarIntermediadorAsync(Id, true, new SalvarIntermediadorDto { IdCategoria = 2, AtivoFilial = true, IdentificacaoIntermediador = "LJ" }));
        await Limpo(Svc().SincronizarIntermediadorAsync(Id, true, null));
        var f = await _context.IntermediadoresFilial.AsNoTracking().SingleAsync();
        f.IdentificacaoIntermediador.Should().Be("LJ");
        (await _context.Intermediadores.AsNoTracking().SingleAsync()).IdUsuarioAlteracao.Should().BeNull();
    }

    [Fact]
    public async Task OPIC03_Desmarcar_TiraAsLinhasDeTodasAsFiliais_EOPapel()
    {
        await Limpo(Svc().SincronizarIntermediadorAsync(Id, true, null));
        _context.IntermediadoresFilial.Add(new IntermediadorComercialFilial { IdIntermediadorComercial = Id, IdFilial = Outra, Ativo = true, IdentificacaoIntermediador = "OU" });
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        (await Limpo(Svc().SincronizarIntermediadorAsync(Id, false, null))).Should().BeEmpty();
        (await _context.IntermediadoresFilial.AnyAsync()).Should().BeFalse();
        (await _context.Intermediadores.AnyAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task Obter_Intermediador_TrazALinhaDaFilialLogada()
    {
        (await Svc().ObterIntermediadorAsync(Id)).Existe.Should().BeFalse();
        await Limpo(Svc().SincronizarIntermediadorAsync(Id, true, new SalvarIntermediadorDto { AtivoFilial = true, IdentificacaoIntermediador = "LJ" }));
        var d = await Svc().ObterIntermediadorAsync(Id);
        d.Existe.Should().BeTrue();
        d.AtivoFilial.Should().BeTrue();
        d.IdentificacaoIntermediador.Should().Be("LJ");
        d.UsuarioInclusao.Should().Be("7 - Beltrano");
    }

    // ── Agência ──

    [Fact]
    public async Task OPAG01_Inclusao_GravaOsCampos_CortadosNoTamanho()
    {
        var dto = new SalvarAgenciaDto { IdBanco = 341, Numero = "123456", Digito = "X9", Descricao = new string('N', 120), Ativo = false };
        (await Limpo(Svc().SincronizarAgenciaAsync(Id, true, dto))).Should().BeEmpty();
        var a = await _context.Agencias.AsNoTracking().SingleAsync();
        a.IdBanco.Should().Be(341);
        a.Numero.Should().Be("1234");
        a.Digito.Should().Be("X");
        a.Descricao.Should().HaveLength(TamanhoNomeAgencia);
        a.Ativo.Should().BeFalse();
        a.IdUsuarioInclusao.Should().Be(Usuario);
    }

    [Fact]
    public async Task VALAG01_Obrigatorios_ECadaMensagem()
    {
        var erros = await Limpo(Svc().SincronizarAgenciaAsync(Id, true, new SalvarAgenciaDto()));
        erros.Select(e => e.Mensagem).Should().BeEquivalentTo(new[] { MsgBanco, MsgNumeroAgencia, MsgNomeAgencia });
        (await Limpo(Svc().SincronizarAgenciaAsync(Id, true, null))).Should().HaveCount(3);
        var semBanco = await Limpo(Svc().SincronizarAgenciaAsync(Id, true, Agencia() with { IdBanco = 999 }));
        semBanco.Should().ContainSingle().Which.Mensagem.Should().Be(CadastroRegras.MsgNaoCadastrado("Banco"));
        (await _context.Agencias.AnyAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task OPAG01_Alteracao_ComAuditoria_EBlocoAusenteNaoMexe()
    {
        await Limpo(Svc().SincronizarAgenciaAsync(Id, true, Agencia()));
        _agora = Agora2;
        await Limpo(Svc().SincronizarAgenciaAsync(Id, true, Agencia() with { Descricao = "Nova" }));
        await Limpo(Svc().SincronizarAgenciaAsync(Id, true, null));
        var a = await _context.Agencias.AsNoTracking().SingleAsync();
        a.Descricao.Should().Be("Nova");
        a.HoraAlteracao.Should().Be(Agora2);
    }

    [Fact]
    public async Task OPAG02_AvisoDoDigito_SoComAgenciaAtivaDeEntidadeAtivaSemDigito()
    {
        (await Svc().AvisoAgenciaAsync(Id)).Should().BeNull(); // sem agência
        await Limpo(Svc().SincronizarAgenciaAsync(Id, true, Agencia(digito: null)));
        (await Svc().AvisoAgenciaAsync(Id)).Should().Be(AvisoDigitoAgencia);
        await Limpo(Svc().SincronizarAgenciaAsync(Id, true, Agencia(digito: null) with { Ativo = false }));
        (await Svc().AvisoAgenciaAsync(Id)).Should().BeNull();
        await Limpo(Svc().SincronizarAgenciaAsync(Id, true, Agencia()));
        (await Svc().AvisoAgenciaAsync(Id)).Should().BeNull();
        await Limpo(Svc().SincronizarAgenciaAsync(Id, true, Agencia(digito: null)));
        var e = await _context.Entidades.SingleAsync(x => x.IdEntidade == Id);
        e.Ativo = false;
        await _context.SaveChangesAsync();
        (await Svc().AvisoAgenciaAsync(Id)).Should().BeNull();
    }

    [Fact]
    public async Task OPAG03_Desmarcar_Exclui()
    {
        await Limpo(Svc().SincronizarAgenciaAsync(Id, true, Agencia()));
        (await Limpo(Svc().SincronizarAgenciaAsync(Id, false, null))).Should().BeEmpty();
        (await _context.Agencias.AnyAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task IAD5_Desmarcar_AgenciaEmContaBancaria_Recusa()
    {
        await Limpo(Svc().SincronizarAgenciaAsync(Id, true, Agencia()));
        _context.ContasBancariasAgencia.Add(new ContaBancariaAgencia { IdCaixaBanco = 5, IdFilial = Logada, IdAgencia = Id });
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        var erros = await Limpo(Svc().SincronizarAgenciaAsync(Id, false, null));
        erros.Should().ContainSingle().Which.Mensagem.Should().Be(MsgAgenciaVinculadaConta);
        (await Svc().MotivoNaoExcluirAsync(Id)).Should().Be(MsgAgenciaVinculadaConta);
    }

    [Fact]
    public async Task Obter_Agencia_ComONomeDoBanco_EExcluir_TiraOsDoisPapeis()
    {
        await Limpo(Svc().SincronizarAgenciaAsync(Id, true, Agencia()));
        await Limpo(Svc().SincronizarIntermediadorAsync(Id, true, null));
        var d = await Svc().ObterAgenciaAsync(Id);
        d.Existe.Should().BeTrue();
        d.DescricaoBanco.Should().Be("Itaú Unibanco S.A.");
        d.Numero.Should().Be("1234");
        await Svc().ExcluirAsync(Id);
        _context.ChangeTracker.Clear();
        (await _context.Agencias.AnyAsync()).Should().BeFalse();
        (await _context.Intermediadores.AnyAsync()).Should().BeFalse();
        (await _context.IntermediadoresFilial.AnyAsync()).Should().BeFalse();
    }
}
