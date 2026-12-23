using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Versatus.GestaoFinanceira.Infrastructure;
using Versatus.GestaoFinanceira.Infrastructure.Migrations;

namespace Versatus.GestaoFinanceira.Tests.E2;

/// <summary>
/// E2-T07 — a baseline do E2 é vazia (schema-first: as tabelas FINDOMINIO* do legado já existem), vem
/// depois da BaselineE3 e o snapshot passa a ter o modelo do E2 (7 tabelas + 2 views só de leitura).
/// </summary>
public class MigrationBaselineE2Tests
{
    private static readonly string[] TabelasE2 =
    [
        "FINDOMINIO", "FINDOMINIOPERIODO", "FINDOMINIOPERIODOLANCTO", "FINDOMINIOPERIODOFECHAMENTO",
        "FINDOMINIOPERIODOFORMAPAGTO", "FINDOMINIOUSUARIO", "FINDOMINIORESPONSAVEL",
    ];

    private static ModelSnapshot Snapshot()
    {
        // O snapshot gerado pelo EF é internal: instancia pelo tipo.
        var tipo = typeof(BaselineE2).Assembly.GetTypes().Single(t => t.IsSubclassOf(typeof(ModelSnapshot)));
        return (ModelSnapshot)Activator.CreateInstance(tipo, nonPublic: true)!;
    }

    [Fact]
    public void Baseline_NaoCriaNemRemoveTabelas()
    {
        var baseline = new BaselineE2();

        baseline.UpOperations.Should().BeEmpty("as tabelas do legado já existem — nada pode ser criado/alterado");
        baseline.DownOperations.Should().BeEmpty("nunca remover tabelas do legado");
    }

    [Fact]
    public void Baseline_VemDepoisDaBaselineE3()
    {
        using var ctx = new GestaoFinanceiraDbContext(new DbContextOptionsBuilder<GestaoFinanceiraDbContext>()
            .UseSqlServer("Server=.;Database=nao-conecta", sql => sql.MigrationsHistoryTable(GestaoFinanceiraDbContext.TabelaHistoricoMigrations))
            .Options);

        var migrations = ctx.Database.GetMigrations().ToList();

        // As baselines dos épicos seguintes vêm depois (E4-T03 acrescentou a BaselineE4).
        migrations.Should().HaveCountGreaterThanOrEqualTo(2);
        migrations[0].Should().EndWith("_BaselineE3");
        migrations[1].Should().EndWith("_BaselineE2");
    }

    [Fact]
    public void Snapshot_ContemAsSeteTabelasDoE2EAsDuasViewsSemTabela()
    {
        var entidades = Snapshot().Model.GetEntityTypes().ToList();

        entidades.Select(e => e.GetTableName()).Should().Contain(TabelasE2);
        entidades.Select(e => e.GetViewName()).Where(v => v is not null)
            .Should().BeEquivalentTo(["VWLDOMINIOUSUARIOSUPRIMENTOSANGRIA", "VWRESUMODOMINIOPERIODOFORMAPAGTO"]);
        entidades.Where(e => e.GetViewName() is not null).Select(e => e.GetTableName()).Should().AllSatisfy(t => t.Should().BeNull(),
            "view não vira tabela");
    }

    [Fact]
    public void Snapshot_SemPendencias_ModeloAtualIgualAoSnapshot()
    {
        using var ctx = new GestaoFinanceiraDbContext(new DbContextOptionsBuilder<GestaoFinanceiraDbContext>()
            .UseSqlServer("Server=.;Database=nao-conecta")
            .Options);

        ctx.Database.HasPendingModelChanges().Should().BeFalse("toda mudança do modelo precisa de migration");
    }
}
