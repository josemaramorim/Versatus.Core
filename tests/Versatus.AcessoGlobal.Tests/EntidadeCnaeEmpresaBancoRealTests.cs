using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.AcessoGlobal.Infrastructure.Repositories;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// spec_entidade_cnaes_empresas no banco de dev: mappings contra o INFORMATION_SCHEMA, PAR-18, a consulta de acesso
/// (VWLUSUARIOEMPRESA) e a gravação dos CNAEs de uma jurídica real com o CNAE principal — sempre com rollback. O CI
/// pula (Categoria=BancoReal).
/// </summary>
[Collection(BancoRealColecao.Nome)]
[Trait("Categoria", "BancoReal")]
public class EntidadeCnaeEmpresaBancoRealTests
{
    private static string ConnectionString => Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION")
        ?? throw new InvalidOperationException("Defina a variável de ambiente VERSATUS_SQL_CONNECTION para rodar os testes de banco real.");

    private static AcessoGlobalDbContext Escrita() =>
        new(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlServer(ConnectionString).Options);

    private static AcessoGlobalReadDbContext Leitura() =>
        new(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>().UseSqlServer(ConnectionString).Options);

    private sealed record Coluna(string Nome, int? Tamanho, string Nulo);

    private static Mock<IContextoExecucao> Contexto(int idUsuario, int idEmpresa)
    {
        var ctx = new Mock<IContextoExecucao>();
        ctx.SetupGet(c => c.IdUsuario).Returns(idUsuario);
        ctx.SetupGet(c => c.IdEmpresa).Returns(idEmpresa);
        return ctx;
    }

    private static EntidadeCnaeEmpresaService Svc(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read, IContextoExecucao ctx) =>
        new(read, new ParametroRepository(context, read), new EntidadeEmpresaAcesso(read), ctx);

