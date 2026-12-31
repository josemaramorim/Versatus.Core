using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.AcessoGlobal.Domain.Commercial;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Organization;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.AcessoGlobal.Domain.Security;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Versatus.SharedKernel.Enums;
using Xunit;
using static Versatus.AcessoGlobal.Domain.Services.ClienteSpcService;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// spec docs/spec_entidade_cliente_parte4.md v1.0 — Cliente SPC: VAL-SPC-02/03, OP-SPC-01..06, OP-SPC-08 (RV-61),
/// CL4-D2/D3/D5/D6 e os parâmetros ConceitoBaixadoClienteSPC e DiasBloqueioDocumentos (Regra 21).
/// </summary>
public class ClienteSpcServiceTests : IDisposable
{
    private const int Empresa = 1;
    private const int Filial = 1;
    private const int Usuario = 7;
    private const int Id = 500;
    private const int ConceitoAtual = 10;
    private const int ConceitoParametro = 20;
    private static readonly DateTime Hoje = new(2026, 12, 31, 14, 30, 15);

    private readonly SqliteConnection _connection;
    private readonly AcessoGlobalDbContext _context;
    private readonly Mock<IContextoExecucao> _ctx = new();
    private readonly Dictionary<string, string?> _par = new();
    private int _proximo = 900;

    private sealed class Relogio : ClienteSpcService
    {
        public Relogio(AcessoGlobalDbContext c, IParametroRepository p, IContextoExecucao x, IGeradorSequencial g) : base(c, p, x, g) { }
        protected override DateTime Agora() => Hoje;
    }

