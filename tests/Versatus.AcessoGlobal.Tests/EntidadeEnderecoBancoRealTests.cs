using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Location;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.AcessoGlobal.Infrastructure.Repositories;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// spec_entidade_enderecos no banco de dev: mappings contra o INFORMATION_SCHEMA, sequencial, sugestão pelo CEP com a
/// base real, consulta da venda e a gravação de uma entidade real (incluir, alterar e excluir endereço) — sempre com
/// rollback. O CI pula (Categoria=BancoReal).
/// </summary>
[Collection(BancoRealColecao.Nome)]
[Trait("Categoria", "BancoReal")]
public class EntidadeEnderecoBancoRealTests
{
    private static string ConnectionString => Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION")
        ?? throw new InvalidOperationException("Defina a variável de ambiente VERSATUS_SQL_CONNECTION para rodar os testes de banco real.");

    private static AcessoGlobalDbContext Escrita() =>
        new(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlServer(ConnectionString).Options);

    private static AcessoGlobalReadDbContext Leitura() =>
        new(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>().UseSqlServer(ConnectionString).Options);

    private sealed record Coluna(string Nome, int? Tamanho, string Nulo);

    private static IContextoExecucao Contexto()
    {
        var c = new Mock<IContextoExecucao>();
        c.Setup(x => x.IdEmpresa).Returns(1);
        c.Setup(x => x.IdFilial).Returns(1);
        return c.Object;
    }

    private static EntidadeEnderecoService Svc(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read) =>
        new(read, new ParametroRepository(context, read), Contexto(), new EnderecoUsoVendaSqlServer(read));

    [Theory]
    [InlineData(typeof(EntidadeEndereco), "IDGLOENTIDADEENDERECO")]
    [InlineData(typeof(Endereco), "IDGLOENDERECO")]
    public async Task Mapping_TamanhoENulidade_BatemComOBanco(Type tipo, string pk)
    {
        await using var context = Escrita();
        var entidade = context.Model.FindEntityType(tipo)!;
        var colunas = await context.Database.SqlQueryRaw<Coluna>(
            "SELECT COLUMN_NAME AS Nome, CHARACTER_MAXIMUM_LENGTH AS Tamanho, IS_NULLABLE AS Nulo FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = {0}",
            entidade.GetTableName()!.ToUpper()).ToListAsync();
        var banco = colunas.ToDictionary(c => c.Nome.ToUpper());

        var erros = new List<string>();
        foreach (var p in entidade.GetProperties())
        {
            var nome = p.GetColumnName().ToUpper();
            if (!banco.TryGetValue(nome, out var c)) { erros.Add($"{nome}: não existe"); continue; }
            if (p.GetMaxLength() is { } t && t != c.Tamanho) erros.Add($"{nome}: {t} x {c.Tamanho}");
            if (p.ClrType == typeof(string) && p.IsNullable != (c.Nulo == "YES")) erros.Add($"{nome}: nulidade");
        }
        Assert.Empty(erros);
        Assert.Equal(pk, entidade.FindPrimaryKey()!.Properties.Single().GetColumnName().ToUpper());
    }

    [Fact]
    public async Task Sequencial_EntidadeEndereco_AcompanhaOMaiorId()
    {
        await using var read = Leitura();
        var numero = await read.Database.SqlQueryRaw<int>(
            "SELECT i.NUMERO AS Value FROM GLOSEQUENCIAL s JOIN GLOSEQUENCIALITEM i ON i.IDGLOSEQUENCIAL = s.IDGLOSEQUENCIAL WHERE s.NOMEOBJETO = 'EntidadeEndereco'")
            .SingleAsync();
        var maximo = await read.Database.SqlQueryRaw<int>("SELECT MAX(IDGLOENTIDADEENDERECO) AS Value FROM GLOENTIDADEENDERECO").SingleAsync();
        Assert.True(numero >= maximo, $"{numero} < {maximo}");
    }

    [Fact]
    public async Task OP_EN_03_SugestaoPeloCep_NaBaseReal()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var base_ = await read.Enderecos.AsNoTracking()
            .Where(e => e.Cep != null && e.Logradouro != null && read.Cidades.Any(c => c.IdCidade == e.IdCidade && c.Ativo))
            .OrderBy(e => e.IdEndereco).FirstAsync();

        var r = await Svc(context, read).SugerirAsync(
            new EntidadeEnderecoService.EnderecoEdicao(base_.Cep, 0, null, null, null, null), trocouCep: true);

