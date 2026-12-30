using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.AcessoGlobal.Domain.Commercial;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// spec docs/spec_cadastros_cliente_grade.md v1.0 — Conceito do cliente (E9: tipos de forma de pagamento), Tipo de bem,
/// Meio de publicidade, Área de venda (comissionado, CG-D2), Rota e Portador (por filial).
/// </summary>
public class CadastrosClienteGradeTests : IDisposable
{
    private const int Filial = 3;
    private readonly SqliteConnection _connection;
    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly Mock<IGeradorSequencial> _sequencial = new();
    private readonly Mock<IContextoExecucao> _contexto = new();
    private readonly Mock<IViolacaoChaveEstrangeira> _fk = new();
    private readonly Mock<IComissionadoConsulta> _comissionados = new();

    public CadastrosClienteGradeTests()
    {
        _connection = new SqliteConnection("Filename=:memory:");
        _connection.Open();
        _context = new AcessoGlobalDbContext(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _read = new AcessoGlobalReadDbContext(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>().UseSqlite(_connection).Options);

        _contexto.Setup(c => c.IdUsuario).Returns(7);
        _contexto.Setup(c => c.IdFilial).Returns(Filial);
        foreach (var (nome, tipo, n) in new[]
                 {
                     ("ClienteConceito", SequencialTipo.Geral, 10), ("TipoBem", SequencialTipo.Geral, 20),
                     ("MeioPublicidade", SequencialTipo.Geral, 30), ("AreaVenda", SequencialTipo.Filial, 40),
                     ("Rota", SequencialTipo.Filial, 50), ("Portador", SequencialTipo.Filial, 60),
                 })
            _sequencial.Setup(s => s.ProximoAsync(nome, tipo, It.IsAny<CancellationToken>())).ReturnsAsync(n);
        _comissionados.Setup(c => c.ExisteAsync(5, Filial, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _comissionados.Setup(c => c.NomesAsync(Filial, It.IsAny<IEnumerable<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<int, string> { [5] = "Vendedor Cinco" });

        _context.TiposEnumerados.AddRange(
            new TipoEnumerado { IdTipoEnumerado = 121, Descricao = "FormaPagtoTipo" },
            new TipoEnumerado { IdTipoEnumerado = 122, IdTipoEnumeradoPai = 121, Descricao = "Dinheiro" },
            new TipoEnumerado { IdTipoEnumerado = 124, IdTipoEnumeradoPai = 121, Descricao = "Cheque cliente" },
            new TipoEnumerado { IdTipoEnumerado = 1962, IdTipoEnumeradoPai = 121, Descricao = "Pix estático" },
            new TipoEnumerado { IdTipoEnumerado = 920, Descricao = "Outro pai" });
        // Rota de outra filial, com o mesmo id: não aparece nem pode ser alterada da filial logada (CG-D2).
        _context.Rotas.Add(new Rota { IdRota = 1, IdFilial = 9, Descricao = "Outra filial" });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();
    }

    public void Dispose()
    {
        _read.Dispose();
        _context.Dispose();
        _connection.Dispose();
    }

    private ClienteConceitoService Conceito() => new(_context, _read, _sequencial.Object, _contexto.Object, _fk.Object);
    private TipoBemService TipoBem() => new(_context, _read, _sequencial.Object, _contexto.Object, _fk.Object);
    private MeioPublicidadeService Meio() => new(_context, _read, _sequencial.Object, _contexto.Object, _fk.Object);
    private AreaVendaService Area() => new(_context, _read, _sequencial.Object, _contexto.Object, _fk.Object, _comissionados.Object);
    private RotaService Rota() => new(_context, _read, _sequencial.Object, _contexto.Object, _fk.Object);
    private PortadorService Portador() => new(_context, _read, _sequencial.Object, _contexto.Object, _fk.Object);

    // ── Comuns ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task TipoBem_DescricaoObrigatoria_ETamanho30()
    {
        Assert.Equal("O campo Descrição é obrigatório", (await TipoBem().CriarAsync(new SalvarTipoBemDto(" ", true))).Errors[0].Mensagem);
        Assert.Equal("O campo Descrição deve ter no máximo 30 caracteres.",
            (await TipoBem().CriarAsync(new SalvarTipoBemDto(new string('a', 31), true))).Errors[0].Mensagem);
    }

    [Fact]
    public async Task TipoBem_Inclusao_SequencialGeralEAuditoria()
    {
        var r = await TipoBem().CriarAsync(new SalvarTipoBemDto("Imóvel", true));
        Assert.True(r.IsSuccess);
        Assert.Equal(20, r.Value!.IdTipoBem);
        Assert.Equal(7, r.Value.IdUsuarioInclusao);
        Assert.NotNull(r.Value.DataInclusao);

        var a = await TipoBem().AtualizarAsync(20, new SalvarTipoBemDto("Veículo", false));
        Assert.Equal("Veículo", a.Value!.Descricao);
        Assert.False(a.Value.Ativo);
        Assert.Equal(7, a.Value.IdUsuarioAlteracao);
        Assert.True((await TipoBem().ExcluirAsync(20)).IsSuccess);
    }

    [Fact]
    public async Task MeioPublicidade_Tamanho50_ELookupSoAtivos()
    {
        Assert.Equal("O campo Descrição deve ter no máximo 50 caracteres.",
            (await Meio().CriarAsync(new SalvarMeioPublicidadeDto(new string('a', 51), true))).Errors[0].Mensagem);
        await Meio().CriarAsync(new SalvarMeioPublicidadeDto("Rádio", false));
        Assert.Empty(await Meio().LookupAsync(null));
        Assert.Single(await Meio().LookupAsync("30")); // o código exato acha o inativo (valor já gravado)
        Assert.Empty(await Meio().LookupAsync("Rád"));
    }

    // ── Por filial (CG-D2) ────────────────────────────────────────────────────

    [Fact]
    public async Task Rota_SoAFilialLogada_ESequencialDaFilial()
    {
        var r = await Rota().CriarAsync(new SalvarRotaDto("Centro", true));
        Assert.Equal(50, r.Value!.IdRota);
        Assert.Equal(Filial, (await _read.Rotas.SingleAsync(x => x.IdRota == 50)).IdFilial);

        var lista = await Rota().ListarPaginadoAsync(1, 10, null, null);
        Assert.Equal(new[] { "Centro" }, lista.Items.Select(x => x.Descricao));
        Assert.Null(await Rota().ObterPorIdAsync(1));
        Assert.False((await Rota().AtualizarAsync(1, new SalvarRotaDto("X", true))).IsSuccess);
        Assert.False((await Rota().ExcluirAsync(1)).IsSuccess);
    }

    [Fact]
    public async Task Portador_ColunaNome_ComOTituloDescricao()
    {
        Assert.Equal("O campo Descrição é obrigatório", (await Portador().CriarAsync(new SalvarPortadorDto(null, true))).Errors[0].Mensagem);
        var r = await Portador().CriarAsync(new SalvarPortadorDto("Banco X", true));
        Assert.Equal("Banco X", r.Value!.Nome);
        Assert.Equal(60, r.Value.IdPortador);
    }

    [Fact]
    public async Task AreaVenda_Comissionado_OpcionalConferidoNaFilial()
    {
        Assert.True((await Area().CriarAsync(new SalvarAreaVendaDto("Norte", true, null))).IsSuccess);
        var recusa = await Area().AtualizarAsync(40, new SalvarAreaVendaDto("Norte", true, 99));
        Assert.Equal("O campo Comissionado informado não está cadastrado.", recusa.Errors[0].Mensagem);

        var ok = await Area().AtualizarAsync(40, new SalvarAreaVendaDto("Norte", true, 5));
        Assert.Equal(5, ok.Value!.IdComissionado);
        Assert.Equal("Vendedor Cinco", ok.Value.NomeComissionado);
        Assert.Equal("Vendedor Cinco", (await Area().ListarPaginadoAsync(1, 10, null, null)).Items.Single().NomeComissionado);
        Assert.Equal("O campo Descrição deve ter no máximo 100 caracteres.",
            (await Area().CriarAsync(new SalvarAreaVendaDto(new string('a', 101), true, null))).Errors[0].Mensagem);
    }

    // ── Conceito do cliente (E9) ──────────────────────────────────────────────

    [Fact]
    public async Task Conceito_TipoRepetido_MensagemDoLegado()
    {
        var r = await Conceito().CriarAsync(new SalvarClienteConceitoDto("Bom", true, new[] { 122, 124, 122 }));
        Assert.Equal(ClienteConceitoService.MsgTipoRepetido, r.Errors[0].Mensagem);
        Assert.Equal("Este tipo de forma de pagamento já foi informado.", r.Errors[0].Mensagem);
    }

    [Fact]
    public async Task Conceito_LimparItensVazios_ECodigoForaDoEnumerado()
    {
        var r = await Conceito().CriarAsync(new SalvarClienteConceitoDto("Bom", true, new[] { 0, 124, 0, 122 }));
        Assert.Equal(new[] { 122, 124 }, r.Value!.TiposFormaPagamento);

        var fora = await Conceito().AtualizarAsync(10, new SalvarClienteConceitoDto("Bom", true, new[] { 920 }));
        Assert.Equal("Código de tipo de forma de pagamento inválido: 920.", fora.Errors[0].Mensagem);
    }

    [Fact]
    public async Task Conceito_AlterarTrocaALista_EExcluirLevaOsTipos()
    {
        await Conceito().CriarAsync(new SalvarClienteConceitoDto("Bom", true, new[] { 122, 124 }));
        _context.ChangeTracker.Clear();
        var a = await Conceito().AtualizarAsync(10, new SalvarClienteConceitoDto("Ótimo", true, new[] { 124, 1962 }));
        Assert.Equal(new[] { 124, 1962 }, a.Value!.TiposFormaPagamento);
        _context.ChangeTracker.Clear();
        Assert.Equal(new[] { 124, 1962 }, (await Conceito().ObterPorIdAsync(10))!.TiposFormaPagamento);

        _context.ChangeTracker.Clear();
        Assert.True((await Conceito().ExcluirAsync(10)).IsSuccess);
        Assert.Empty(await _read.ClientesConceitoTipoFormaPagamento.ToListAsync());
    }

    [Fact]
    public async Task Conceito_SemTipos_Grava()
    {
        var r = await Conceito().CriarAsync(new SalvarClienteConceitoDto("Sem tipos", true, null));
        Assert.True(r.IsSuccess);
        Assert.Empty(r.Value!.TiposFormaPagamento);
    }
}
