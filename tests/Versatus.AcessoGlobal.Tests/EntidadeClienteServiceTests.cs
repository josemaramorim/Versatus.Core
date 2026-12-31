using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.AcessoGlobal.Domain.Classification;
using Versatus.AcessoGlobal.Domain.Commercial;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Finance;
using Versatus.AcessoGlobal.Domain.Organization;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Versatus.SharedKernel.Enums;
using Xunit;
using static Versatus.AcessoGlobal.Domain.Services.EntidadeClienteService;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// spec docs/spec_entidade_cliente_parte1.md v1.0 — CL-01..CL-12, CL-D3/D4/D6/D8 e os parâmetros PAR-04, PAR-10, PAR-19
/// e PAR-58 em cada valor (Regra 21).
/// </summary>
public class EntidadeClienteServiceTests : IDisposable
{
    private const int Usuario = 7;
    private const int Empresa = 1;
    private const int FilialLogada = 1;
    private const int Id = 500;

    private readonly SqliteConnection _connection;
    private readonly AcessoGlobalDbContext _context;
    private readonly Mock<IParametroRepository> _par = new();
    private readonly Mock<IProjetoConsulta> _projetos = new();
    private readonly Mock<IContextoExecucao> _ctx = new();

    public EntidadeClienteServiceTests()
    {
        _connection = new SqliteConnection("Filename=:memory:;Foreign Keys=True");
        _connection.Open();
        _context = new AcessoGlobalDbContext(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();

        _context.Grupos.Add(new Grupo { IdGrupo = 1, Nome = "G" });
        _context.Empresas.AddRange(new Empresa { IdEmpresa = Empresa, IdGrupo = 1, Nome = "E1" }, new Empresa { IdEmpresa = 2, IdGrupo = 1, Nome = "E2" });
        _context.Filiais.AddRange(
            new Filial { IdFilial = FilialLogada, IdEmpresa = Empresa, Nome = "F1" },
            new Filial { IdFilial = 2, IdEmpresa = Empresa, Nome = "F2" },
            new Filial { IdFilial = 3, IdEmpresa = Empresa, Nome = "F3 inativa", Ativo = false },
            new Filial { IdFilial = 4, IdEmpresa = 2, Nome = "F4 outra empresa" });
        _context.Entidades.Add(new Entidade { IdEntidade = Id, Nome = "Cliente", IsCliente = true });
        _context.TiposEnumerados.AddRange(
            new TipoEnumerado { IdTipoEnumerado = 18, Descricao = "Tipo Frete" },
            new TipoEnumerado { IdTipoEnumerado = 19, IdTipoEnumeradoPai = 18, Descricao = "CIF" },
            new TipoEnumerado { IdTipoEnumerado = 163, Descricao = "Dia da semana" },
            new TipoEnumerado { IdTipoEnumerado = 164, IdTipoEnumeradoPai = 163, Descricao = "Domingo" },
            new TipoEnumerado { IdTipoEnumerado = 543, Descricao = "Tipo imovel" },
            new TipoEnumerado { IdTipoEnumerado = 545, IdTipoEnumeradoPai = 543, Descricao = "Aluguel" });
        _context.Categorias.AddRange(
            new Categoria { IdCategoria = 1, Descricao = "Sintética", IdSinteticoAnalitico = 33 },
            new Categoria { IdCategoria = 2, Descricao = "Analítica", IdSinteticoAnalitico = 34, IdCategoriaPai = 1 });
        _context.ClientesConceito.AddRange(new ClienteConceito { IdClienteConceito = 5, Descricao = "A" }, new ClienteConceito { IdClienteConceito = 6, Descricao = "B" });
        _context.Rotas.AddRange(
            new Rota { IdRota = 10, IdFilial = FilialLogada, Descricao = "R10" },
            new Rota { IdRota = 11, IdFilial = FilialLogada, Descricao = "R11" },
            new Rota { IdRota = 12, IdFilial = 2, Descricao = "Outra filial" });
        _context.AreasVenda.Add(new AreaVenda { IdAreaVenda = 20, IdFilial = FilialLogada, Descricao = "A20" });
        _context.Portadores.Add(new Portador { IdPortador = 30, IdFilial = FilialLogada, Nome = "P30" });
        _context.MeiosPublicidade.Add(new MeioPublicidade { IdMeioPublicidade = 40, Descricao = "M40" });
        _context.CondicoesPagamento.AddRange(
            new CondicaoPagamento { IdCondicaoPagamento = 56, Descricao = "Pagamento", IdDisponibilidade = Disponibilidade.Pagamento },
            new CondicaoPagamento { IdCondicaoPagamento = 57, Descricao = "Recebimento", IdDisponibilidade = Disponibilidade.Recebimento },
            new CondicaoPagamento { IdCondicaoPagamento = 101, Descricao = "Ambas", IdDisponibilidade = Disponibilidade.Ambas });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();

        _ctx.SetupGet(c => c.IdUsuario).Returns(Usuario);
        _ctx.SetupGet(c => c.IdEmpresa).Returns(Empresa);
        _ctx.SetupGet(c => c.IdFilial).Returns(FilialLogada);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private readonly Mock<IGeradorSequencial> _gerador = new();
    private int _proximo = 900;

    private EntidadeClienteService Svc()
    {
        _gerador.Setup(g => g.ProximoAsync(It.IsAny<string>(), It.IsAny<SequencialTipo>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => ++_proximo);
        return new(_context, _par.Object, _projetos.Object, _ctx.Object, _gerador.Object);
    }

    private void Par(string chave, string? valor) =>
        _par.Setup(p => p.GetParametroValorAsync(chave, Empresa, FilialLogada, It.IsAny<CancellationToken>())).ReturnsAsync(valor);

    /// <summary>Nível Perfil ainda não é lido (RV-13): o repositório lança NotSupportedException.</summary>
    private void ParPerfilNaoSuportado(string chave) =>
        _par.Setup(p => p.GetParametroValorAsync(chave, Empresa, FilialLogada, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new NotSupportedException());

    private async Task<Cliente> GravarClienteAsync(SalvarClienteDto? dto = null)
    {
        var erros = await Svc().SincronizarAsync(Id, true, dto);
        erros.Should().BeEmpty();
        _context.ChangeTracker.Clear();
        return await _context.Clientes.AsNoTracking().SingleAsync(c => c.IdCliente == Id);
    }

    private ClienteFilial[] Filiais() => _context.ClientesFilial.AsNoTracking().Where(f => f.IdCliente == Id).OrderBy(f => f.IdFilial).ToArray();
    private ClienteEmpresa[] Empresas() => _context.ClientesEmpresa.AsNoTracking().Where(e => e.IdCliente == Id).ToArray();

    // ── CL-01, CL-04, CL-10 ──

    [Fact]
    public async Task CL01_ClienteNovoSemDadosDaAba_GravaOsPadroesDoLegado()
    {
        var c = await GravarClienteAsync();

        c.Ativo.Should().BeTrue();
        c.ItemFinanceiroPadrao.Should().BeTrue();
        c.EnviarCNDNFe.Should().BeFalse();
        c.ObrigatorioReceberPedidoCompraB2B.Should().BeFalse();
        c.SituacaoSPC.Should().Be(SituacaoClienteSPC.Normal);
        c.IdImovel.Should().Be(NaoInformado);
        c.IdDiaSemanaCobranca.Should().Be(NaoInformado);
        c.IdTipoFrete.Should().BeNull();
        c.IdClienteConceito.Should().BeNull();
        c.IdUsuarioInclusao.Should().Be(Usuario);
        c.DataInclusao.Should().NotBeNull();
        c.IdUsuarioAlteracao.Should().BeNull();
    }

    [Fact]
    public async Task CL04_ClienteNovo_GravaALinhaDaFilialEDaEmpresaLogadas()
    {
        await GravarClienteAsync();

        var f = Filiais().Should().ContainSingle().Subject;
        f.IdFilial.Should().Be(FilialLogada);
        f.Ativo.Should().BeTrue();
        f.IdOrigem.Should().Be(Id);
        f.IdProcessoOrigem.Should().Be((int)ProcessoOrigem.ClienteFilial);
        f.SaldoFinanciado.Should().Be(0m);
        f.IdUsuarioInclusao.Should().Be(Usuario);

        var e = Empresas().Should().ContainSingle().Subject;
        e.IdEmpresa.Should().Be(Empresa);
        e.Bloqueia.Should().BeFalse();
        e.Bloqueado.Should().BeFalse();
        e.ValorLimiteCredito.Should().Be(0m);
        e.IdUsuarioInclusao.Should().Be(Usuario);
    }

    [Fact]
    public async Task CL10_Alteracao_GravaSoAAuditoriaDeAlteracaoDoCliente()
    {
        var incluido = await GravarClienteAsync();
        _ctx.SetupGet(c => c.IdUsuario).Returns(8);

        var c = await GravarClienteAsync(new SalvarClienteDto { Profissao = "Médico" });

        c.Profissao.Should().Be("Médico");
        c.IdUsuarioInclusao.Should().Be(Usuario);
        c.DataInclusao.Should().Be(incluido.DataInclusao);
        c.IdUsuarioAlteracao.Should().Be(8);
        c.DataAlteracao.Should().NotBeNull();
        Filiais().Single().IdUsuarioInclusao.Should().Be(Usuario);
    }

    [Fact]
    public async Task Gravacao_LevaOsCamposParaAsTresTabelas()
    {
        Par(ParUsaProjeto, "True");
        _projetos.Setup(p => p.TipoAsync(70, FilialLogada, It.IsAny<CancellationToken>())).ReturnsAsync(34);

        var c = await GravarClienteAsync(new SalvarClienteDto
        {
            IdCategoria = 2, IdClienteConceito = 5, CodigoAlternativo = "ALT", InscricaoProdutor = "IPR", Ativo = false,
            IdAreaVenda = 20, IdRotaVenda = 10, IdRotaEntrega = 11, IdRotaCobranca = 11, IdProjetos = 70, IdPortador = 30,
            IdCondicaoPagamento = 57, IdMeioPublicidade = 40, IdTipoFrete = 19, EnviarCNDNFe = true,
            ObrigatorioReceberPedidoCompraB2B = true, IdDiaSemanaCobranca = 164, ItemFinanceiroPadrao = false, IdImovel = 545,
            ValorAluguel = 900m, TipoOutraReceita = "Pensão", ValorOutraReceita = 300m, LocalTrabalho = "Firma",
            TelefoneTrabalho = "1133334444", Profissao = "Pedreiro", DataAdmissao = new DateTime(2020, 1, 2), RendaMensal = 2500m,
        });

        c.IdCategoria.Should().Be(2);
        c.IdClienteConceito.Should().Be(5);
        c.CodigoAlternativo.Should().Be("ALT");
        c.Ativo.Should().BeFalse();
        c.IdTipoFrete.Should().Be(19);
        c.IdDiaSemanaCobranca.Should().Be(164);
        c.IdImovel.Should().Be(545);
        c.ItemFinanceiroPadrao.Should().BeFalse();
        c.ValorOutraReceita.Should().Be(300m);
        c.RendaMensal.Should().Be(2500m);

        var f = Filiais().Single();
        (f.IdAreaVenda, f.IdRotaVenda, f.IdRotaEntrega, f.IdRotaCobranca, f.IdProjetos, f.IdPortador)
            .Should().Be((20, 10, 11, 11, 70, 30));
        var e = Empresas().Single();
        (e.IdCondicaoPagamento, e.IdMeioPublicidade).Should().Be((57, 40));
    }

    // ── CL-02 (PAR-10) ──

    [Fact]
    public async Task CL02_Par10Informado_ClienteNovoComOConceitoPadrao()
    {
        Par(ParConceitoPadrao, "6");

        (await GravarClienteAsync()).IdClienteConceito.Should().Be(6);
        (await Svc().ObterAsync(0)).IdClienteConceito.Should().Be(6);
    }

    [Fact]
    public async Task CL02_Par10Ausente_ClienteNovoSemConceito()
    {
        Par(ParConceitoPadrao, null);

        (await GravarClienteAsync()).IdClienteConceito.Should().BeNull();
        (await Svc().ObterAsync(0)).IdClienteConceito.Should().BeNull();
    }

    [Fact]
    public async Task CL02_NivelPerfilAindaNaoLido_ValeSemValor()
    {
        ParPerfilNaoSuportado(ParConceitoPadrao);
        ParPerfilNaoSuportado(ParBloquearTrocarConceito);

        var d = await Svc().ObterAsync(0);

        d.IdClienteConceito.Should().BeNull();
        d.ConceitoTravado.Should().BeFalse();
    }

    // ── CL-03 / CL-D6 (PAR-04) ──

    [Fact]
    public async Task CL03_Par04Ligado_InclusaoFicaComOConceitoDoPar10()
    {
        Par(ParBloquearTrocarConceito, "True");
        Par(ParConceitoPadrao, "6");

        (await GravarClienteAsync(new SalvarClienteDto { IdClienteConceito = 5 })).IdClienteConceito.Should().Be(6);
        (await Svc().ObterAsync(Id)).ConceitoTravado.Should().BeTrue();
    }

    [Fact]
    public async Task CL03_Par04Ligado_AlteracaoRecusaTrocarOConceito()
    {
        Par(ParConceitoPadrao, "6");
        await GravarClienteAsync();
        Par(ParBloquearTrocarConceito, "True");

        var erros = await Svc().SincronizarAsync(Id, true, new SalvarClienteDto { IdClienteConceito = 5 });

        erros.Should().ContainSingle(e => e.Mensagem == MsgConceitoTravado);
        _context.ChangeTracker.Clear();
        (await GravarClienteAsync(new SalvarClienteDto { IdClienteConceito = 6, Profissao = "X" })).Profissao.Should().Be("X");
    }

    [Fact]
    public async Task CL03_Par04Desligado_ConceitoLivre()
    {
        Par(ParBloquearTrocarConceito, "False");
        await GravarClienteAsync(new SalvarClienteDto { IdClienteConceito = 5 });

        (await GravarClienteAsync(new SalvarClienteDto { IdClienteConceito = 6 })).IdClienteConceito.Should().Be(6);
        (await Svc().ObterAsync(Id)).ConceitoTravado.Should().BeFalse();
    }

    // ── CL-04 (PAR-19) ──

    [Fact]
    public async Task CL04_Par19Ligado_ClienteNovoEmTodasAsFiliaisAtivasDaEmpresa()
    {
        Par(ParDisponibilizarClienteFilial, "True");

        await GravarClienteAsync(new SalvarClienteDto { IdRotaVenda = 10 });

        var f = Filiais();
        f.Select(x => x.IdFilial).Should().Equal(FilialLogada, 2);
        f[0].IdRotaVenda.Should().Be(10);
        f[1].IdRotaVenda.Should().BeNull(); // as outras filiais vão com os padrões (InstanciarClienteFilial)
        f[1].IdProcessoOrigem.Should().Be((int)ProcessoOrigem.ClienteFilial);
    }

    [Fact]
    public async Task CL04_Par19Desligado_SoAFilialLogada()
    {
        Par(ParDisponibilizarClienteFilial, "False");

        await GravarClienteAsync();

        Filiais().Select(x => x.IdFilial).Should().Equal(FilialLogada);
    }

    [Fact]
    public async Task CL04_Par19Ligado_AlteracaoNaoIncluiFiliais()
    {
        await GravarClienteAsync();
        Par(ParDisponibilizarClienteFilial, "True");

        await GravarClienteAsync(new SalvarClienteDto { Profissao = "X" });

        Filiais().Select(x => x.IdFilial).Should().Equal(FilialLogada);
    }

    // ── CL-D3 ──

    [Fact]
    public async Task CLD3_ClienteGravadoSemNenhumaFilial_CriaAFilialEAEmpresaLogadas()
    {
        _context.Clientes.Add(ClienteNovo(Id));
        _context.SaveChanges();
        _context.ChangeTracker.Clear();

        await GravarClienteAsync(new SalvarClienteDto { IdPortador = 30, IdMeioPublicidade = 40 });

        Filiais().Single().IdPortador.Should().Be(30);
        Empresas().Single().IdMeioPublicidade.Should().Be(40);
    }

    [Fact]
    public async Task CLD3_ClienteSoComOutraFilial_CamposDaFilialTravadosComAviso()
    {
        _context.Clientes.Add(ClienteNovo(Id));
        _context.ClientesFilial.Add(new ClienteFilial { IdCliente = Id, IdFilial = 2, IdRotaVenda = 12 });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();

        var d = await Svc().ObterAsync(Id);
        d.FilialEditavel.Should().BeFalse();
        d.AvisoFilial.Should().Be(MsgFilialIndisponivel);

        await GravarClienteAsync(new SalvarClienteDto { IdRotaVenda = 10 });
        var f = Filiais().Should().ContainSingle().Subject;
        f.IdFilial.Should().Be(2);
        f.IdRotaVenda.Should().Be(12);
    }

    // ── CL-06 ──

    [Fact]
    public void CL06_RotaDeVenda_PreencheEntregaECobrancaVazias()
    {
        var f = new ClienteFilial { IdRotaVenda = 10, IdRotaEntrega = 11 };
        AplicarRotasPadrao(f, null, null);
        (f.IdRotaVenda, f.IdRotaEntrega, f.IdRotaCobranca).Should().Be((10, 11, 10));
    }

    [Fact]
    public void CL06_RotaDeCobranca_PreencheVendaEEntregaVazias()
    {
        var f = new ClienteFilial { IdRotaCobranca = 11 };
        AplicarRotasPadrao(f, null, null);
        (f.IdRotaVenda, f.IdRotaEntrega, f.IdRotaCobranca).Should().Be((11, 11, 11));
    }

    [Fact]
    public void CL06_RotaQueNaoMudou_NaoPreencheNada()
    {
        var f = new ClienteFilial { IdRotaVenda = 10 };
        AplicarRotasPadrao(f, 10, null);
        (f.IdRotaEntrega, f.IdRotaCobranca).Should().Be(((int?)null, (int?)null));
    }

    [Fact]
    public async Task CL06_NaGravacao()
    {
        await GravarClienteAsync(new SalvarClienteDto { IdRotaVenda = 10 });
        var f = Filiais().Single();
        (f.IdRotaEntrega, f.IdRotaCobranca).Should().Be((10, 10));
    }

    [Fact]
    public async Task CL06_RotaDeOutraFilial_Recusada()
    {
        var erros = await Svc().SincronizarAsync(Id, true, new SalvarClienteDto { IdRotaVenda = 12 });
        erros.Should().ContainSingle(e => e.Mensagem == CadastroRegras.MsgNaoCadastrado("Rota de venda"));
    }

    // ── CL-07 ──

    [Theory]
    [InlineData(57)]
    [InlineData(101)]
    public async Task CL07_CondicaoDeRecebimentoOuAmbas_Aceita(int condicao)
    {
        await GravarClienteAsync(new SalvarClienteDto { IdCondicaoPagamento = condicao });
        Empresas().Single().IdCondicaoPagamento.Should().Be(condicao);
    }

    [Fact]
    public async Task CL07_CondicaoDePagamento_Recusada()
    {
        var erros = await Svc().SincronizarAsync(Id, true, new SalvarClienteDto { IdCondicaoPagamento = 56 });
        erros.Should().ContainSingle(e => e.Mensagem == MsgCondicaoPagamento);
    }

    // ── CL-08 (PAR-58) ──

    [Fact]
    public async Task CL08_Par58Ligado_ProjetoSinteticoRecusado()
    {
        Par(ParUsaProjeto, "True");
        _projetos.Setup(p => p.TipoAsync(71, FilialLogada, It.IsAny<CancellationToken>())).ReturnsAsync(33);

        var erros = await Svc().SincronizarAsync(Id, true, new SalvarClienteDto { IdProjetos = 71 });

        erros.Should().ContainSingle(e => e.Mensagem == MsgProjetoSintetico);
        (await Svc().ObterAsync(0)).UsaProjeto.Should().BeTrue();
    }

    [Fact]
    public async Task CL08_Par58Ligado_ProjetoQueNaoExisteRecusado()
    {
        Par(ParUsaProjeto, "True");

        var erros = await Svc().SincronizarAsync(Id, true, new SalvarClienteDto { IdProjetos = 99 });

        erros.Should().ContainSingle(e => e.Mensagem == CadastroRegras.MsgNaoCadastrado("Projeto"));
    }

    [Fact]
    public async Task CL08_Par58Desligado_ProjetoGravadoFica()
    {
        await GravarClienteAsync();
        _context.ClientesFilial.Single().IdProjetos = 70;
        _context.SaveChanges();
        _context.ChangeTracker.Clear();
        Par(ParUsaProjeto, "False");

        await GravarClienteAsync(new SalvarClienteDto { IdProjetos = null });

        Filiais().Single().IdProjetos.Should().Be(70);
        (await Svc().ObterAsync(Id)).UsaProjeto.Should().BeFalse();
        _projetos.VerifyNoOtherCalls();
    }

    // ── CL-11 ──

    [Fact]
    public async Task CL11_CategoriaSintetica_Recusada()
    {
        var erros = await Svc().SincronizarAsync(Id, true, new SalvarClienteDto { IdCategoria = 1 });
        erros.Should().ContainSingle(e => e.Mensagem == MsgCategoriaSintetica);
    }

    // ── CL-12 ──

    [Fact]
    public async Task CL12_PapelDesmarcado_ExcluiOClienteEAsLinhasFilhas()
    {
        Par(ParDisponibilizarClienteFilial, "True");
        await GravarClienteAsync();

        (await Svc().SincronizarAsync(Id, false, null)).Should().BeEmpty();

        _context.ChangeTracker.Clear();
        _context.Clientes.Any(c => c.IdCliente == Id).Should().BeFalse();
        Filiais().Should().BeEmpty();
        Empresas().Should().BeEmpty();
    }

    // ── CL-D4 (Regra 19) ──

    [Theory]
    [InlineData(164, null, null)]  // tipo frete com código do grupo 163
    [InlineData(null, 19, null)]   // dia cobrança com código do grupo 18
    [InlineData(null, null, 164)]  // imóvel com código do grupo 163
    public async Task CLD4_CodigoForaDoGrupo_Recusado(int? frete, int? dia, int? imovel)
    {
        var erros = await Svc().SincronizarAsync(Id, true,
            new SalvarClienteDto { IdTipoFrete = frete, IdDiaSemanaCobranca = dia, IdImovel = imovel });

        erros.Should().ContainSingle(e => e.Mensagem.StartsWith("Código de "));
    }

    [Fact]
    public async Task CLD4_NaoInformado_GravaComoOBanco()
    {
        var c = await GravarClienteAsync(new SalvarClienteDto { IdImovel = 0, IdDiaSemanaCobranca = null, IdTipoFrete = 0 });

        (c.IdImovel, c.IdDiaSemanaCobranca, c.IdTipoFrete).Should().Be((0, 0, (int?)null));
        var d = await Svc().ObterAsync(Id);
        (d.IdImovel, d.IdDiaSemanaCobranca, d.IdTipoFrete).Should().Be(((int?)null, (int?)null, (int?)null));
    }

    // ── CL-D8 ──

    [Fact]
    public async Task CLD8_ComissionadoGravadoFica()
    {
        await GravarClienteAsync();
        _context.ClientesFilial.Single().IdComissionado = 9;
        _context.SaveChanges();
        _context.ChangeTracker.Clear();

        await GravarClienteAsync(new SalvarClienteDto { Profissao = "X" });

        Filiais().Single().IdComissionado.Should().Be(9);
        (await Svc().ObterAsync(Id)).IdComissionado.Should().Be(9);
    }

    // ── Guardas técnicas ──

    [Fact]
    public async Task TextoMaiorQueAColuna_Recusado()
    {
        var erros = await Svc().SincronizarAsync(Id, true, new SalvarClienteDto { TelefoneTrabalho = "123456789012" });
        erros.Should().ContainSingle(e => e.Mensagem == CadastroRegras.MsgTamanho("Telefone de trabalho", 11));
    }

    [Fact]
    public async Task FkQueNaoExiste_Recusada()
    {
        var erros = await Svc().SincronizarAsync(Id, true, new SalvarClienteDto { IdMeioPublicidade = 99, IdAreaVenda = 99, IdPortador = 99 });
        erros.Should().HaveCount(3);
    }

    [Fact]
    public async Task Obter_ClienteNovo_DevolveOsPadroes()
    {
        var d = await Svc().ObterAsync(0);

        d.Existe.Should().BeFalse();
        d.Ativo.Should().BeTrue();
        d.ItemFinanceiroPadrao.Should().BeTrue();
        d.FilialEditavel.Should().BeTrue();
        d.AvisoFilial.Should().BeNull();
    }
}