    [Theory]
    [InlineData(typeof(EntidadeJuridicaCnae), "IDGLOENTIDADEJURIDICACNAE")]
    [InlineData(typeof(EntidadeEmpresa), "IDGLOEMPRESA,IDGLOENTIDADE")]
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
            if (p.IsNullable != (c.Nulo == "YES")) erros.Add($"{nome}: nulidade");
        }
        Assert.Empty(erros);
        Assert.Equal(banco.Count, entidade.GetProperties().Count()); // todas as colunas mapeadas
        Assert.Equal(pk, string.Join(",", entidade.FindPrimaryKey()!.Properties.Select(p => p.GetColumnName().ToUpper())));
    }

    [Fact]
    public async Task Par18_DoBancoDeDev_EhLido()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        Assert.True(await Svc(context, read, Contexto(1, 1).Object).DisponibilizaEntidadeEmpresaAsync()); // dev: True
    }

    [Fact]
    public async Task Acesso_ConsultaAViewDoBanco()
    {
        await using var read = Leitura();
        var acesso = new EntidadeEmpresaAcesso(read);
        var (idUsuario, idEmpresa) = await read.Database.SqlQueryRaw<ParUsuarioEmpresa>(
            "SELECT TOP 1 IDGLOUSUARIO AS IdUsuario, IDGLOEMPRESA AS IdEmpresa FROM VWLUSUARIOEMPRESA ORDER BY IDGLOUSUARIO").SingleAsync();

        Assert.NotNull(await acesso.GrupoDaEmpresaAsync(idEmpresa));
        Assert.Null(await acesso.GrupoDaEmpresaAsync(-1));
        Assert.True(await acesso.UsuarioTemEmpresaAsync(idUsuario, idEmpresa));
        Assert.False(await acesso.UsuarioTemEmpresaAsync(-1, idEmpresa));
        var outras = await acesso.OutrasEmpresasDoGrupoAsync((await acesso.GrupoDaEmpresaAsync(idEmpresa))!.Value, idUsuario, idEmpresa);
        Assert.DoesNotContain(idEmpresa, outras);
    }

    private sealed record ParUsuarioEmpresa(int IdUsuario, int IdEmpresa);

    [Fact]
    public async Task JuridicaReal_GravaCnaesEOPrincipal_EVinculoDaInclusao_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var idEntidade = await read.Database.SqlQueryRaw<int>(
            "SELECT TOP 1 j.IDGLOENTIDADE AS Value FROM GLOENTIDADEJURIDICA j JOIN GLOENTIDADEEMPRESA e ON e.IDGLOENTIDADE = j.IDGLOENTIDADE ORDER BY j.IDGLOENTIDADE").SingleAsync();
        var (idUsuario, idEmpresa) = await read.Database.SqlQueryRaw<ParUsuarioEmpresa>(
            "SELECT TOP 1 IDGLOUSUARIO AS IdUsuario, IDGLOEMPRESA AS IdEmpresa FROM VWLUSUARIOEMPRESA ORDER BY IDGLOUSUARIO").SingleAsync();
        var cnaes = await read.Cnaes.AsNoTracking().OrderBy(c => c.IdCnae).Select(c => c.IdCnae).Take(2).ToListAsync();
        Assert.Equal(2, cnaes.Count);
        var proximo = (await read.EntidadeJuridicaCnaes.AnyAsync() ? await read.EntidadeJuridicaCnaes.MaxAsync(c => c.IdEntidadeJuridicaCnae) : 0) + 1000;

        var entidade = await new EntidadeRepository(context, read).GetCompletoPorIdAsync(idEntidade);
        Assert.NotNull(entidade?.PessoaJuridica);
        var gravados = entidade!.PessoaJuridica!.Cnaes.ToList();
        var principalAntes = entidade.PessoaJuridica.IdCnaePrincipal;

        var sequencial = new Mock<IGeradorSequencial>();
        var n = proximo;
        sequencial.Setup(s => s.ProximoAsync("EntidadeJuridicaCnae", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(() => n++);
        var ctx = Contexto(idUsuario, idEmpresa);
        var sp = new ServiceCollection().AddSingleton(Svc(context, read, ctx.Object)).BuildServiceProvider();
        var service = new EntidadeService(new EntidadeRepository(context, read), new ParametroRepository(context, read), sequencial.Object,
            ctx.Object, NullLogger<EntidadeService>.Instance, context, sp);

        await using var transacao = await context.Database.BeginTransactionAsync();
        var r = await service.PrepararCnaesAsync(idEntidade,
            [new SalvarEntidadeCnaeDto { IdCnae = cnaes[0] }, new SalvarEntidadeCnaeDto { IdCnae = cnaes[1], CnaePrincipal = true }],
            gravados, default);
        Assert.Empty(r.Erros);
        service.RastrearCnaesEmpresas(idEntidade, r, gravados, entidade.PessoaJuridica, [], [], []);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var gravadosAgora = await context.EntidadeJuridicaCnaes.AsNoTracking().Where(c => c.IdEntidade == idEntidade).ToListAsync();
        var principalAgora = await context.Database.SqlQuery<int?>(
            $"SELECT IDGLOCNAEPRINCIPAL AS Value FROM GLOENTIDADEJURIDICA WHERE IDGLOENTIDADE = {idEntidade}").SingleAsync();

        // OP-EE-01 com o acesso real: a empresa logada sempre entra.
        var inclusao = await Svc(context, read, ctx.Object).EmpresasDaInclusaoAsync(idEntidade);
        await transacao.RollbackAsync();

        Assert.Equal(2, gravadosAgora.Count);
        Assert.Contains(gravadosAgora, c => c.IdCnae == cnaes[1] && c.CnaePrincipal && c.IdEntidadeJuridicaCnae >= proximo);
        Assert.Equal(cnaes[1], principalAgora); // OP-CN-03
        Assert.Equal(idEmpresa, inclusao[0].IdEmpresa);
        Assert.Equal(principalAntes, await read.Database.SqlQuery<int?>(
            $"SELECT IDGLOCNAEPRINCIPAL AS Value FROM GLOENTIDADEJURIDICA WHERE IDGLOENTIDADE = {idEntidade}").SingleAsync()); // rollback
    }
}
