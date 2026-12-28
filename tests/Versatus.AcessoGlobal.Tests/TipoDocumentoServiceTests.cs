using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// E5-T09b0b — Tipo de documento: VAL-TD-01..06, OP-TD-01..04, TD-B1 (sequencial do tipo), TD-D1 (em uso),
/// TD-D2 (sequencial iniciado) e as consultas da tela (spec docs/spec_ftipodocumento.md).
/// </summary>
public class TipoDocumentoServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly Mock<IGeradorSequencial> _sequencial = new();
    private readonly Mock<ISequencialManutencao> _manutencao = new();
    private readonly Mock<IContextoExecucao> _contexto = new();
    private readonly Mock<ITabelaReferencias> _referencias = new();
    private readonly TipoDocumentoService _service;
    private int _proximoId = 27;

    public TipoDocumentoServiceTests()
    {
        _connection = new SqliteConnection("Filename=:memory:");
        _connection.Open();

        _context = new AcessoGlobalDbContext(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _read = new AcessoGlobalReadDbContext(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>().UseSqlite(_connection).Options);

        // Recorte do GLOTIPOENUMERADO do banco de dev (pai 465), na ORDEM do banco
        _context.TiposEnumerados.AddRange(
            new TipoEnumerado { IdTipoEnumerado = 465, IdTipoEnumeradoPai = null, Descricao = "Disponibilidade tipo documento financeiro", Ordem = 0 },
            new TipoEnumerado { IdTipoEnumerado = 466, IdTipoEnumeradoPai = 465, Descricao = "Receber", Ordem = 1 },
            new TipoEnumerado { IdTipoEnumerado = 467, IdTipoEnumeradoPai = 465, Descricao = "Pagar", Ordem = 2 },
            new TipoEnumerado { IdTipoEnumerado = 1193, IdTipoEnumeradoPai = 465, Descricao = "Movimento de cartão", Ordem = 3 },
            new TipoEnumerado { IdTipoEnumerado = 468, IdTipoEnumeradoPai = 465, Descricao = "Ambos", Ordem = 4 },
            new TipoEnumerado { IdTipoEnumerado = 130, IdTipoEnumeradoPai = 129, Descricao = "Venda", Ordem = 1 });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();

        _contexto.Setup(c => c.IdUsuario).Returns(7);
        _sequencial.Setup(s => s.ProximoAsync("TipoDocumento", SequencialTipo.Geral, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => _proximoId++);

        _service = new TipoDocumentoService(_context, _read, _sequencial.Object, _manutencao.Object, _contexto.Object, _referencias.Object);
    }

    public void Dispose()
    {
        _read.Dispose();
        _context.Dispose();
        _connection.Dispose();
    }

    private static SalvarTipoDocumentoDto Dto(string descricao = "Duplicata", string sigla = "DUP", bool sequencial = false,
        int disponibilidade = 468, bool ativo = true) => new(descricao, sigla, ativo, sequencial, disponibilidade);

    private async Task SemearAsync(int id, string descricao, string sigla, bool sequencial = false, int disponibilidade = 468,
        bool ativo = true)
    {
        _context.TiposDocumento.Add(new TipoDocumento
        {
            IdTipoDocumento = id, Descricao = descricao, SiglaDocumento = sigla, Sequencial = sequencial,
            IdDisponibilidade = disponibilidade, Ativo = ativo,
            IdUsuarioInclusao = 1, DataInclusao = new DateTime(2026, 1, 5), HoraInclusao = new DateTime(2026, 1, 5, 10, 0, 0),
        });
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
    }

    // ---------- VAL-TD-01..05 ----------

    [Fact]
    public async Task VAL_TD_01_DescricaoVazia_Recusa()
    {
        var r = await _service.CriarAsync(Dto(descricao: " "));
        Assert.False(r.IsSuccess);
        Assert.Contains(r.Errors, e => e.Campo == "Descricao" && e.Mensagem == TipoDocumentoService.MsgDescricaoObrigatoria);
    }

    [Fact]
    public async Task VAL_TD_02_DescricaoComMaisDe100_Recusa()
    {
        var r = await _service.CriarAsync(Dto(descricao: new string('a', 101)));
        Assert.Contains(r.Errors, e => e.Mensagem == TipoDocumentoService.MsgDescricaoTamanho);
    }

    [Fact]
    public async Task VAL_TD_03_SiglaVazia_Recusa()
    {
        var r = await _service.CriarAsync(Dto(sigla: ""));
        Assert.Contains(r.Errors, e => e.Campo == "SiglaDocumento" && e.Mensagem == TipoDocumentoService.MsgSiglaObrigatoria);
    }

    [Fact]
    public async Task VAL_TD_04_SiglaComMaisDe5_Recusa()
    {
        var r = await _service.CriarAsync(Dto(sigla: "ABCDEF"));
        Assert.Contains(r.Errors, e => e.Mensagem == TipoDocumentoService.MsgSiglaTamanho);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(465)]
    [InlineData(130)]
    [InlineData(469)]
    public async Task VAL_TD_05_DisponibilidadeForaDoEnumerado465_Recusa(int codigo)
    {
        var r = await _service.CriarAsync(Dto(disponibilidade: codigo));
        Assert.Contains(r.Errors, e => e.Campo == "IdDisponibilidade" && e.Mensagem == TipoDocumentoService.MsgDisponibilidadeInvalida);
        Assert.Empty(await _read.TiposDocumento.ToListAsync());
    }

    [Theory]
    [InlineData(466)]
    [InlineData(467)]
    [InlineData(468)]
    [InlineData(1193)]
    public async Task VAL_TD_05_OsQuatroCodigosDoBanco_Passam(int codigo)
    {
        var r = await _service.CriarAsync(Dto(disponibilidade: codigo));
        Assert.True(r.IsSuccess);
        Assert.Equal(codigo, r.Value!.IdDisponibilidade);
    }

    // ---------- OP-TD-01 ----------

    [Fact]
    public async Task OP_TD_01_Inclusao_IdPeloSequencialEAuditoria()
    {
        var r = await _service.CriarAsync(Dto());

        Assert.True(r.IsSuccess);
        Assert.Equal(27, r.Value!.IdTipoDocumento);
        Assert.Equal("Ambos", r.Value.DescricaoDisponibilidade);
        var gravado = await _read.TiposDocumento.AsNoTracking().SingleAsync();
        Assert.Equal(7, gravado.IdUsuarioInclusao);
        Assert.NotNull(gravado.DataInclusao);
        Assert.NotNull(gravado.HoraInclusao);
        Assert.Null(gravado.IdUsuarioAlteracao);
    }

    [Fact]
    public async Task OP_TD_01_InclusaoComGerarSequencial_CriaDocumentoIdTipoFilial()
    {
        var r = await _service.CriarAsync(Dto(sequencial: true));

        Assert.True(r.IsSuccess);
        _manutencao.Verify(m => m.GarantirAsync("Documento27", SequencialTipo.Filial, It.IsAny<CancellationToken>()), Times.Once);
        _manutencao.Verify(m => m.RemoverAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task OP_TD_01_InclusaoSemGerarSequencial_SoConfereARemocao()
    {
        await _service.CriarAsync(Dto(sequencial: false));

        _manutencao.Verify(m => m.GarantirAsync(It.IsAny<string>(), It.IsAny<SequencialTipo>(), It.IsAny<CancellationToken>()), Times.Never);
        _manutencao.Verify(m => m.RemoverAsync("Documento27", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task OP_TD_01_FalhaNoSequencial_DesfazAInclusao()
    {
        _manutencao.Setup(m => m.GarantirAsync(It.IsAny<string>(), It.IsAny<SequencialTipo>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("falha"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CriarAsync(Dto(sequencial: true)));
        _context.ChangeTracker.Clear();
        Assert.Empty(await _read.TiposDocumento.ToListAsync());
    }

    // ---------- OP-TD-02 ----------

    [Fact]
    public async Task OP_TD_02_Alteracao_AuditoriaDeAlteracao()
    {
        await SemearAsync(9, "Duplicata", "DUP");

        var r = await _service.AtualizarAsync(9, Dto("Duplicata mercantil", "DM"));

        Assert.True(r.IsSuccess);
        var gravado = await _read.TiposDocumento.AsNoTracking().SingleAsync();
        Assert.Equal("Duplicata mercantil", gravado.Descricao);
        Assert.Equal("DM", gravado.SiglaDocumento);
        Assert.Equal(1, gravado.IdUsuarioInclusao);
        Assert.Equal(7, gravado.IdUsuarioAlteracao);
        Assert.NotNull(gravado.HoraAlteracao);
    }

    [Fact]
    public async Task OP_TD_02_LigarOSequencial_GaranteALinha()
    {
        await SemearAsync(9, "Duplicata", "DUP");

        await _service.AtualizarAsync(9, Dto(sequencial: true));

        _manutencao.Verify(m => m.GarantirAsync("Documento9", SequencialTipo.Filial, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task OP_TD_02_DesligarOSequencialNaoIniciado_RemoveALinha()
    {
        await SemearAsync(7, "Documento (autonumerado)", "DOC", sequencial: true);
        _manutencao.Setup(m => m.IniciadoAsync("Documento7", It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var r = await _service.AtualizarAsync(7, Dto(sequencial: false));

        Assert.True(r.IsSuccess);
        _manutencao.Verify(m => m.RemoverAsync("Documento7", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task OP_TD_02_IdInexistente_Recusa()
    {
        var r = await _service.AtualizarAsync(99, Dto());
        Assert.False(r.IsSuccess);
        Assert.Equal("IdTipoDocumento", r.Errors[0].Campo);
    }

    // ---------- VAL-TD-06 (TD-D2) ----------

    [Fact]
    public async Task VAL_TD_06_DesligarSequencialIniciado_Recusa()
    {
        await SemearAsync(7, "Documento (autonumerado)", "DOC", sequencial: true);
        _manutencao.Setup(m => m.IniciadoAsync("Documento7", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var r = await _service.AtualizarAsync(7, Dto(sequencial: false));

        Assert.False(r.IsSuccess);
        Assert.Equal(TipoDocumentoService.MsgSequencialIniciado, r.Errors[0].Mensagem);
        _manutencao.Verify(m => m.RemoverAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.True((await _read.TiposDocumento.AsNoTracking().SingleAsync()).Sequencial);
    }

    [Fact]
    public async Task VAL_TD_06_ManterLigadoComSequencialIniciado_Passa()
    {
        await SemearAsync(7, "Documento (autonumerado)", "DOC", sequencial: true);
        _manutencao.Setup(m => m.IniciadoAsync("Documento7", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var r = await _service.AtualizarAsync(7, Dto("Documento", "DOC", sequencial: true));

        Assert.True(r.IsSuccess);
        Assert.True(r.Value!.SequencialIniciado);
    }

    // ---------- OP-TD-03 (TD-D1) ----------

    [Fact]
    public async Task OP_TD_03_Exclusao_RemoveOSequencialEOTipo()
    {
        await SemearAsync(9, "Duplicata", "DUP", sequencial: true);

        var r = await _service.ExcluirAsync(9);

        Assert.True(r.IsSuccess);
        _manutencao.Verify(m => m.RemoverAsync("Documento9", It.IsAny<CancellationToken>()), Times.Once);
        Assert.Empty(await _read.TiposDocumento.ToListAsync());
    }

    [Fact]
    public async Task OP_TD_03_TipoEmUso_RecusaSemApagarNada()
    {
        await SemearAsync(9, "Duplicata", "DUP");
        _referencias.Setup(r => r.EmUsoAsync("GLOTIPODOCUMENTO", 9, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var r = await _service.ExcluirAsync(9);

        Assert.False(r.IsSuccess);
        Assert.Equal(TipoDocumentoService.MsgEmUso, r.Errors[0].Mensagem);
        _manutencao.Verify(m => m.RemoverAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.Single(await _read.TiposDocumento.ToListAsync());
    }

    [Fact]
    public async Task OP_TD_03_IdInexistente_Recusa()
    {
        var r = await _service.ExcluirAsync(99);
        Assert.False(r.IsSuccess);
    }

    // ---------- OP-TD-04 ----------

    [Fact]
    public async Task OP_TD_04_SequencialIniciado_SoComOFlagLigado()
    {
        await SemearAsync(1, "Nota fiscal de Entrada", "NFE", sequencial: false);
        await SemearAsync(7, "Documento (autonumerado)", "DOC", sequencial: true);
        _manutencao.Setup(m => m.IniciadoAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        Assert.False((await _service.ObterPorIdAsync(1))!.SequencialIniciado);
        Assert.True((await _service.ObterPorIdAsync(7))!.SequencialIniciado);
        _manutencao.Verify(m => m.IniciadoAsync("Documento1", It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void NomeSequencial_EIgualAoDoDocumentoFinanceiro()
    {
        Assert.Equal("Documento7", TipoDocumentoService.NomeSequencial(7));
    }

    // ---------- consultas ----------

    [Fact]
    public async Task Disponibilidades_PelaOrdemDoBanco()
    {
        var lista = await _service.ListarDisponibilidadesAsync();
        Assert.Equal(new[] { 466, 467, 1193, 468 }, lista.Select(d => d.IdDisponibilidade));
        Assert.Equal("Movimento de cartão", lista[2].Descricao);
    }

    [Fact]
    public async Task Paginado_FiltraPorTextoDisponibilidadeEAtivo()
    {
        await SemearAsync(1, "Nota fiscal de Entrada", "NFE", disponibilidade: 467);
        await SemearAsync(2, "Nota Fiscal Saida", "NFS", disponibilidade: 466);
        await SemearAsync(9, "Duplicata", "DUP", ativo: false);

        Assert.Equal(2, (await _service.ListarPaginadoAsync(1, 10, "Nota", null, null)).Total);
        Assert.Equal(1, (await _service.ListarPaginadoAsync(1, 10, "DUP", null, null)).Total);
        Assert.Equal(2, (await _service.ListarPaginadoAsync(1, 10, null, null, 466)).Items.Single().IdTipoDocumento);
        Assert.Equal(2, (await _service.ListarPaginadoAsync(1, 10, null, true, null)).Total);
        var pagina = await _service.ListarPaginadoAsync(2, 2, null, null, null);
        Assert.Equal(3, pagina.Total);
        Assert.Single(pagina.Items);
    }

    [Fact]
    public async Task Lookup_SoAtivos_FiltraDisponibilidades()
    {
        await SemearAsync(1, "Nota fiscal de Entrada", "NFE", disponibilidade: 467);
        await SemearAsync(2, "Nota Fiscal Saida", "NFS", disponibilidade: 466);
        await SemearAsync(3, "Pedido", "PED", disponibilidade: 468);
        await SemearAsync(9, "Duplicata", "DUP", ativo: false);

        var receber = await _service.LookupAsync(null, new[] { 466, 468 });
        Assert.Equal(new[] { 2, 3 }, receber.Select(t => t.IdTipoDocumento).OrderBy(i => i));
        Assert.DoesNotContain(await _service.LookupAsync(null, null), t => t.IdTipoDocumento == 9);
        Assert.Single(await _service.LookupAsync("1", null));
    }
}
