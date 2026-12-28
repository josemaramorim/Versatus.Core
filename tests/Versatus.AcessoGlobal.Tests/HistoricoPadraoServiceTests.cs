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
/// E5-T09b0a — Histórico padrão: VAL-HP-01..04, OP-HP-01..03, HP-B1 (catálogo), HP-D1 (em uso), HP-D2 (frota)
/// e as consultas da tela (spec docs/spec_fhistoricopadrao.md).
/// </summary>
public class HistoricoPadraoServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AcessoGlobalDbContext _context;
    private readonly AcessoGlobalReadDbContext _read;
    private readonly Mock<IGeradorSequencial> _sequencial = new();
    private readonly Mock<IContextoExecucao> _contexto = new();
    private readonly Mock<IHistoricoPadraoReferencias> _referencias = new();
    private readonly HistoricoPadraoService _service;
    private int _proximoId = 48;

    public HistoricoPadraoServiceTests()
    {
        _connection = new SqliteConnection("Filename=:memory:");
        _connection.Open();

        _context = new AcessoGlobalDbContext(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _read = new AcessoGlobalReadDbContext(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>().UseSqlite(_connection).Options);

        // Recorte do GLOTIPOENUMERADO do banco de dev (pai 129), inclusive valores que o enum ProcessoOrigem não tem
        _context.TiposEnumerados.AddRange(
            new TipoEnumerado { IdTipoEnumerado = 0, IdTipoEnumeradoPai = null, Descricao = "Não informado", Ordem = 1 },
            new TipoEnumerado { IdTipoEnumerado = 129, IdTipoEnumeradoPai = null, Descricao = "Processo", Ordem = 1 },
            new TipoEnumerado { IdTipoEnumerado = 130, IdTipoEnumeradoPai = 129, Descricao = "Venda", Ordem = 1 },
            new TipoEnumerado { IdTipoEnumerado = 133, IdTipoEnumeradoPai = 129, Descricao = "Lançamento de documento pagar/receber", Ordem = 4 },
            new TipoEnumerado { IdTipoEnumerado = 196, IdTipoEnumeradoPai = 129, Descricao = "Lançamento caixa/banco", Ordem = 7 },
            new TipoEnumerado { IdTipoEnumerado = 294, IdTipoEnumeradoPai = 129, Descricao = "Reversao de documento financeiro", Ordem = 9 },
            new TipoEnumerado { IdTipoEnumerado = 723, IdTipoEnumeradoPai = 129, Descricao = "Projeção de fluxo de caixa", Ordem = 39 },
            new TipoEnumerado { IdTipoEnumerado = 5000, IdTipoEnumeradoPai = 7, Descricao = "Outro enumerado", Ordem = 1 });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();

        _contexto.Setup(c => c.IdUsuario).Returns(7);
        _sequencial.Setup(s => s.ProximoAsync("HistoricoPadrao", SequencialTipo.Geral, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => _proximoId++);

        _service = new HistoricoPadraoService(_context, _read, _sequencial.Object, _contexto.Object, _referencias.Object);
    }

    public void Dispose()
    {
        _read.Dispose();
        _context.Dispose();
        _connection.Dispose();
    }

    private static SalvarHistoricoPadraoDto Dto(string? texto, int? processo = 133, string descricao = "Contas a pagar") =>
        new(descricao, true, processo, texto);

    private async Task<HistoricoPadrao> SemearAsync(int id, string descricao, int? processo, string? texto, bool ativo = true)
    {
        var h = new HistoricoPadrao { IdHistoricoPadrao = id, Descricao = descricao, IdProcesso = processo, TextoPadrao = texto, Ativo = ativo,
            IdUsuarioInclusao = 1, DataInclusao = new DateTime(2026, 1, 5), HoraInclusao = new DateTime(2026, 1, 5, 10, 0, 0) };
        _context.HistoricosPadrao.Add(h);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        return h;
    }

    // ---------- VAL-HP-01 ----------

    [Fact]
    public async Task VAL_HP_01_MarcacaoQueNaoEDoProcesso_RecusaComAMensagemDoLegado()
    {
        var r = await _service.CriarAsync(Dto("Pago a {Entidade} em {DataLiquidacao}"));

        Assert.False(r.IsSuccess);
        Assert.Equal("A propriedade {DataLiquidacao} não é válida para a regra do Histórico Padrão.", r.Errors.Single().Mensagem);
        _sequencial.Verify(s => s.ProximoAsync(It.IsAny<string>(), It.IsAny<SequencialTipo>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task VAL_HP_01_ComparaSemDiferenciarMaiusculas()
    {
        var r = await _service.CriarAsync(Dto("Contas a pagar a {entidade} do {NUMERO}-{TipoDocumento}"));

        Assert.True(r.IsSuccess);
    }

    [Fact]
    public async Task VAL_HP_01_ProcessoZeroOuNulo_QualquerMarcacaoEInvalida()
    {
        var zero = await _service.CriarAsync(Dto("Pagamento a {Entidade}", 0));
        var nulo = await _service.CriarAsync(Dto("Pagamento a {Entidade}", null));

        Assert.Equal("A propriedade {Entidade} não é válida para a regra do Histórico Padrão.", zero.Errors.Single().Mensagem);
        Assert.Equal("A propriedade {Entidade} não é válida para a regra do Histórico Padrão.", nulo.Errors.Single().Mensagem);
    }

    [Fact]
    public async Task VAL_HP_01_TextoNuloOuSemMarcacao_Passa()
    {
        Assert.True((await _service.CriarAsync(Dto(null, 0))).IsSuccess);
        Assert.True((await _service.CriarAsync(Dto("Sangria de caixa", 0))).IsSuccess);
    }

    [Fact]
    public async Task VAL_HP_01_DuasInvalidas_ReportaSoAPrimeira()
    {
        var r = await _service.CriarAsync(Dto("{Folha} e {Competencia}", 196));

        Assert.Equal("A propriedade {Folha} não é válida para a regra do Histórico Padrão.", r.Errors.Single().Mensagem);
    }

    // ---------- VAL-HP-02 / 03 ----------

    [Fact]
    public async Task VAL_HP_02_DescricaoVazia_Recusa()
    {
        var r = await _service.CriarAsync(Dto("Texto", 0, descricao: " "));

        Assert.Equal("O campo Descrição é obrigatório", r.Errors.Single().Mensagem);
    }

    [Fact]
    public async Task VAL_HP_03_DescricaoAcimaDe100_Recusa()
    {
        var r = await _service.CriarAsync(Dto("Texto", 0, descricao: new string('a', 101)));

        Assert.Equal("A descrição deve ter no máximo 100 caracteres.", r.Errors.Single().Mensagem);
        Assert.True((await _service.CriarAsync(Dto("Texto", 0, descricao: new string('a', 100)))).IsSuccess);
    }

    // ---------- VAL-HP-04 (Regra 19) ----------

    [Fact]
    public async Task VAL_HP_04_ProcessoForaDoEnumerado129_Recusa()
    {
        var inexistente = await _service.CriarAsync(Dto(null, 9999));
        var deOutroPai = await _service.CriarAsync(Dto(null, 5000));

        Assert.Equal("Processo inválido.", inexistente.Errors.Single().Mensagem);
        Assert.Equal("Processo inválido.", deOutroPai.Errors.Single().Mensagem);
    }

    [Fact]
    public async Task VAL_HP_04_ProcessoQueSoExisteNoBanco_Aceita()
    {
        // 723 está no GLOTIPOENUMERADO mas não no enum ProcessoOrigem
        var r = await _service.CriarAsync(Dto("Projeção sem marcação", 723));

        Assert.True(r.IsSuccess);
        Assert.Equal(723, r.Value!.IdProcesso);
        Assert.Equal("Projeção de fluxo de caixa", r.Value.DescricaoProcesso);
    }

    // ---------- OP-HP-01 / 02 / 03 ----------

    [Fact]
    public async Task OP_HP_01_Inclusao_UsaOSequencialEAuditoriaDeInclusao()
    {
        var antes = DateTime.Now;
        var r = await _service.CriarAsync(new SalvarHistoricoPadraoDto("Débito em caixa", false, 196, "Debito no caixa {CaixaBanco}"));

        Assert.True(r.IsSuccess);
        var gravado = await _read.HistoricosPadrao.AsNoTracking().SingleAsync(h => h.IdHistoricoPadrao == 48);
        Assert.Equal("Débito em caixa", gravado.Descricao);
        Assert.False(gravado.Ativo);
        Assert.Equal(196, gravado.IdProcesso);
        Assert.Equal(7, gravado.IdUsuarioInclusao);
        Assert.Equal(antes.Date, gravado.DataInclusao);
        Assert.True(gravado.HoraInclusao >= antes.AddSeconds(-1));
        Assert.Null(gravado.IdUsuarioAlteracao);
        _sequencial.Verify(s => s.ProximoAsync("HistoricoPadrao", SequencialTipo.Geral, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task OP_HP_02_Alteracao_GravaAuditoriaDeAlteracaoEMantemADeInclusao()
    {
        await SemearAsync(20, "Debito em caixa", 196, "Debito no caixa {CaixaBanco}");

        var r = await _service.AtualizarAsync(20, new SalvarHistoricoPadraoDto("Débito no caixa", true, 196, "Debito {CaixaBanco} em {DataMovimento}"));

        Assert.True(r.IsSuccess);
        var gravado = await _read.HistoricosPadrao.AsNoTracking().SingleAsync(h => h.IdHistoricoPadrao == 20);
        Assert.Equal("Débito no caixa", gravado.Descricao);
        Assert.Equal("Debito {CaixaBanco} em {DataMovimento}", gravado.TextoPadrao);
        Assert.Equal(7, gravado.IdUsuarioAlteracao);
        Assert.Equal(DateTime.Today, gravado.DataAlteracao);
        Assert.Equal(1, gravado.IdUsuarioInclusao);
        Assert.Equal(new DateTime(2026, 1, 5), gravado.DataInclusao);
    }

    [Fact]
    public async Task OP_HP_02_AlteracaoComMarcacaoInvalida_NaoGrava()
    {
        await SemearAsync(20, "Debito em caixa", 196, "Debito no caixa {CaixaBanco}");

        var r = await _service.AtualizarAsync(20, Dto("Debito {Numero}", 196));

        Assert.Equal("A propriedade {Numero} não é válida para a regra do Histórico Padrão.", r.Errors.Single().Mensagem);
        var gravado = await _read.HistoricosPadrao.AsNoTracking().SingleAsync(h => h.IdHistoricoPadrao == 20);
        Assert.Equal("Debito no caixa {CaixaBanco}", gravado.TextoPadrao);
    }

    [Fact]
    public async Task OP_HP_02_AlteracaoDeIdInexistente_Recusa()
    {
        var r = await _service.AtualizarAsync(999, Dto(null, 0));

        Assert.Equal("Histórico padrão com ID 999 não encontrado.", r.Errors.Single().Mensagem);
    }

    [Fact]
    public async Task OP_HP_03_HP_D1_ExclusaoDeHistoricoEmUso_RecusaENaoExclui()
    {
        await SemearAsync(20, "Debito em caixa", 196, null);
        _referencias.Setup(r => r.EmUsoAsync(20, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var r = await _service.ExcluirAsync(20);

        Assert.Equal("Este histórico padrão está sendo usado e não pode ser excluído.", r.Errors.Single().Mensagem);
        Assert.True(await _read.HistoricosPadrao.AnyAsync(h => h.IdHistoricoPadrao == 20));
    }

    [Fact]
    public async Task OP_HP_03_ExclusaoDeHistoricoSemUso_Exclui()
    {
        await SemearAsync(20, "Debito em caixa", 196, null);
        _referencias.Setup(r => r.EmUsoAsync(20, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var r = await _service.ExcluirAsync(20);

        Assert.True(r.IsSuccess);
        Assert.False(await _read.HistoricosPadrao.AnyAsync(h => h.IdHistoricoPadrao == 20));
    }

    // ---------- Consultas da tela ----------

    [Fact]
    public async Task Processos_ZeroPrimeiroDepoisOsFilhosDo129PelaOrdemDoBanco_ComOsCamposDoCatalogo()
    {
        var processos = await _service.ListarProcessosAsync();

        Assert.Equal(new[] { 0, 130, 133, 196, 294, 723 }, processos.Select(p => p.IdProcesso));
        Assert.Equal("Não informado", processos[0].Descricao);
        Assert.Empty(processos[0].Campos);
        Assert.Equal(HistoricoPadraoCatalogo.CamposDo(196), processos.Single(p => p.IdProcesso == 196).Campos);
        Assert.Empty(processos.Single(p => p.IdProcesso == 723).Campos);
    }

    [Fact]
    public async Task Paginado_FiltraPorTextoAtivoEProcesso_ComZeroIncluindoNulo()
    {
        await SemearAsync(1, "Debito em caixa", 196, null);
        await SemearAsync(2, "Credito em caixa", 196, null, ativo: false);
        await SemearAsync(3, "Sangria de caixa", 0, null);
        await SemearAsync(4, "Historico padrão", null, null);
        await SemearAsync(5, "Venda de mercadoria", 130, null);

        var caixa = await _service.ListarPaginadoAsync(1, 10, "caixa", null, null);
        var ativos196 = await _service.ListarPaginadoAsync(1, 10, null, true, 196);
        var naoInformado = await _service.ListarPaginadoAsync(1, 10, null, null, 0);
        var pagina2 = await _service.ListarPaginadoAsync(2, 2, null, null, null);

        Assert.Equal(3, caixa.Total);
        Assert.Equal(new[] { 1 }, ativos196.Items.Select(i => i.IdHistoricoPadrao));
        Assert.Equal(new[] { 4, 3 }, naoInformado.Items.Select(i => i.IdHistoricoPadrao));
        Assert.Equal(5, pagina2.Total);
        Assert.Equal(new[] { "Historico padrão", "Sangria de caixa" }, pagina2.Items.Select(i => i.Descricao));
        Assert.Equal("Lançamento caixa/banco", caixa.Items.First(i => i.IdHistoricoPadrao == 1).DescricaoProcesso);
    }

    [Fact]
    public async Task Lookup_SoAtivos_PorTextoOuId_EFiltroDeProcesso()
    {
        await SemearAsync(1, "Debito em caixa", 196, "Debito no caixa {CaixaBanco}");
        await SemearAsync(2, "Credito em caixa", 196, null, ativo: false);
        await SemearAsync(5, "Venda de mercadoria", 130, null);

        var porTexto = await _service.LookupAsync("caixa", null);
        var porId = await _service.LookupAsync("5", null);
        var porProcesso = await _service.LookupAsync(null, 130);

        Assert.Equal(new[] { 1 }, porTexto.Select(l => l.IdHistoricoPadrao));
        Assert.Equal("Debito no caixa {CaixaBanco}", porTexto[0].TextoPadrao);
        Assert.Equal(new[] { 5 }, porId.Select(l => l.IdHistoricoPadrao));
        Assert.Equal(new[] { 5 }, porProcesso.Select(l => l.IdHistoricoPadrao));
    }

    [Fact]
    public async Task ObterPorId_DevolveODetalheComADescricaoDoProcesso()
    {
        await SemearAsync(9, "Documento financeiro revertido", 294, "Documento financeiro revertido");

        var h = await _service.ObterPorIdAsync(9);

        Assert.NotNull(h);
        Assert.Equal("Reversao de documento financeiro", h!.DescricaoProcesso);
        Assert.Null(await _service.ObterPorIdAsync(99));
    }
}