        Assert.Equal(base_.IdCidade, r.IdCidade);
        Assert.Equal(base_.Logradouro, r.Logradouro);
        Assert.NotNull(r.DescricaoCidade);
    }

    [Fact]
    public async Task VAL_EN_14_ConsultaDaVendaRoda()
    {
        await using var read = Leitura();
        Assert.False(await new EnderecoUsoVendaSqlServer(read).UsadoAsync(-1));
    }

    [Fact]
    public async Task Parametros_DoBancoDeDev_SaoLidos()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var svc = Svc(context, read);
        Assert.Equal(EntidadeEnderecoService.AcaoBairro.Avisar, await svc.AcaoBairroAsync()); // sem valor no dev
        Assert.Equal(159, await svc.TipoLogradouroPadraoAsync());
    }

    [Fact]
    public async Task OP_EN_12_EntidadeReal_IncluiAlteraExclui_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var entidade = await new EntidadeRepository(context, read).GetCompletoPorIdAsync(
            await read.EntidadeEnderecos.AsNoTracking().Where(e => e.Ativo && e.TipoEndereco == EnderecoTipo.ComercialResidencial)
                .Select(e => e.IdEntidade).MinAsync());
        Assert.NotNull(entidade);
        var gravados = entidade!.Enderecos.ToList();
        var comercial = gravados.First(e => e.Ativo && e.TipoEndereco == EnderecoTipo.ComercialResidencial);
        var proximo = await read.EntidadeEnderecos.MaxAsync(e => e.IdEntidadeEndereco) + 1000;

        var sequencial = new Mock<IGeradorSequencial>();
        sequencial.Setup(s => s.ProximoAsync("EntidadeEndereco", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(proximo);
        var sp = new ServiceCollection().AddSingleton(Svc(context, read)).BuildServiceProvider();
        var service = new EntidadeService(new EntidadeRepository(context, read), new ParametroRepository(context, read), sequencial.Object,
            Contexto(), NullLogger<EntidadeService>.Instance, context, sp);

        SalvarEntidadeEnderecoDto Dto(EntidadeEndereco e) => new()
        {
            IdEntidadeEndereco = e.IdEntidadeEndereco, TipoEndereco = (int)e.TipoEndereco, Ativo = e.Ativo, Padrao = e.Padrao, Cep = e.Cep,
            IdCidade = e.IdCidade, IdTipoLogradouro = e.IdTipoLogradouro, Logradouro = e.Logradouro, Numero = e.Numero,
            Complemento = e.Complemento, IdBairro = e.IdBairro, CaixaPostal = e.CaixaPostal,
        };

        // 1) inclui um endereço de cobrança e altera o complemento do comercial
        var lista = gravados.Select(Dto).ToList();
        lista[gravados.IndexOf(comercial)] = Dto(comercial) with { Complemento = "TESTE ROLLBACK" };
        lista.Add(Dto(comercial) with { IdEntidadeEndereco = null, TipoEndereco = (int)EnderecoTipo.Cobranca });

        await using var transacao = await context.Database.BeginTransactionAsync();
        var r1 = await service.PrepararEnderecosAsync(entidade.IdEntidade, lista, gravados, default);
        Assert.Empty(r1.Erros);
        service.RastrearEnderecos(entidade.IdEntidade, r1.Lista, r1.Excluir, gravados);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var depois1 = await context.EntidadeEnderecos.AsNoTracking().Where(e => e.IdEntidade == entidade.IdEntidade).ToListAsync();
        Assert.Equal("TESTE ROLLBACK", depois1.Single(e => e.IdEntidadeEndereco == comercial.IdEntidadeEndereco).Complemento);
        Assert.Contains(depois1, e => e.IdEntidadeEndereco == proximo && e.TipoEndereco == EnderecoTipo.Cobranca);

        // 2) tira o de cobrança da lista: exclui
        var r2 = await service.PrepararEnderecosAsync(entidade.IdEntidade, depois1.Where(e => e.IdEntidadeEndereco != proximo).Select(Dto).ToList(),
            depois1, default);
        Assert.Empty(r2.Erros);
        Assert.Equal(new[] { proximo }, r2.Excluir);
        service.RastrearEnderecos(entidade.IdEntidade, r2.Lista, r2.Excluir, depois1);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        var depois2 = await context.EntidadeEnderecos.AsNoTracking().Where(e => e.IdEntidade == entidade.IdEntidade).ToListAsync();
        await transacao.RollbackAsync();

        Assert.DoesNotContain(depois2, e => e.IdEntidadeEndereco == proximo);
        Assert.Equal(comercial.Complemento, (await read.EntidadeEnderecos.AsNoTracking()
            .SingleAsync(e => e.IdEntidadeEndereco == comercial.IdEntidadeEndereco)).Complemento);
    }
}
