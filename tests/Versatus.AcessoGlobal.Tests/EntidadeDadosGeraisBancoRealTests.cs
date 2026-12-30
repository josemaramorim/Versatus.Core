using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Infrastructure;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// spec_entidade_dados_gerais no banco de dev: cada enumerado (Regra 19) contra o GLOTIPOENUMERADO, as colunas novas
/// contra o INFORMATION_SCHEMA e a gravação dos códigos (0 = não informado) — sempre com rollback. O CI pula.
/// </summary>
[Collection(BancoRealColecao.Nome)]
[Trait("Categoria", "BancoReal")]
public class EntidadeDadosGeraisBancoRealTests
{
    private static string ConnectionString => Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION")
        ?? throw new InvalidOperationException("Defina a variável de ambiente VERSATUS_SQL_CONNECTION para rodar os testes de banco real.");

    private static AcessoGlobalDbContext Escrita() =>
        new(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlServer(ConnectionString).Options);

    private sealed record Coluna(string Nome, string Nulo);

    [Theory]
    [InlineData(typeof(SexoTipo), 199)]
    [InlineData(typeof(EstadoCivilTipo), 202)]
    [InlineData(typeof(RegimeTributarioTipo), 192)]
    [InlineData(typeof(EnquadramentoTipo), 90)]
    [InlineData(typeof(IndicadorContribuinteICMS), 1147)]
    [InlineData(typeof(StatusCnpjCpf), 94)]
    [InlineData(typeof(TipoValidacaoCampo), 1160)]
    public async Task Regra19_EnumIgualAoGloTipoEnumerado(Type tipo, int umCodigo)
    {
        await using var context = Escrita();
        var banco = await context.Database.SqlQueryRaw<int>(
            "SELECT IDGLOTIPOENUMERADO AS Value FROM GLOTIPOENUMERADO WHERE IDGLOTIPOENUMERADOPAI = " +
            "(SELECT IDGLOTIPOENUMERADOPAI FROM GLOTIPOENUMERADO WHERE IDGLOTIPOENUMERADO = {0})", umCodigo).ToListAsync();
        var codigos = Enum.GetValues(tipo).Cast<object>().Select(Convert.ToInt32).ToList();
        Assert.Equal(banco.OrderBy(x => x), codigos.OrderBy(x => x));
    }

    [Theory]
    [InlineData(typeof(DadosPessoaFisica))]
    [InlineData(typeof(DadosPessoaJuridica))]
    [InlineData(typeof(Entidade))]
    public async Task Mapping_ColunasENulidade_BatemComOBanco(Type tipo)
    {
        await using var context = Escrita();
        var entidade = context.Model.FindEntityType(tipo)!;
        var colunas = await context.Database.SqlQueryRaw<Coluna>(
            "SELECT COLUMN_NAME AS Nome, IS_NULLABLE AS Nulo FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = {0}",
            entidade.GetTableName()!.ToUpper()).ToListAsync();
        var banco = colunas.ToDictionary(c => c.Nome.ToUpper());
        var erros = new List<string>();
        foreach (var p in entidade.GetProperties())
        {
            var nome = p.GetColumnName().ToUpper();
            if (!banco.TryGetValue(nome, out var c)) { erros.Add($"{nome}: não existe"); continue; }
            if (nome == "OBRA") continue; // RV-55: OBRA aceita NULL no banco e IsObra é bool (nenhuma linha NULL no dev)
            if (p.IsNullable != (c.Nulo == "YES")) erros.Add($"{nome}: nulidade");
        }
        Assert.Empty(erros);
    }

    [Fact]
    public async Task Fisica_GravaCodigosDoLegado_E0ParaNaoInformado()
    {
        await using var context = Escrita();
        await using var tx = await context.Database.BeginTransactionAsync();
        var f = await context.Set<DadosPessoaFisica>().OrderBy(x => x.IdEntidade).FirstAsync();
        f.Sexo = SexoTipo.Feminino;
        f.EstadoCivil = null;
        await context.SaveChangesAsync();
        var gravado = await context.Database.SqlQueryRaw<string>(
            "SELECT CAST(ISNULL(IDSEXO,-1) AS varchar) + ',' + CAST(ISNULL(IDESTADOCIVIL,-1) AS varchar) AS Value FROM GLOENTIDADEFISICA WHERE IDGLOENTIDADE = {0}",
            f.IdEntidade).SingleAsync();
        Assert.Equal("200,0", gravado);

        context.ChangeTracker.Clear();
        var lida = await context.Set<DadosPessoaFisica>().SingleAsync(x => x.IdEntidade == f.IdEntidade);
        Assert.Equal((SexoTipo.Feminino, (EstadoCivilTipo?)null), (lida.Sexo!.Value, lida.EstadoCivil));
        await tx.RollbackAsync();
    }
}
