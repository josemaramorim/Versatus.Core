using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.AcessoGlobal.Domain.Classification;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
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
/// spec docs/spec_entidade_prospecto_outro_contador.md v1.0 — VAL-PO-01, OP-PO-01..03, VAL-CT-01/02, OP-CT-01..04,
/// PC-D2..D4, PC-D6; Regra 21: AceitaCnpjCpfInvalido (PAR-03) nos dois valores.
/// </summary>
public class EntidadePapeisSimplesServiceTests : IDisposable
{
    private const int Usuario = 7;
    private const int Juridica = 600;
    private const int Fisica = 601;
    private const int Sintetico = 33;
    private const int Analitico = 34;
    private const string CpfValido = "52998224725";
    private const string CpfInvalido = "11111111112";
    private static readonly DateTime Agora1 = new(2027, 1, 2, 9, 15, 0);
    private static readonly DateTime Agora2 = new(2027, 1, 3, 10, 30, 0);

    private readonly SqliteConnection _connection;
    private readonly AcessoGlobalDbContext _context;
    private readonly Mock<IContextoExecucao> _ctx = new();
    private readonly Mock<IParametroRepository> _par = new();
    private DateTime _agora = Agora1;

    private sealed class Relogio : EntidadePapeisSimplesService
    {
        private readonly Func<DateTime> _agora;
        public Relogio(AcessoGlobalDbContext c, IContextoExecucao x, IParametroRepository p, Func<DateTime> agora) : base(c, x, p) { _agora = agora; }
        protected override DateTime Agora() => _agora();
    }