    public ClienteSpcServiceTests()
    {
        _connection = new SqliteConnection("Filename=:memory:;Foreign Keys=True");
        _connection.Open();
        _context = new AcessoGlobalDbContext(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _context.Grupos.Add(new Grupo { IdGrupo = 1, Nome = "G" });
        _context.Empresas.Add(new Empresa { IdEmpresa = Empresa, IdGrupo = 1, Nome = "E1" });
        _context.Filiais.Add(new Filial { IdFilial = Filial, IdEmpresa = Empresa, Ativo = true });
        _context.Entidades.Add(new Entidade { IdEntidade = Filial, Nome = "Matriz" });
        _context.Entidades.Add(new Entidade { IdEntidade = Id, Nome = "Fulano", IsCliente = true });
        _context.Usuarios.Add(new Usuario { IdUsuario = Usuario, Login = "u7", Nome = "Beltrano" });
        _context.ClientesConceito.Add(new ClienteConceito { IdClienteConceito = ConceitoAtual, Descricao = "Bom" });
        _context.ClientesConceito.Add(new ClienteConceito { IdClienteConceito = ConceitoParametro, Descricao = "Baixado" });
        _context.Clientes.Add(new Cliente { IdCliente = Id, IdClienteConceito = ConceitoAtual });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();

        _ctx.SetupGet(c => c.IdUsuario).Returns(Usuario);
        _ctx.SetupGet(c => c.IdEmpresa).Returns(Empresa);
        _ctx.SetupGet(c => c.IdFilial).Returns(Filial);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private ClienteSpcService Svc()
    {
        var gerador = new Mock<IGeradorSequencial>();
        gerador.Setup(g => g.ProximoAsync(SequencialNome, SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(() => ++_proximo);
        var par = new Mock<IParametroRepository>();
        par.Setup(p => p.GetParametroValorAsync(It.IsAny<string>(), Empresa, Filial, It.IsAny<CancellationToken>()))
            .ReturnsAsync((string chave, int _, int _, CancellationToken _) => _par.GetValueOrDefault(chave));
        return new Relogio(_context, par.Object, _ctx.Object, gerador.Object);
    }

    private async Task<Versatus.Framework.Validation.Result<int>> Incluir(TipoLancamentoSpc? tipo, bool restricao = false,
        int? conceito = null, string? obs = null)
    {
        var r = await Svc().IncluirAsync(new SalvarClienteSpcDto
        {
            IdCliente = Id, TipoSpc = (int?)tipo, Restricao = restricao, IdConceito = conceito, Observacao = obs,
        });
        _context.ChangeTracker.Clear();
        return r;
    }

    private Task<Cliente> Cliente() => _context.Clientes.AsNoTracking().FirstAsync(c => c.IdCliente == Id);
    private Task<List<ClienteSpc>> Lancamentos() => _context.ClientesSpc.AsNoTracking().Where(s => s.IdCliente == Id).ToListAsync();

    // ── OP-SPC-05: situação do cliente ──

    [Theory]
    [InlineData(TipoLancamentoSpc.Registro, false, SituacaoClienteSPC.Negativado)]
    [InlineData(TipoLancamentoSpc.Registro, true, SituacaoClienteSPC.Negativado)]
    [InlineData(TipoLancamentoSpc.Consulta, true, SituacaoClienteSPC.Restricao)]
    [InlineData(TipoLancamentoSpc.Consulta, false, SituacaoClienteSPC.Normal)]
    [InlineData(TipoLancamentoSpc.Baixa, true, SituacaoClienteSPC.Normal)]
    public void OPSPC05_Situacao_PorTipo(TipoLancamentoSpc tipo, bool restricao, SituacaoClienteSPC esperada) =>
        Situacao(tipo, restricao).Should().Be(esperada);

    [Fact]
    public async Task OPSPC05_Registro_NegativaOCliente_EGravaOLancamento()
    {
        (await Incluir(TipoLancamentoSpc.Registro, obs: "protesto")).IsSuccess.Should().BeTrue();
        (await Cliente()).SituacaoSPC.Should().Be(SituacaoClienteSPC.Negativado);
        var l = (await Lancamentos()).Single();
        l.IdClienteSpc.Should().Be(901);
        l.TipoSpc.Should().Be(TipoLancamentoSpc.Registro);
        l.Observacao.Should().Be("protesto");
    }

    [Fact]
    public async Task OPSPC05_ConsultaSemRestricao_VoltaParaNormal()
    {
        await Incluir(TipoLancamentoSpc.Registro);
        await Incluir(TipoLancamentoSpc.Consulta);
        (await Cliente()).SituacaoSPC.Should().Be(SituacaoClienteSPC.Normal);
    }

    [Fact]
    public async Task OPSPC05_ConsultaComRestricao_ComRestricao()
    {
        await Incluir(TipoLancamentoSpc.Consulta, restricao: true);
        (await Cliente()).SituacaoSPC.Should().Be(SituacaoClienteSPC.Restricao);
        (await Lancamentos()).Single().Restricao.Should().BeTrue();
    }

    [Fact]
    public async Task OPSPC05_BaixaComConceito_TrocaOConceito()
    {
        await Incluir(TipoLancamentoSpc.Registro);
        (await Incluir(TipoLancamentoSpc.Baixa, conceito: ConceitoParametro)).IsSuccess.Should().BeTrue();
        var c = await Cliente();
        c.SituacaoSPC.Should().Be(SituacaoClienteSPC.Normal);
        c.IdClienteConceito.Should().Be(ConceitoParametro);
    }

    [Fact]
    public async Task OPSPC05_BaixaSemConceito_MantemOConceito()
    {
        await Incluir(TipoLancamentoSpc.Baixa);
        (await Cliente()).IdClienteConceito.Should().Be(ConceitoAtual);
    }

    // ── OP-SPC-01/04, CL4-D2, CL4-D6 ──

    [Fact]
    public async Task OPSPC04_DataMeioUsuarioEInclusao_SaoDoServidor()
    {
        await Incluir(TipoLancamentoSpc.Registro);
        var l = (await Lancamentos()).Single();
        l.Data.Should().Be(Hoje.Date);
        l.MeioSpc.Should().Be(FormaLancamentoSpc.Manual);
        l.IdUsuario.Should().Be(Usuario);
        l.DataInclusao.Should().Be(Hoje.Date);
        l.HoraInclusao.Should().Be(Hoje); // CL4-D6
    }

    [Fact]
    public async Task CL4D2_RestricaoForaDaConsulta_EConceitoForaDaBaixa_SaoIgnorados()
    {
        await Incluir(TipoLancamentoSpc.Registro, restricao: true, conceito: ConceitoParametro);
        (await Lancamentos()).Single().Restricao.Should().BeFalse();
        (await Cliente()).IdClienteConceito.Should().Be(ConceitoAtual);
        await Incluir(TipoLancamentoSpc.Consulta, restricao: false, conceito: ConceitoParametro);
        (await Cliente()).IdClienteConceito.Should().Be(ConceitoAtual);
    }

    // ── VAL-SPC-03, CL4-D3 ──

    [Fact]
    public async Task VALSPC03_SemTipo_Recusa()
    {
        var r = await Incluir(null);
        r.Errors.Select(e => e.Mensagem).Should().Equal(MsgTipoObrigatorio);
        (await Lancamentos()).Should().BeEmpty();
    }

    [Fact]
    public async Task VALSPC03_TipoForaDoGrupo565_Recusa() =>
        (await Svc().IncluirAsync(new SalvarClienteSpcDto { IdCliente = Id, TipoSpc = 570 })).Errors.Select(e => e.Mensagem)
            .Should().Equal(MsgTipoObrigatorio);

    [Fact]
    public async Task CL4D3_ConceitoInexistenteNaBaixa_Recusa() =>
        (await Incluir(TipoLancamentoSpc.Baixa, conceito: 999)).Errors.Select(e => e.Mensagem)
            .Should().Equal(CadastroRegras.MsgNaoCadastrado("Conceito"));

    [Fact]
    public async Task VALSPC01_ClienteNaoInformadoOuInexistente_Recusa()
    {
        (await Svc().IncluirAsync(new SalvarClienteSpcDto { TipoSpc = 566 })).Errors.Single().Mensagem.Should().Be(MsgClienteObrigatorio);
        (await Svc().IncluirAsync(new SalvarClienteSpcDto { IdCliente = 77, TipoSpc = 566 })).Errors.Single().Mensagem
            .Should().Be(MsgClienteNaoCadastrado);
    }

    // ── VAL-SPC-02: DiasBloqueioDocumentos (Regra 21, todos os valores) ──

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("30")]
    [InlineData("7300")]
    public async Task DiasBloqueioDocumentos_TodosOsValores_DataDeHojeAceita(string? valor)
    {
        _par[ParDiasBloqueio] = valor;
        (await Incluir(TipoLancamentoSpc.Registro)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task DiasBloqueioDocumentos_AcimaDe7300_RecusaComOPrefixoDoLegado()
    {
        _par[ParDiasBloqueio] = "7301";
        var r = await Incluir(TipoLancamentoSpc.Registro);
        r.Errors.Single().Mensagem.Should().Be("Erro cliente SPC :\r\n" + Versatus.Framework.Validation.DataBloqueio.MsgDiasExcedidos);
        (await Cliente()).SituacaoSPC.Should().Be(SituacaoClienteSPC.Normal);
    }

    // ── OP-SPC-02: ConceitoBaixadoClienteSPC (Regra 21, todos os valores) ──

    [Theory]
    [InlineData(null, ConceitoAtual)]
    [InlineData("", ConceitoAtual)]
    [InlineData("0", ConceitoAtual)]
    [InlineData("20", ConceitoParametro)]
    public async Task ConceitoBaixadoClienteSPC_TodosOsValores_SugestaoNaBaixa(string? valor, int esperado)
    {
        _par[ParConceitoBaixado] = valor;
        var s = await Svc().SugerirAsync(Id, (int)TipoLancamentoSpc.Baixa);
        s!.IdConceito.Should().Be(esperado);
    }

    [Theory]
    [InlineData(TipoLancamentoSpc.Registro)]
    [InlineData(TipoLancamentoSpc.Consulta)]
    public async Task OPSPC02_ForaDaBaixa_SemConceito_EOP01_Padroes(TipoLancamentoSpc tipo)
    {
        _par[ParConceitoBaixado] = "20";
        var s = (await Svc().SugerirAsync(Id, (int)tipo))!;
        s.IdConceito.Should().BeNull();
        s.Restricao.Should().BeFalse();
        s.Data.Should().Be(Hoje.Date);
        s.MeioSpc.Should().Be((int)FormaLancamentoSpc.Manual);
    }

    // ── OP-SPC-06: histórico ──

    [Fact]
    public async Task OPSPC06_Historico_MaisNovoPrimeiro_ComUsuarioEConceitoAtual()
    {
        _context.ClientesSpc.Add(new ClienteSpc { IdClienteSpc = 1, IdCliente = Id, TipoSpc = TipoLancamentoSpc.Registro, Data = new(2026, 1, 5), IdUsuario = Usuario });
        _context.ClientesSpc.Add(new ClienteSpc { IdClienteSpc = 2, IdCliente = Id, TipoSpc = TipoLancamentoSpc.Baixa, Data = new(2026, 6, 1), IdUsuario = Usuario, Observacao = "pago" });
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var d = (await Svc().ObterAsync(Id))!;
        d.Nome.Should().Be("Fulano");
        d.ConceitoAtual.Should().Be("Bom");
        d.Historico.Select(h => h.IdClienteSpc).Should().Equal(2, 1);
        d.Historico[0].Usuario.Should().Be("7 - Beltrano");
        d.Historico[0].TipoSpc.Should().Be(568);
        d.Historico[0].Observacao.Should().Be("pago");
        (await Svc().ObterAsync(77)).Should().BeNull();
    }

    // ── OP-SPC-08 / CL4-D5 (RV-61) ──

    [Fact]
    public async Task CL4D5_ClienteComSpc_NaoPodeSerExcluido()
    {
        (await MotivoNaoExcluirAsync(_context, Id)).Should().BeNull();
        await Incluir(TipoLancamentoSpc.Consulta);
        (await MotivoNaoExcluirAsync(_context, Id)).Should().Be(MsgExclusaoComSpc);
    }

    [Fact]
    public async Task CL4D5_TirarOPapelCliente_ComSpc_RecusaENaoApaga()
    {
        await Incluir(TipoLancamentoSpc.Registro);
        var gerador = new Mock<IGeradorSequencial>();
        var cli = new EntidadeClienteService(_context, new Mock<IParametroRepository>().Object, new Mock<IProjetoConsulta>().Object,
            _ctx.Object, gerador.Object);
        var erros = await cli.SincronizarAsync(Id, false, null);
        erros.Select(e => e.Mensagem).Should().Equal(MsgExclusaoComSpc);
        _context.ChangeTracker.Clear();
        (await _context.Clientes.AnyAsync(c => c.IdCliente == Id)).Should().BeTrue();
        (await Lancamentos()).Should().HaveCount(1);
    }

    // ── Lookup do tipo cliente ──

    [Fact]
    public async Task Lookup_Clientes_PorNomeEPorCodigo()
    {
        var cli = new EntidadeClienteService(_context, new Mock<IParametroRepository>().Object, new Mock<IProjetoConsulta>().Object,
            _ctx.Object, new Mock<IGeradorSequencial>().Object);
        (await cli.LookupAsync("Ful")).Select(x => (x.Id, x.Descricao)).Should().Equal(("500", "Fulano"));
        (await cli.LookupAsync("500")).Select(x => x.Id).Should().Equal("500");
        (await cli.LookupAsync("Matriz")).Should().BeEmpty(); // a filial não é cliente
    }
}
