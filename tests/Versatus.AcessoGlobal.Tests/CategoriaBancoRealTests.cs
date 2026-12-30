using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Moq;
using Versatus.AcessoGlobal.Domain.Classification;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.AcessoGlobal.Infrastructure.Repositories;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// spec_cadastro_categoria no banco de dev: mapping contra o INFORMATION_SCHEMA (CT-D4), enumerado 32 (Regra 19), árvore,
/// consulta de uso e exclusão em uso — gravações sempre com rollback. O CI pula (Categoria=BancoReal).
/// </summary>
[Collection(BancoRealColecao.Nome)]
[Trait("Categoria", "BancoReal")]
public class CategoriaBancoRealTests
{
    private static string ConnectionString => Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION")
        ?? throw new InvalidOperationException("Defina a variável de ambiente VERSATUS_SQL_CONNECTION para rodar os testes de banco real.");

    private static AcessoGlobalDbContext Escrita() =>
        new(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlServer(ConnectionString).Options);

    private static AcessoGlobalReadDbContext Leitura() =>
        new(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>().UseSqlServer(ConnectionString).Options);

    private sealed record Coluna(string Nome, int? Tamanho, string Nulo);

    [Fact]
    public async Task Mapping_TamanhoNulidadeEChave_BatemComOBanco()
    {
        await using var context = Escrita();
        var entidade = context.Model.FindEntityType(typeof(Categoria))!;
        var colunas = await context.Database.SqlQueryRaw<Coluna>(
            "SELECT COLUMN_NAME AS Nome, CHARACTER_MAXIMUM_LENGTH AS Tamanho, IS_NULLABLE AS Nulo FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'GLOCATEGORIA'")
            .ToListAsync();
        var banco = colunas.ToDictionary(c => c.Nome.ToUpper());
        var erros = new List<string>();
        foreach (var p in entidade.GetProperties())
        {
            var nome = p.GetColumnName().ToUpper();
            if (!banco.TryGetValue(nome, out var c)) { erros.Add($"{nome}: não existe"); continue; }
            if (p.GetMaxLength() is { } t && t != c.Tamanho) erros.Add($"{nome}: {t} x {c.Tamanho}");
            if (p.IsNullable != (c.Nulo == "YES")) erros.Add($"{nome}: nulidade");
        }
        Assert.Empty(erros);
        Assert.Equal("IDGLOCATEGORIA", entidade.FindPrimaryKey()!.Properties.Single().GetColumnName().ToUpper());
    }

    [Fact]
    public async Task Enumerado_SinteticoAnalitico_BateComOBanco()
    {
        await using var read = Leitura();
        var filhos = await read.TiposEnumerados.Where(e => e.IdTipoEnumeradoPai == CategoriaService.PaiSinteticoAnalitico)
            .Select(e => e.IdTipoEnumerado).OrderBy(x => x).ToListAsync();
        Assert.Equal(new[] { CategoriaService.Sintetico, CategoriaService.Analitico }, filhos);
    }

    [Fact]
    public async Task Arvore_PaiAnaliticoEExclusaoEmUso_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var proximo = (await read.Categorias.MaxAsync(t => (int?)t.IdCategoria) ?? 0) + 1000;
        var usuario = await read.Database.SqlQueryRaw<int>("SELECT MIN(IDGLOUSUARIO) AS Value FROM GLOUSUARIO").SingleAsync();
        var filial = await read.Database.SqlQueryRaw<int>("SELECT MIN(IDGLOFILIAL) AS Value FROM GLOFILIAL").SingleAsync();
        var sequencial = new Mock<IGeradorSequencial>();
        sequencial.SetupSequence(s => s.ProximoAsync("Categoria", SequencialTipo.Geral, It.IsAny<CancellationToken>()))
            .ReturnsAsync(proximo).ReturnsAsync(proximo + 1).ReturnsAsync(proximo + 2);
        var contexto = new Mock<IContextoExecucao>();
        contexto.Setup(c => c.IdUsuario).Returns(usuario);
        contexto.Setup(c => c.IdFilial).Returns(filial);
        await using var transacao = await context.Database.BeginTransactionAsync();
        // A leitura usa a mesma conexão e a mesma transação, para ver as linhas ainda não confirmadas.
        await using var mesma = new AcessoGlobalReadDbContext(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>()
            .UseSqlServer(context.Database.GetDbConnection()).Options);
        await mesma.Database.UseTransactionAsync(transacao.GetDbTransaction());
        var service = new CategoriaService(context, mesma, sequencial.Object, contexto.Object, new ViolacaoChaveEstrangeiraSqlServer(),
            new CategoriaUsoSqlServer(mesma));
        var pai = await service.CriarAsync(new SalvarCategoriaDto("Teste pai", true, null, CategoriaService.Sintetico));
        var filha = await service.CriarAsync(new SalvarCategoriaDto("Teste filha", true, proximo, null));
        var neta = await service.CriarAsync(new SalvarCategoriaDto("Teste neta", true, proximo + 1, null));
        context.ChangeTracker.Clear();
        var paiEmUso = await service.ExcluirAsync(proximo);
        context.ChangeTracker.Clear();
        var usada = await new CategoriaUsoSqlServer(mesma).UsadaAsync(proximo + 1, filial);
        await transacao.RollbackAsync();

        Assert.True(pai.IsSuccess, pai.Errors.FirstOrDefault()?.Mensagem);
        Assert.True(filha.IsSuccess);
        Assert.Equal("Teste pai", filha.Value!.DescricaoPai);
        Assert.Equal(CategoriaService.MsgPaiAnalitico, neta.Errors[0].Mensagem);
        Assert.Equal(CadastroRegras.MsgEmUso, paiEmUso.Errors[0].Mensagem);
        Assert.False(usada);
        Assert.False(await read.Categorias.AnyAsync(t => t.IdCategoria == proximo));
    }
}
