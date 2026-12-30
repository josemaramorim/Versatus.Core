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
/// spec_entidade_telefones_contatos no banco de dev: mappings contra o INFORMATION_SCHEMA, sequenciais, PAR-03 e a
/// gravação de uma entidade real (incluir, alterar e excluir telefone e contato) — sempre com rollback. O CI pula
/// (Categoria=BancoReal).
/// </summary>
[Collection(BancoRealColecao.Nome)]
[Trait("Categoria", "BancoReal")]
public class EntidadeTelefoneContatoBancoRealTests
{
    private static string ConnectionString => Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION")
        ?? throw new InvalidOperationException("Defina a variável de ambiente VERSATUS_SQL_CONNECTION para rodar os testes de banco real.");

    private static AcessoGlobalDbContext Escrita() =>
        new(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlServer(ConnectionString).Options);

    private static AcessoGlobalReadDbContext Leitura() =>
        new(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>().UseSqlServer(ConnectionString).Options);

    private sealed record Coluna(string Nome, int? Tamanho, string Nulo);

    private static EntidadeTelefoneContatoService Svc(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read) =>
        new(read, new ParametroRepository(context, read));

    [Theory]
    [InlineData(typeof(EntidadeTelefone), "IDGLOENTIDADETELEFONE")]
    [InlineData(typeof(EntidadeContato), "IDGLOENTIDADECONTATO")]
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
        Assert.Equal(pk, entidade.FindPrimaryKey()!.Properties.Single().GetColumnName().ToUpper());
    }

    [Theory]
    [InlineData("EntidadeTelefone", "SELECT ISNULL(MAX(IDGLOENTIDADETELEFONE), 0) AS Value FROM GLOENTIDADETELEFONE")]
    [InlineData("EntidadeContato", "SELECT ISNULL(MAX(IDGLOENTIDADECONTATO), 0) AS Value FROM GLOENTIDADECONTATO")]
    public async Task Sequencial_AcompanhaOMaiorId(string nome, string sqlMaximo)
    {
        await using var read = Leitura();
        Assert.Equal(1, await read.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS Value FROM GLOSEQUENCIAL WHERE NOMEOBJETO = {0}", nome).SingleAsync());
        var numero = await read.Database.SqlQueryRaw<int>(
            "SELECT ISNULL(MAX(i.NUMERO), 0) AS Value FROM GLOSEQUENCIAL s JOIN GLOSEQUENCIALITEM i ON i.IDGLOSEQUENCIAL = s.IDGLOSEQUENCIAL WHERE s.NOMEOBJETO = {0}",
            nome).SingleAsync();
        var maximo = await read.Database.SqlQueryRaw<int>(sqlMaximo).SingleAsync();
        Assert.True(numero >= maximo, $"{numero} < {maximo}");
    }

    [Fact]
    public async Task Par03_DoBancoDeDev_EhLido()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        Assert.False(await Svc(context, read).AceitaCpfInvalidoAsync()); // dev: False
    }

    [Fact]
    public async Task EntidadeReal_IncluiAlteraExclui_TelefoneEContato_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var idEntidade = await read.EntidadeTelefones.AsNoTracking().Where(t => t.IdEntidade != null).MinAsync(t => t.IdEntidade!.Value);
        var entidade = await new EntidadeRepository(context, read).GetCompletoPorIdAsync(idEntidade);
        Assert.NotNull(entidade);
        var fones = entidade!.Telefones.ToList();
        var contatos = entidade.Contatos.ToList();
        Assert.NotEmpty(fones);
        var idTipoContato = (await read.TiposContato.AnyAsync() ? await read.TiposContato.MaxAsync(t => t.IdTipoContato) : 0) + 1000; // dev: sem tipos
        var proximoTel = await read.EntidadeTelefones.MaxAsync(t => t.IdEntidadeTelefone) + 1000;
        var proximoCont = (await read.EntidadeContatos.AnyAsync() ? await read.EntidadeContatos.MaxAsync(c => c.IdEntidadeContato) : 0) + 1000; // dev: sem contatos

        var sequencial = new Mock<IGeradorSequencial>();
        sequencial.Setup(s => s.ProximoAsync("EntidadeTelefone", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(proximoTel);
        sequencial.Setup(s => s.ProximoAsync("EntidadeContato", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(proximoCont);
        // A leitura usa a mesma conexão e transação: enxerga o tipo de contato incluído pelo teste, sem esperar trava.
        await using var transacao = await context.Database.BeginTransactionAsync();
        await using var leituraNaTransacao = new AcessoGlobalReadDbContext(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>()
            .UseSqlServer(context.Database.GetDbConnection()).Options);
        await leituraNaTransacao.Database.UseTransactionAsync(transacao.GetDbTransaction());
        context.TiposContato.Add(new Versatus.AcessoGlobal.Domain.Location.TipoContato { IdTipoContato = idTipoContato, Descricao = "TESTE ROLLBACK" });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var sp = new ServiceCollection().AddSingleton(Svc(context, leituraNaTransacao)).BuildServiceProvider();
        var service = new EntidadeService(new EntidadeRepository(context, read), new ParametroRepository(context, read), sequencial.Object,
            new Mock<IContextoExecucao>().Object, NullLogger<EntidadeService>.Instance, context, sp);

        // 1) os telefones gravados (importados: número na Observação) ficam, o primeiro é alterado; entram um telefone e um contato
        var listaFones = fones.Select(EntidadeTelefoneContatoService.ParaDto).ToList();
        listaFones[0] = listaFones[0] with { Ddd = "65" };
        listaFones.Add(new SalvarEntidadeTelefoneDto { TipoTelefone = (int)TelefoneTipo.Comercial, Ddd = "65", Telefone = "33334444", Observacao = "TESTE ROLLBACK" });
        var listaContatos = contatos.Select(EntidadeTelefoneContatoService.ParaDto).ToList();
        listaContatos.Add(new SalvarEntidadeContatoDto { IdTipoContato = idTipoContato, Nome = "TESTE ROLLBACK", Cpf = "52998224725", Email = "teste@empresa.com.br" });

        var r1 = await service.PrepararTelefonesContatosAsync(idEntidade, listaFones, listaContatos, fones, contatos, default);
        Assert.Empty(r1.Erros);
        service.RastrearTelefonesContatos(idEntidade, r1, fones, contatos);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var fones1 = await context.EntidadeTelefones.AsNoTracking().Where(t => t.IdEntidade == idEntidade).ToListAsync();
        var contatos1 = await context.EntidadeContatos.AsNoTracking().Where(c => c.IdEntidade == idEntidade).ToListAsync();
        Assert.Equal("65", fones1.Single(t => t.IdEntidadeTelefone == fones[0].IdEntidadeTelefone).Ddd);
        Assert.Contains(fones1, t => t.IdEntidadeTelefone == proximoTel && t.TipoTelefone == TelefoneTipo.Comercial);
        Assert.Contains(contatos1, c => c.IdEntidadeContato == proximoCont && c.Cpf == "52998224725");

        // 2) tira os dois novos da lista: exclui
        var r2 = await service.PrepararTelefonesContatosAsync(idEntidade,
            fones1.Where(t => t.IdEntidadeTelefone != proximoTel).Select(EntidadeTelefoneContatoService.ParaDto).ToList(),
            contatos1.Where(c => c.IdEntidadeContato != proximoCont).Select(EntidadeTelefoneContatoService.ParaDto).ToList(),
            fones1, contatos1, default);
        Assert.Empty(r2.Erros);
        Assert.Equal(new[] { proximoTel }, r2.ExcluirTelefones);
        Assert.Equal(new[] { proximoCont }, r2.ExcluirContatos);
        service.RastrearTelefonesContatos(idEntidade, r2, fones1, contatos1);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        var fones2 = await context.EntidadeTelefones.AsNoTracking().Where(t => t.IdEntidade == idEntidade).ToListAsync();
        var contatos2 = await context.EntidadeContatos.AsNoTracking().Where(c => c.IdEntidade == idEntidade).ToListAsync();
        await transacao.RollbackAsync();

        Assert.DoesNotContain(fones2, t => t.IdEntidadeTelefone == proximoTel);
        Assert.DoesNotContain(contatos2, c => c.IdEntidadeContato == proximoCont);
        Assert.Equal(fones[0].Ddd, (await read.EntidadeTelefones.AsNoTracking()
            .SingleAsync(t => t.IdEntidadeTelefone == fones[0].IdEntidadeTelefone)).Ddd); // rollback
    }
}