    public EntidadePapeisSimplesServiceTests()
    {
        _connection = new SqliteConnection("Filename=:memory:;Foreign Keys=True");
        _connection.Open();
        _context = new AcessoGlobalDbContext(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _context.Entidades.Add(new Entidade { IdEntidade = Juridica, Nome = "Contabil Ltda", TipoPessoa = EntidadeTipoPessoa.Juridica });
        _context.Entidades.Add(new Entidade
        {
            IdEntidade = Fisica, Nome = "Fulano Contador", TipoPessoa = EntidadeTipoPessoa.Fisica,
            PessoaFisica = new DadosPessoaFisica { IdEntidade = Fisica, Cpf = CpfValido },
        });
        _context.Usuarios.Add(new Usuario { IdUsuario = Usuario, Login = "u7", Nome = "Beltrano" });
        _context.Categorias.Add(new Categoria { IdCategoria = 1, Descricao = "Grupo", IdSinteticoAnalitico = Sintetico });
        _context.Categorias.Add(new Categoria { IdCategoria = 2, Descricao = "Folha", IdSinteticoAnalitico = Analitico, IdCategoriaPai = 1 });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();
        _ctx.SetupGet(c => c.IdUsuario).Returns(Usuario);
        AceitaInvalido(false);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private void AceitaInvalido(bool valor) =>
        _par.Setup(p => p.GetParametroValorAsync("AceitaCnpjCpfInvalido", It.IsAny<CancellationToken>()))
            .ReturnsAsync(valor ? "True" : "False");

    private EntidadePapeisSimplesService Svc() => new Relogio(_context, _ctx.Object, _par.Object, () => _agora);

    private async Task<List<ValidationError>> Limpo(Task<List<ValidationError>> t)
    {
        var r = await t;
        _context.ChangeTracker.Clear();
        return r;
    }

    // ── Prospecto e Outro ──

    [Fact]
    public async Task OPPO01_Prospecto_SemBloco_GravaComOsPadroes()
    {
        (await Limpo(Svc().SincronizarProspectoAsync(Juridica, true, null))).Should().BeEmpty();
        var p = await _context.Prospectos.AsNoTracking().SingleAsync();
        p.Id.Should().Be(Juridica);
        p.Ativo.Should().BeTrue();
        p.IdCategoria.Should().BeNull();
        p.IdUsuarioInclusao.Should().Be(Usuario);
        p.DataInclusao.Should().Be(Agora1.Date);
        p.HoraInclusao.Should().Be(Agora1);
    }

    [Fact]
    public async Task OPPO02_Outro_Alteracao_GravaCategoriaAtivoEAuditoria()
    {
        await Limpo(Svc().SincronizarOutroAsync(Juridica, true, null));
        _agora = Agora2;
        (await Limpo(Svc().SincronizarOutroAsync(Juridica, true, new SalvarPapelCategoriaDto { IdCategoria = 2, Ativo = false }))).Should().BeEmpty();
        var o = await _context.EntidadesOutro.AsNoTracking().SingleAsync();
        o.IdCategoria.Should().Be(2);
        o.Ativo.Should().BeFalse();
        o.IdUsuarioInclusao.Should().Be(Usuario);
        o.DataInclusao.Should().Be(Agora1.Date);
        o.IdUsuarioAlteracao.Should().Be(Usuario);
        o.HoraAlteracao.Should().Be(Agora2);
    }

    [Fact]
    public async Task PCD2_BlocoAusente_NaoMexeNoGravado()
    {
        await Limpo(Svc().SincronizarProspectoAsync(Juridica, true, new SalvarPapelCategoriaDto { IdCategoria = 2, Ativo = false }));
        _agora = Agora2;
        await Limpo(Svc().SincronizarProspectoAsync(Juridica, true, null));
        var p = await _context.Prospectos.AsNoTracking().SingleAsync();
        p.IdCategoria.Should().Be(2);
        p.Ativo.Should().BeFalse();
        p.IdUsuarioAlteracao.Should().BeNull();
    }

    [Theory]
    [InlineData(1, "sintetica")]
    [InlineData(99, "inexistente")]
    public async Task VALPO01_CategoriaSinteticaOuInexistente_Recusa(int idCategoria, string caso)
    {
        var erros = await Limpo(Svc().SincronizarProspectoAsync(Juridica, true, new SalvarPapelCategoriaDto { IdCategoria = idCategoria }));
        erros.Should().ContainSingle(caso).Which.Mensagem.Should().Be(
            idCategoria == 1 ? MsgCategoriaSintetica : CadastroRegras.MsgNaoCadastrado("Categoria"));
        (await _context.Prospectos.AnyAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task OPPO03_Desmarcar_Exclui()
    {
        await Limpo(Svc().SincronizarProspectoAsync(Juridica, true, null));
        await Limpo(Svc().SincronizarOutroAsync(Juridica, true, null));
        (await Limpo(Svc().SincronizarProspectoAsync(Juridica, false, null))).Should().BeEmpty();
        (await Limpo(Svc().SincronizarOutroAsync(Juridica, false, null))).Should().BeEmpty();
        (await _context.Prospectos.AnyAsync()).Should().BeFalse();
        (await _context.EntidadesOutro.AnyAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task Obter_Prospecto_ComNomesDosUsuarios_ESemLinhaOsPadroes()
    {
        (await Svc().ObterProspectoAsync(Juridica)).Existe.Should().BeFalse();
        await Limpo(Svc().SincronizarProspectoAsync(Juridica, true, new SalvarPapelCategoriaDto { IdCategoria = 2 }));
        var d = await Svc().ObterProspectoAsync(Juridica);
        d.Existe.Should().BeTrue();
        d.IdCategoria.Should().Be(2);
        d.UsuarioInclusao.Should().Be("7 - Beltrano");
        d.HoraInclusao.Should().Be(Agora1);
    }

    // ── Contador ──

    [Fact]
    public async Task VALCT01_CrcVazio_Recusa()
    {
        var erros = await Limpo(Svc().SincronizarContadorAsync(Juridica, true, new SalvarContadorDto { Crc = "  " }));
        erros.Should().ContainSingle().Which.Mensagem.Should().Be(MsgCrc);
        (await Limpo(Svc().SincronizarContadorAsync(Juridica, true, null))).Should().ContainSingle().Which.Mensagem.Should().Be(MsgCrc);
        (await _context.Contadores.AnyAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task OPCT02_Juridica_GravaOsDigitados_CortadosNoTamanhoDasColunas()
    {
        var dto = new SalvarContadorDto
        {
            Crc = "CRC-SP-1234567890", NomeContador = new string('N', 60), CpfContador = "529.982.247-25", Ativo = false,
        };
        (await Limpo(Svc().SincronizarContadorAsync(Juridica, true, dto))).Should().BeEmpty();
        var c = await _context.Contadores.AsNoTracking().SingleAsync();
        c.Crc.Should().Be("CRC-SP-12345678");
        c.NomeContador.Should().HaveLength(TamanhoNome);
        c.CpfContador.Should().Be(CpfValido);
        c.Ativo.Should().BeFalse();
        c.IdUsuarioInclusao.Should().Be(Usuario);
    }

    [Fact]
    public async Task VALCT02_CpfInvalido_ParametroDesligado_Recusa()
    {
        AceitaInvalido(false);
        var erros = await Limpo(Svc().SincronizarContadorAsync(Juridica, true, new SalvarContadorDto { Crc = "1", CpfContador = CpfInvalido }));
        erros.Should().ContainSingle().Which.Mensagem.Should().Be(MsgCpfInvalido);
    }

    [Fact]
    public async Task VALCT02_CpfInvalido_ParametroLigado_Aceita()
    {
        AceitaInvalido(true);
        (await Limpo(Svc().SincronizarContadorAsync(Juridica, true, new SalvarContadorDto { Crc = "1", CpfContador = CpfInvalido }))).Should().BeEmpty();
        (await _context.Contadores.AsNoTracking().SingleAsync()).CpfContador.Should().Be(CpfInvalido);
    }

    [Fact]
    public async Task VALCT02_CpfVazio_Aceita()
    {
        (await Limpo(Svc().SincronizarContadorAsync(Juridica, true, new SalvarContadorDto { Crc = "1" }))).Should().BeEmpty();
        (await _context.Contadores.AsNoTracking().SingleAsync()).CpfContador.Should().BeNull();
    }

    [Fact]
    public async Task OPCT01_Fisica_CopiaNomeECpfDaEntidade()
    {
        var dto = new SalvarContadorDto { Crc = "9", NomeContador = "Outro nome", CpfContador = CpfInvalido };
        (await Limpo(Svc().SincronizarContadorAsync(Fisica, true, dto))).Should().BeEmpty();
        var c = await _context.Contadores.AsNoTracking().SingleAsync();
        c.NomeContador.Should().Be("Fulano Contador");
        c.CpfContador.Should().Be(CpfValido);
    }

    [Fact]
    public async Task OPCT01_Fisica_BlocoAusente_RegravaNomeECpf()
    {
        await Limpo(Svc().SincronizarContadorAsync(Fisica, true, new SalvarContadorDto { Crc = "9" }));
        var e = await _context.Entidades.SingleAsync(x => x.IdEntidade == Fisica);
        e.Nome = "Fulano Renomeado";
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        _agora = Agora2;
        (await Limpo(Svc().SincronizarContadorAsync(Fisica, true, null))).Should().BeEmpty();
        var c = await _context.Contadores.AsNoTracking().SingleAsync();
        c.NomeContador.Should().Be("Fulano Renomeado");
        c.Crc.Should().Be("9");
        c.HoraAlteracao.Should().Be(Agora2);
    }

    [Fact]
    public async Task PCD2_Juridica_BlocoAusente_NaoMexeNoGravado()
    {
        await Limpo(Svc().SincronizarContadorAsync(Juridica, true, new SalvarContadorDto { Crc = "9", NomeContador = "Ana" }));
        (await Limpo(Svc().SincronizarContadorAsync(Juridica, true, null))).Should().BeEmpty();
        var c = await _context.Contadores.AsNoTracking().SingleAsync();
        c.NomeContador.Should().Be("Ana");
        c.IdUsuarioAlteracao.Should().BeNull();
    }

    [Fact]
    public async Task OPCT04_Desmarcar_Exclui()
    {
        await Limpo(Svc().SincronizarContadorAsync(Juridica, true, new SalvarContadorDto { Crc = "9" }));
        (await Limpo(Svc().SincronizarContadorAsync(Juridica, false, null))).Should().BeEmpty();
        (await _context.Contadores.AnyAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task PCD6_Desmarcar_ContadorLigadoAFilial_Recusa()
    {
        await Limpo(Svc().SincronizarContadorAsync(Juridica, true, new SalvarContadorDto { Crc = "9" }));
        _context.Grupos.Add(new Grupo { IdGrupo = 1, Nome = "G" });
        _context.Empresas.Add(new Empresa { IdEmpresa = 1, IdGrupo = 1, Nome = "E" });
        _context.Entidades.Add(new Entidade { IdEntidade = 1, Nome = "Filial 1" });
        _context.Filiais.Add(new Filial { IdFilial = 1, IdEmpresa = 1, Ativo = true, IdContador = Juridica });
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var erros = await Limpo(Svc().SincronizarContadorAsync(Juridica, false, null));
        erros.Should().ContainSingle().Which.Mensagem.Should().Be(MsgContadorVinculadoFilial);
        (await _context.Contadores.AnyAsync()).Should().BeTrue();
        (await Svc().MotivoNaoExcluirAsync(Juridica)).Should().Be(MsgContadorVinculadoFilial);
    }

    [Fact]
    public async Task Excluir_TiraOsTresPapeis()
    {
        await Limpo(Svc().SincronizarProspectoAsync(Juridica, true, null));
        await Limpo(Svc().SincronizarOutroAsync(Juridica, true, null));
        await Limpo(Svc().SincronizarContadorAsync(Juridica, true, new SalvarContadorDto { Crc = "9" }));
        await Svc().ExcluirAsync(Juridica);
        _context.ChangeTracker.Clear();
        (await _context.Prospectos.AnyAsync()).Should().BeFalse();
        (await _context.EntidadesOutro.AnyAsync()).Should().BeFalse();
        (await _context.Contadores.AnyAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task PCD5_Juridica_SemNomeOuCpf_Avisa_ComNomeECpf_NaoAvisa_Fisica_NaoAvisa()
    {
        (await Svc().AvisoContadorAsync(Juridica)).Should().BeNull(); // sem contador
        await Limpo(Svc().SincronizarContadorAsync(Juridica, true, new SalvarContadorDto { Crc = "9", NomeContador = "Ana" }));
        (await Svc().AvisoContadorAsync(Juridica)).Should().Be(AvisoJuridicaSemNomeCpf);
        await Limpo(Svc().SincronizarContadorAsync(Juridica, true, new SalvarContadorDto { Crc = "9", NomeContador = "Ana", CpfContador = CpfValido }));
        (await Svc().AvisoContadorAsync(Juridica)).Should().BeNull();
        await Limpo(Svc().SincronizarContadorAsync(Fisica, true, new SalvarContadorDto { Crc = "9" }));
        (await Svc().AvisoContadorAsync(Fisica)).Should().BeNull();
    }

    [Fact]
    public async Task Obter_Contador_ComOsCampos()
    {
        await Limpo(Svc().SincronizarContadorAsync(Juridica, true, new SalvarContadorDto { Crc = "9", NomeContador = "Ana", CpfContador = CpfValido }));
        var d = await Svc().ObterContadorAsync(Juridica);
        d.Existe.Should().BeTrue();
        d.Crc.Should().Be("9");
        d.NomeContador.Should().Be("Ana");
        d.CpfContador.Should().Be(CpfValido);
        d.UsuarioInclusao.Should().Be("7 - Beltrano");
    }
}
