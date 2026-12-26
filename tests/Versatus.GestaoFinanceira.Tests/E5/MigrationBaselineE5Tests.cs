using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Versatus.GestaoFinanceira.Domain.ItensFinanceiros;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.GestaoFinanceira.Infrastructure;
using Versatus.GestaoFinanceira.Infrastructure.Migrations;

namespace Versatus.GestaoFinanceira.Tests.E5;

/// <summary>
/// E5-T02 — entidades e mappings do E5 + baseline vazia antecipada da E5-T08 (decisão do usuário
/// 2026-12-26). Confere a trigger do movimento, as PKs/índices na ordem do banco, o rateio fora do modelo
/// e o FINITEMFINANCEIRO.VALOR anulável (NULL lido como 0).
/// </summary>
public class MigrationBaselineE5Tests
{
    private static readonly string[] TabelasE5 = ["FINMOVIMENTO", "FINITEMFINANCEIRO", "FINITEMFINANCEIROOPERACAO"];

    private static GestaoFinanceiraDbContext Contexto() => new(new DbContextOptionsBuilder<GestaoFinanceiraDbContext>()
        .UseSqlServer("Server=.;Database=nao-conecta", sql => sql.MigrationsHistoryTable(GestaoFinanceiraDbContext.TabelaHistoricoMigrations))
        .Options);

    private static ModelSnapshot Snapshot()
    {
        var tipo = typeof(BaselineE5).Assembly.GetTypes().Single(t => t.IsSubclassOf(typeof(ModelSnapshot)));
        return (ModelSnapshot)Activator.CreateInstance(tipo, nonPublic: true)!;
    }

    private static IEntityType Entidade<T>(GestaoFinanceiraDbContext ctx) => ctx.Model.FindEntityType(typeof(T))!;

    private static IEnumerable<string> Colunas(IReadOnlyList<IProperty> propriedades) => propriedades.Select(p => p.GetColumnName());

    [Fact]
    public void Baseline_NaoCriaNemRemoveTabelas()
    {
        var baseline = new BaselineE5();

        baseline.UpOperations.Should().BeEmpty("as tabelas do legado já existem — nada pode ser criado/alterado");
        baseline.DownOperations.Should().BeEmpty("nunca remover tabelas do legado");
    }

    [Fact]
    public void Baseline_VemDepoisDaBaselineE4()
    {
        using var ctx = Contexto();

        var migrations = ctx.Database.GetMigrations().ToList();

        migrations.Should().HaveCountGreaterThanOrEqualTo(4);
        migrations[3].Should().EndWith("_BaselineE5");
    }

    [Fact]
    public void Snapshot_ContemAsTresTabelasDoE5_SemORateioDoMod02()
    {
        var tabelas = Snapshot().Model.GetEntityTypes().Select(e => e.GetTableName()).ToList();

        tabelas.Should().Contain(TabelasE5);
        tabelas.Should().NotContain(["FINMOVIMENTORATEIO", "GLOMANUTENCAORATEIO"], "o rateio é porta pendente até o MOD-02 migrar (D2)");
    }

    [Fact]
    public void Movimento_DeclaraATriggerDoSaldoDoCaixaBanco()
    {
        using var ctx = Contexto();

        Entidade<MovimentoFinanceiro>(ctx).GetDeclaredTriggers().Select(t => t.GetDatabaseName())
            .Should().Equal("TRGFINMOVIMENTOSALDOCAIXABANCO");
    }

    [Fact]
    public void Movimento_TemAs31ColunasDoBanco()
    {
        using var ctx = Contexto();

        Entidade<MovimentoFinanceiro>(ctx).GetProperties().Should().HaveCount(31);
        Entidade<ItemFinanceiro>(ctx).GetProperties().Should().HaveCount(21);
        Entidade<ItemFinanceiroOperacao>(ctx).GetProperties().Should().HaveCount(11);
    }

    [Fact]
    public void PKs_SeguemAOrdemDeColunasDoLegado()
    {
        using var ctx = Contexto();

        Colunas(Entidade<MovimentoFinanceiro>(ctx).FindPrimaryKey()!.Properties).Should().Equal(["IDFINMOVIMENTO", "IDGLOFILIAL"]);
        Colunas(Entidade<ItemFinanceiro>(ctx).FindPrimaryKey()!.Properties).Should().Equal(["IDFINITEMFINANCEIRO"], "o item é cadastro global, sem filial");
        Colunas(Entidade<ItemFinanceiroOperacao>(ctx).FindPrimaryKey()!.Properties)
            .Should().Equal(["IDGLOOPERACAO", "IDGLOFILIAL", "IDFINITEMFINANCEIRO"]);
    }

    [Fact]
    public void Indices_IguaisAosDoBanco()
    {
        using var ctx = Contexto();

        var movimento = Entidade<MovimentoFinanceiro>(ctx).GetIndexes().ToDictionary(i => i.GetDatabaseName()!);
        Colunas(movimento["IDX_FINMOVIMENTO01"].Properties)
            .Should().Equal(["IDGLOFILIAL", "DATAMOVIMENTO", "IDFINCAIXABANCO", "IDGLOENTIDADE", "IDFINMOVIMENTO"]);
        Colunas(movimento["IDX_FINMOVIMENTO02"].Properties)
            .Should().Equal(["IDGLOFILIAL", "IDPROCESSOORIGEM", "IDORIGEM", "IDFINMOVIMENTO"]);

        var unico = Entidade<ItemFinanceiroOperacao>(ctx).GetIndexes().Single(i => i.GetDatabaseName() == "IDX_FINITEMFINANCEIROOPERACAO1");
        unico.IsUnique.Should().BeTrue();
        Colunas(unico.Properties).Should().Equal(["IDGLOOPERACAO", "IDGLOFILIAL", "IDFINITEMFINANCEIRO", "IDFINCLASSE"]);
    }

    [Fact]
    public void ItemFinanceiro_OperacoesSaoFilhasDoAgregado()
    {
        using var ctx = Contexto();

        var fk = Entidade<ItemFinanceiroOperacao>(ctx).GetForeignKeys()
            .Single(f => f.PrincipalEntityType.ClrType == typeof(ItemFinanceiro));

        Colunas(fk.Properties).Should().Equal(["IDFINITEMFINANCEIRO"]);
        fk.DeleteBehavior.Should().Be(DeleteBehavior.Restrict);
    }

    [Fact]
    public void ItemFinanceiro_ValorAnulavelComoNoBanco_LidoComoZero()
    {
        using var ctx = Contexto();
        var entidade = Entidade<ItemFinanceiro>(ctx);

        var coluna = entidade.GetProperties().Single(p => p.GetColumnName() == "VALOR");
        coluna.Name.Should().Be("ValorColuna");
        coluna.IsNullable.Should().BeTrue("FINITEMFINANCEIRO.VALOR aceita NULL no banco");
        entidade.FindProperty(nameof(ItemFinanceiro.Valor)).Should().BeNull("Valor da base fica fora do modelo");

        var item = new ItemFinanceiro { Valor = 7m };
        var acesso = coluna.PropertyInfo!;
        acesso.GetValue(item).Should().Be(7m, "a gravação envia o Valor");
        acesso.SetValue(item, null);
        item.Valor.Should().Be(0m, "NULL do banco vira 0");
    }

    [Fact]
    public void ItemFinanceiro_NovoNasceAtivo()
    {
        new ItemFinanceiro().Ativo.Should().BeTrue("o legado inicializa ativo = true");
    }
}
