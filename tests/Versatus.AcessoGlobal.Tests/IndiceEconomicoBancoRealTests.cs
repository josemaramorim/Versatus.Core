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
using Versatus.Framework.Sequences;
using Versatus.SharedKernel.Enums;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// E5-T09b0c0 no banco de dev (critérios de aceite da spec). Toda gravação roda numa transação desfeita no fim.
/// O CI pula (Categoria=BancoReal).
/// </summary>
[Trait("Categoria", "BancoReal")]
public class IndiceEconomicoBancoRealTests
{
    private static string ConnectionString => Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION")
        ?? throw new InvalidOperationException("Defina a variável de ambiente VERSATUS_SQL_CONNECTION para rodar os testes de banco real.");

    private static AcessoGlobalDbContext Escrita() =>
        new(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlServer(ConnectionString).Options);

    private static AcessoGlobalReadDbContext Leitura() =>
        new(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>().UseSqlServer(ConnectionString).Options);

    private static IndiceEconomicoService Servico(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read)
    {
        var sequencial = new Mock<IGeradorSequencial>();
        sequencial.Setup(s => s.ProximoAsync("IndiceEconomico", SequencialTipo.Geral, It.IsAny<CancellationToken>()))
            .ReturnsAsync(-900);
        return new IndiceEconomicoService(context, read, sequencial.Object, new IndiceEconomicoValores(context),
            new TabelaReferencias(read));
    }

    [Fact]
    public async Task Regra19_OsEnumeradosDoBanco_BatemComOsEnums()
    {
        await using var read = Leitura();
        async Task<List<int>> Filhos(int pai) => (await read.TiposEnumerados.AsNoTracking()
            .Where(t => t.IdTipoEnumeradoPai == pai).Select(t => t.IdTipoEnumerado).ToListAsync()).OrderBy(i => i).ToList();

        Assert.Equal(new[] { 103, 104 }, await Filhos(IndiceEconomicoService.PaiTipoIndice));
        Assert.Equal(Enum.GetValues<IndiceTipoCorrecao>().Select(e => (int)e).Where(v => v != 0).OrderBy(i => i),
            await Filhos(IndiceEconomicoService.PaiTipoCorrecao));
        Assert.Equal(Enum.GetValues<IndiceModoCorrecao>().Select(e => (int)e).Where(v => v != 0).OrderBy(i => i),
            await Filhos(IndiceEconomicoService.PaiModoCorrecao));
    }

    [Fact]
    public async Task TodosOsIndicesDoBanco_RegravamPeloServico_PreservandoZerosEMoeda_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var service = Servico(context, read);
        var antes = await read.IndicesEconomicos.AsNoTracking().ToListAsync();
        Assert.NotEmpty(antes);

        await using var transacao = await context.Database.BeginTransactionAsync();
        foreach (var i in antes)
        {
            var atual = (await service.ObterPorIdAsync(i.IdIndiceEconomico))!;
            var r = await service.AtualizarAsync(i.IdIndiceEconomico, new SalvarIndiceEconomicoDto(atual.Descricao, atual.Sigla,
                atual.Ativo, atual.IdTipoIndice, atual.IdTipoCorrecao, atual.IdModoCorrecao, atual.CasasDecimais));
            Assert.True(r.IsSuccess, $"{i.IdIndiceEconomico}: {string.Join("; ", r.Errors.Select(e => e.Mensagem))}");
        }
        context.ChangeTracker.Clear();
        var depois = await context.IndicesEconomicos.AsNoTracking().ToListAsync();
        await transacao.RollbackAsync();

        foreach (var a in antes)
        {
            var d = depois.Single(x => x.IdIndiceEconomico == a.IdIndiceEconomico);
            Assert.Equal((a.IdTipoIndice, a.IdTipoCorrecao, a.IdModoCorrecao, a.MoedaSingular, a.MoedaPlural, a.CasasDecimais),
                (d.IdTipoIndice, d.IdTipoCorrecao, d.IdModoCorrecao, d.MoedaSingular, d.MoedaPlural, d.CasasDecimais));
        }
    }

    [Fact]
    public async Task Incluir_EExcluir_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var service = Servico(context, read);

        await using var transacao = await context.Database.BeginTransactionAsync();
        var criado = await service.CriarAsync(new SalvarIndiceEconomicoDto("Teste rollback", "TST", true, 104, 109, 106, 2));
        Assert.True(criado.IsSuccess, string.Join("; ", criado.Errors.Select(e => e.Mensagem)));
        Assert.False(await new IndiceEconomicoValores(context).ExistemAsync(-900));

        var excluido = await service.ExcluirAsync(-900);
        Assert.True(excluido.IsSuccess, string.Join("; ", excluido.Errors.Select(e => e.Mensagem)));
        Assert.False(await context.IndicesEconomicos.AnyAsync(i => i.IdIndiceEconomico == -900));
        await transacao.RollbackAsync();
    }

    [Fact]
    public async Task IE_D1_IndiceUsadoPorOutraTabela_EstaEmUso()
    {
        await using var read = Leitura();
        var referencias = new TabelaReferencias(read);
        var ids = await read.IndicesEconomicos.AsNoTracking().Select(i => i.IdIndiceEconomico).ToListAsync();
        var algumEmUso = false;
        foreach (var id in ids)
            algumEmUso |= await referencias.EmUsoAsync(IndiceEconomicoService.Tabela, id, [IndiceEconomicoService.TabelaValores]);

        Assert.True(algumEmUso); // o Real é usado pela tabela de preço (VENTABELAPRECO) no banco de dev
        Assert.False(await referencias.EmUsoAsync(IndiceEconomicoService.Tabela, -1, [IndiceEconomicoService.TabelaValores]));
    }
}
