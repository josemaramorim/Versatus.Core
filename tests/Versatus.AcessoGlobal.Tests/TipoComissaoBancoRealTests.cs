using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Moq;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.AcessoGlobal.Infrastructure.Repositories;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// Tipo de comissão no banco de dev (spec_ftipocomissao §7). Toda gravação roda numa transação desfeita no fim; a leitura
/// usa a mesma conexão e a mesma transação. O CI pula (Categoria=BancoReal).
/// </summary>
[Trait("Categoria", "BancoReal")]
public class TipoComissaoBancoRealTests
{
    private static string ConnectionString => Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION")
        ?? throw new InvalidOperationException("Defina a variável de ambiente VERSATUS_SQL_CONNECTION para rodar os testes de banco real.");

    private static AcessoGlobalDbContext Escrita() =>
        new(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlServer(ConnectionString).Options);

    private static TipoComissaoService Servico(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read)
    {
        var seq = new Mock<IGeradorSequencial>();
        seq.Setup(s => s.ProximoAsync("TipoComissao", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(-900);
        seq.Setup(s => s.ProximoAsync("TipoComissaoRegra", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(-901);
        var par = new Mock<IParametroRepository>();
        var ctx = new Mock<IContextoExecucao>();
        ctx.SetupGet(c => c.IdUsuario).Returns(1);
        return new TipoComissaoService(context, read, seq.Object, new TabelaReferencias(read), par.Object, ctx.Object);
    }

    [Fact]
    public async Task OsTresTiposDoDev_SaoLidos_ComSomaDe100()
    {
        await using var context = Escrita();
        var lista = await context.TiposComissao.AsNoTracking().OrderBy(t => t.IdTipoComissao).ToListAsync();
        Assert.True(lista.Count >= 3);
        Assert.All(lista, t => Assert.Equal(100m, (t.PercentualVenda ?? 0) + (t.PercentualRecebimento ?? 0) + (t.PercentualPedido ?? 0)));
    }

    [Fact]
    public async Task Incluir_ComRegra_EExcluir_ComRollback()
    {
        await using var context = Escrita();
        await using var transacao = await context.Database.BeginTransactionAsync();
        await using var read = new AcessoGlobalReadDbContext(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>()
            .UseSqlServer(context.Database.GetDbConnection()).Options);
        await read.Database.UseTransactionAsync(transacao.GetDbTransaction());
        var service = Servico(context, read);

        var criado = await service.CriarAsync(new SalvarTipoComissaoDto
        {
            Descricao = "Teste rollback", PercentualVenda = 60, PercentualRecebimento = 40,
            Regras = [new TipoComissaoRegraDto { Prioridade = 1, UsaGrupo = true, UsaFabricante = true }],
        });
        Assert.True(criado.IsSuccess, string.Join("; ", criado.Errors.Select(e => e.Mensagem)));
        var regra = Assert.Single(criado.Value!.Regras);
        Assert.Equal(16 + 16384, regra.ValorBinario);
        Assert.Equal(TipoComissaoService.AvisoCalculo, criado.Value.Aviso); // parâmetro sem valor no dev

        var excluido = await service.ExcluirAsync(-900);
        Assert.True(excluido.IsSuccess, string.Join("; ", excluido.Errors.Select(e => e.Mensagem)));
        Assert.False(await context.TiposComissaoRegra.AnyAsync(r => r.IdTipoComissao == -900));
        await transacao.RollbackAsync();
    }

    [Fact]
    public async Task TCD7_TiposDoDev_NaoEstaoEmUso_ETabelasDeUsoSaoAsDoBanco()
    {
        await using var context = Escrita();
        await using var read = new AcessoGlobalReadDbContext(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>()
            .UseSqlServer(ConnectionString).Options);
        var referencias = new TabelaReferencias(read);
        // GLOCOMISSIONADO e VENREGRACOMISSAO estão vazias no dev.
        foreach (var id in await read.TiposComissao.AsNoTracking().Select(t => t.IdTipoComissao).ToListAsync())
            Assert.False(await referencias.EmUsoAsync(TipoComissaoService.Tabela, id, [TipoComissaoService.TabelaRegras]));
    }
}
