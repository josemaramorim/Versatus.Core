using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.AcessoGlobal.Domain.Commercial;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.AcessoGlobal.Infrastructure.Repositories;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// spec_cadastros_cliente_grade no banco de dev: mappings contra o INFORMATION_SCHEMA, sequenciais do legado, códigos do
/// FormaPagtoTipo (Regra 19), a lista filha do Conceito e os cadastros por filial — gravações sempre com rollback. O CI
/// pula (Categoria=BancoReal).
/// </summary>
[Collection(BancoRealColecao.Nome)]
[Trait("Categoria", "BancoReal")]
public class CadastrosClienteGradeBancoRealTests
{
    private static string ConnectionString => Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION")
        ?? throw new InvalidOperationException("Defina a variável de ambiente VERSATUS_SQL_CONNECTION para rodar os testes de banco real.");

    private static AcessoGlobalDbContext Escrita() =>
        new(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlServer(ConnectionString).Options);

    private static AcessoGlobalReadDbContext Leitura() =>
        new(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>().UseSqlServer(ConnectionString).Options);

    private sealed record Coluna(string Nome, int? Tamanho, string Nulo);

    [Theory]
    [InlineData(typeof(ClienteConceito), "IDGLOCLIENTECONCEITO")]
    [InlineData(typeof(ClienteConceitoTipoFormaPagamento), "IDGLOCLIENTECONCEITO,IDTIPOFORMAPAGAMENTO")]
    [InlineData(typeof(TipoBem), "IDGLOTIPOBEM")]
    [InlineData(typeof(MeioPublicidade), "IDGLOMEIOPUBLICIDADE")]
    [InlineData(typeof(AreaVenda), "IDGLOAREAVENDA,IDGLOFILIAL")]
    [InlineData(typeof(Rota), "IDGLOROTA,IDGLOFILIAL")]
    [InlineData(typeof(Portador), "IDGLOPORTADOR,IDGLOFILIAL")]
    public async Task Mapping_TamanhoNulidadeEChave_BatemComOBanco(Type tipo, string chave)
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
        Assert.Equal(chave, string.Join(",", entidade.FindPrimaryKey()!.Properties.Select(p => p.GetColumnName().ToUpper())));
    }

    [Theory]
    [InlineData("TipoBem", "SELECT ISNULL(MAX(IDGLOTIPOBEM), 0) AS Value FROM GLOTIPOBEM")]
    [InlineData("MeioPublicidade", "SELECT ISNULL(MAX(IDGLOMEIOPUBLICIDADE), 0) AS Value FROM GLOMEIOPUBLICIDADE")]
    [InlineData("Portador", "SELECT ISNULL(MAX(IDGLOPORTADOR), 0) AS Value FROM GLOPORTADOR")]
    public async Task Sequencial_DoLegado_AcompanhaOMaiorId(string nome, string sqlMaximo)
    {
        await using var read = Leitura();
        var numero = await read.Database.SqlQueryRaw<int>(
            "SELECT MAX(i.NUMERO) AS Value FROM GLOSEQUENCIAL s JOIN GLOSEQUENCIALITEM i ON i.IDGLOSEQUENCIAL = s.IDGLOSEQUENCIAL WHERE s.NOMEOBJETO = {0}",
            nome).SingleAsync();
        var maximo = await read.Database.SqlQueryRaw<int>(sqlMaximo).SingleAsync();
        Assert.True(numero >= maximo, $"{nome}: {numero} < {maximo}");
    }

    [Fact]
    public async Task Conceito_TiposDoBanco_GravaALista_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var proximo = (await read.ClientesConceito.MaxAsync(t => (int?)t.IdClienteConceito) ?? 0) + 1000;
        var service = new ClienteConceitoService(context, read, Sequencial("ClienteConceito", SequencialTipo.Geral, proximo),
            Contexto(await IdUsuarioAsync(read), 1), new ViolacaoChaveEstrangeiraSqlServer());

        await using var transacao = await context.Database.BeginTransactionAsync();
        var criado = await service.CriarAsync(new SalvarClienteConceitoDto("Teste rollback", true, new[] { 122, 1962 }));
        context.ChangeTracker.Clear();
        var alterado = await service.AtualizarAsync(proximo, new SalvarClienteConceitoDto("Teste rollback 2", true, new[] { 124 }));
        context.ChangeTracker.Clear();
        var filhos = await context.ClientesConceitoTipoFormaPagamento.Where(i => i.IdClienteConceito == proximo)
            .Select(i => i.IdTipoFormaPagamento).ToListAsync();
        var fora = await service.AtualizarAsync(proximo, new SalvarClienteConceitoDto("X", true, new[] { 921 }));
        context.ChangeTracker.Clear();
        var excluido = await service.ExcluirAsync(proximo);
        await transacao.RollbackAsync();

        Assert.True(criado.IsSuccess, criado.Errors.FirstOrDefault()?.Mensagem);
        Assert.Equal(new[] { 122, 1962 }, criado.Value!.TiposFormaPagamento);
        Assert.True(alterado.IsSuccess);
        Assert.Equal(new[] { 124 }, filhos);
        Assert.Equal("Código de tipo de forma de pagamento inválido: 921.", fora.Errors[0].Mensagem);
        Assert.True(excluido.IsSuccess);
        Assert.False(await read.ClientesConceito.AnyAsync(t => t.IdClienteConceito == proximo));
    }

    [Fact]
    public async Task PorFilial_RotaPortadorAreaVenda_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var filial = await read.Database.SqlQueryRaw<int>("SELECT MIN(IDGLOFILIAL) AS Value FROM GLOFILIAL").SingleAsync();
        var usuario = await IdUsuarioAsync(read);
        var idRota = (await read.Rotas.MaxAsync(t => (int?)t.IdRota) ?? 0) + 1000;
        var idPortador = (await read.Portadores.MaxAsync(t => (int?)t.IdPortador) ?? 0) + 1000;
        var idArea = (await read.AreasVenda.MaxAsync(t => (int?)t.IdAreaVenda) ?? 0) + 1000;
        var fk = new ViolacaoChaveEstrangeiraSqlServer();
        var rota = new RotaService(context, read, Sequencial("Rota", SequencialTipo.Filial, idRota), Contexto(usuario, filial), fk);
        var portador = new PortadorService(context, read, Sequencial("Portador", SequencialTipo.Filial, idPortador), Contexto(usuario, filial), fk);
        var area = new AreaVendaService(context, read, Sequencial("AreaVenda", SequencialTipo.Filial, idArea), Contexto(usuario, filial), fk,
            new ComissionadoConsultaSqlServer(read));

        await using var transacao = await context.Database.BeginTransactionAsync();
        var r = await rota.CriarAsync(new SalvarRotaDto("Teste rollback", true));
        var p = await portador.CriarAsync(new SalvarPortadorDto("Teste rollback", true));
        var a = await area.CriarAsync(new SalvarAreaVendaDto("Teste rollback", true, null));
        var semComissionado = await area.AtualizarAsync(idArea, new SalvarAreaVendaDto("Teste", true, -1));
        context.ChangeTracker.Clear();
        var naFilial = await context.Rotas.AnyAsync(x => x.IdRota == idRota && x.IdFilial == filial);
        var excluidos = new[] { await rota.ExcluirAsync(idRota), await portador.ExcluirAsync(idPortador), await area.ExcluirAsync(idArea) };
        await transacao.RollbackAsync();

        Assert.True(r.IsSuccess && p.IsSuccess && a.IsSuccess);
        Assert.True(naFilial);
        Assert.Equal("O campo Comissionado informado não está cadastrado.", semComissionado.Errors[0].Mensagem);
        Assert.All(excluidos, x => Assert.True(x.IsSuccess));
        Assert.False(await read.Rotas.AnyAsync(x => x.IdRota == idRota));
    }

    [Fact]
    public async Task Portador_ExclusaoEmUso_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var usado = await read.Database.SqlQueryRaw<int>(
            "SELECT ISNULL(MIN(IDGLOPORTADOR), 0) AS Value FROM FINDOCUMENTOPARCELA WHERE IDGLOPORTADOR IS NOT NULL").SingleAsync();
        if (usado == 0)
            return; // sem portador em uso no banco de dev
        var filial = await read.Portadores.Where(x => x.IdPortador == usado).Select(x => x.IdFilial).FirstAsync();
        var service = new PortadorService(context, read, new Mock<IGeradorSequencial>().Object, Contexto(await IdUsuarioAsync(read), filial),
            new ViolacaoChaveEstrangeiraSqlServer());

        await using var transacao = await context.Database.BeginTransactionAsync();
        var r = await service.ExcluirAsync(usado);
        await transacao.RollbackAsync();
        Assert.Equal(CadastroRegras.MsgEmUso, r.Errors[0].Mensagem);
    }

    private static IGeradorSequencial Sequencial(string nome, SequencialTipo tipo, int id)
    {
        var s = new Mock<IGeradorSequencial>();
        s.Setup(x => x.ProximoAsync(nome, tipo, It.IsAny<CancellationToken>())).ReturnsAsync(id);
        return s.Object;
    }

    private static IContextoExecucao Contexto(int idUsuario, int idFilial)
    {
        var c = new Mock<IContextoExecucao>();
        c.Setup(x => x.IdUsuario).Returns(idUsuario);
        c.Setup(x => x.IdFilial).Returns(idFilial);
        return c.Object;
    }

    private static Task<int> IdUsuarioAsync(AcessoGlobalReadDbContext read) =>
        read.Database.SqlQueryRaw<int>("SELECT MIN(IDGLOUSUARIO) AS Value FROM GLOUSUARIO").SingleAsync();
}
