using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.AcessoGlobal.Infrastructure.Repositories;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// E5-T09b0a no banco de dev (critério de aceite 4 da spec). Toda gravação roda numa transação desfeita no fim;
/// o sequencial é simulado para não consumir número do GLOSEQUENCIAL. O CI pula (Categoria=BancoReal).
/// </summary>
[Trait("Categoria", "BancoReal")]
public class HistoricoPadraoBancoRealTests
{
    private static string ConnectionString => Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION")
        ?? throw new InvalidOperationException("Defina a variável de ambiente VERSATUS_SQL_CONNECTION para rodar os testes de banco real.");

    private static AcessoGlobalDbContext Escrita() =>
        new(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlServer(ConnectionString).Options);

    private static AcessoGlobalReadDbContext Leitura() =>
        new(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>().UseSqlServer(ConnectionString).Options);

    [Fact]
    public async Task Regra19_TodoProcessoDoCatalogoExisteNoEnumerado129()
    {
        await using var read = Leitura();
        var filhos = await read.TiposEnumerados.AsNoTracking()
            .Where(t => t.IdTipoEnumeradoPai == HistoricoPadraoService.IdTipoEnumeradoProcesso)
            .Select(t => t.IdTipoEnumerado).ToListAsync();

        Assert.All(HistoricoPadraoCatalogo.Processos, p => Assert.Contains(p, filhos));
        Assert.Contains(0, await read.TiposEnumerados.AsNoTracking().Select(t => t.IdTipoEnumerado).ToListAsync());
    }

    [Fact]
    public async Task TodosOsHistoricosDoBanco_TemMarcacoesDoCatalogoEProcessoValido()
    {
        await using var read = Leitura();
        var historicos = await read.HistoricosPadrao.AsNoTracking().ToListAsync();
        var processos = await read.TiposEnumerados.AsNoTracking()
            .Where(t => t.IdTipoEnumeradoPai == HistoricoPadraoService.IdTipoEnumeradoProcesso || t.IdTipoEnumerado == 0)
            .Select(t => t.IdTipoEnumerado).ToListAsync();

        Assert.NotEmpty(historicos);
        Assert.All(historicos, h =>
        {
            Assert.Null(HistoricoPadraoCatalogo.PrimeiraMarcacaoInvalida(h.IdProcesso, h.TextoPadrao));
            Assert.Contains(h.IdProcesso ?? 0, processos);
        });
    }

    [Fact]
    public async Task TodosOsHistoricosDoBanco_RegravamPeloServico_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var idUsuario = await IdUsuarioAsync(context);
        var service = NovoServico(context, read, idUsuario, proximoId: 0);
        var ids = await read.HistoricosPadrao.AsNoTracking().Select(h => h.IdHistoricoPadrao).ToListAsync();

        await using var transacao = await context.Database.BeginTransactionAsync();
        var falhas = new List<string>();
        foreach (var id in ids)
        {
            var atual = (await service.ObterPorIdAsync(id))!;
            var r = await service.AtualizarAsync(id, new SalvarHistoricoPadraoDto(atual.Descricao, atual.Ativo, atual.IdProcesso, atual.TextoPadrao));
            if (!r.IsSuccess)
                falhas.Add($"{id}: {r.Errors[0].Mensagem}");
        }
        await transacao.RollbackAsync();

        Assert.Empty(falhas);
    }

    [Fact]
    public async Task InclusaoEExclusao_GravamNaTabelaReal_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var idUsuario = await IdUsuarioAsync(context);
        var proximo = await context.HistoricosPadrao.MaxAsync(h => h.IdHistoricoPadrao) + 1000;
        var service = NovoServico(context, read, idUsuario, proximo, new HistoricoPadraoReferencias(new TabelaReferencias(read)));

        await using var transacao = await context.Database.BeginTransactionAsync();
        var criado = await service.CriarAsync(new SalvarHistoricoPadraoDto("Teste rollback", true, 196, "Debito no caixa {CaixaBanco}"));
        context.ChangeTracker.Clear();
        var gravado = await context.HistoricosPadrao.AsNoTracking().SingleAsync(h => h.IdHistoricoPadrao == proximo);
        var excluido = await service.ExcluirAsync(proximo);
        var aindaExiste = await context.HistoricosPadrao.AnyAsync(h => h.IdHistoricoPadrao == proximo);
        await transacao.RollbackAsync();

        Assert.True(criado.IsSuccess);
        Assert.Equal("Debito no caixa {CaixaBanco}", gravado.TextoPadrao);
        Assert.Equal(idUsuario, gravado.IdUsuarioInclusao);
        Assert.True(excluido.IsSuccess);
        Assert.False(aindaExiste);
        Assert.False(await read.HistoricosPadrao.AnyAsync(h => h.IdHistoricoPadrao == proximo));
    }

    [Fact]
    public async Task HP_D1_Referencias_ReconheceHistoricoUsadoPorUmaOperacao()
    {
        await using var read = Leitura();
        var referencias = new HistoricoPadraoReferencias(new TabelaReferencias(read));
        var usado = await read.Database
            .SqlQueryRaw<int>("SELECT TOP 1 IDGLOHISTORICOPADRAO AS Value FROM GLOOPERACAOCAIXA WHERE IDGLOHISTORICOPADRAO IS NOT NULL")
            .ToListAsync();

        Assert.NotEmpty(usado);
        Assert.True(await referencias.EmUsoAsync(usado[0]));
        Assert.False(await referencias.EmUsoAsync(-1));
    }

    [Fact]
    public async Task ListarProcessos_TrazOZeroEOs64ProcessosDoBanco()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var service = NovoServico(context, read, 1, 0);

        var processos = await service.ListarProcessosAsync();

        Assert.Equal(0, processos[0].IdProcesso);
        Assert.Equal(65, processos.Count);
        Assert.Contains(processos, p => p.IdProcesso == 723);
        Assert.Contains(processos, p => p.IdProcesso == 1490);
    }

    private static async Task<int> IdUsuarioAsync(AcessoGlobalDbContext context) =>
        await context.Usuarios.AsNoTracking().Select(u => u.IdUsuario).OrderBy(i => i).FirstAsync();

    private static HistoricoPadraoService NovoServico(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read, int idUsuario,
        int proximoId, Domain.Repositories.IHistoricoPadraoReferencias? referencias = null)
    {
        var sequencial = new Mock<IGeradorSequencial>();
        sequencial.Setup(s => s.ProximoAsync("HistoricoPadrao", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(proximoId);
        var contexto = new Mock<IContextoExecucao>();
        contexto.Setup(c => c.IdUsuario).Returns(idUsuario);
        return new HistoricoPadraoService(context, read, sequencial.Object, contexto.Object,
            referencias ?? new Mock<Domain.Repositories.IHistoricoPadraoReferencias>().Object);
    }
}
