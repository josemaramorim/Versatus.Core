using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.GestaoFinanceira.Infrastructure;
using Versatus.GestaoFinanceira.Infrastructure.Migrations;

namespace Versatus.GestaoFinanceira.Tests.E4;

/// <summary>
/// E4-T03 — entidades e mappings do E4 + baseline vazia antecipada da E4-T10 (decisão do usuário
/// 2026-12-23). Confere no modelo os pontos que a análise marcou como armadilha: trigger da parcela,
/// PKs com ordem de colunas do legado e colunas que o legado nunca grava.
/// </summary>
public class MigrationBaselineE4Tests
{
    private static readonly string[] TabelasE4 =
    [
        "FINDOCUMENTO", "FINDOCUMENTOTRIBUTO", "FINDOCTOITEMFINANCEIRO", "FINDOCUMENTOCARTAO",
        "FINDOCUMENTOCOMISSIONADO", "FINDOCTOCANCELADO", "FINDOCTOCANCELADOPARCELA",
        "FINDOCUMENTOPARCELA", "FINDOCUMENTOMOVTO", "FINDOCTOMOVTOITEMFINANCEIRO",
    ];

    private static GestaoFinanceiraDbContext Contexto() => new(new DbContextOptionsBuilder<GestaoFinanceiraDbContext>()
        .UseSqlServer("Server=.;Database=nao-conecta", sql => sql.MigrationsHistoryTable(GestaoFinanceiraDbContext.TabelaHistoricoMigrations))
        .Options);

    private static ModelSnapshot Snapshot()
    {
        var tipo = typeof(BaselineE4).Assembly.GetTypes().Single(t => t.IsSubclassOf(typeof(ModelSnapshot)));
        return (ModelSnapshot)Activator.CreateInstance(tipo, nonPublic: true)!;
    }

    private static IEntityType Entidade<T>(GestaoFinanceiraDbContext ctx) => ctx.Model.FindEntityType(typeof(T))!;

    private static IEnumerable<string> ColunasDaPk(IEntityType entidade)
        => entidade.FindPrimaryKey()!.Properties.Select(p => p.GetColumnName());

    [Fact]
    public void Baseline_NaoCriaNemRemoveTabelas()
    {
        var baseline = new BaselineE4();

        baseline.UpOperations.Should().BeEmpty("as tabelas do legado já existem — nada pode ser criado/alterado");
        baseline.DownOperations.Should().BeEmpty("nunca remover tabelas do legado");
    }

    [Fact]
    public void Baseline_VemDepoisDaBaselineE2()
    {
        using var ctx = Contexto();

        var migrations = ctx.Database.GetMigrations().ToList();

        migrations.Should().HaveCountGreaterThanOrEqualTo(3);
        migrations[2].Should().EndWith("_BaselineE4");
    }

    [Fact]
    public void Snapshot_ContemAsDezTabelasDoE4_SemAImagemDaParcela()
    {
        var tabelas = Snapshot().Model.GetEntityTypes().Select(e => e.GetTableName()).ToList();

        tabelas.Should().Contain(TabelasE4);
        tabelas.Should().NotContain("FINDOCUMENTOPARCELAIMAGEM", "a imagem do boleto é do E14");
    }

    [Fact]
    public void Parcela_DeclaraATriggerDaEstatisticaDoCliente()
    {
        using var ctx = Contexto();

        Entidade<DocumentoParcela>(ctx).GetDeclaredTriggers().Select(t => t.GetDatabaseName())
            .Should().Equal("TRGFINDOCUMENTOPARCELA");
    }

    [Fact]
    public void PKs_SeguemAOrdemDeColunasDoLegado()
    {
        using var ctx = Contexto();

        ColunasDaPk(Entidade<DocumentoParcela>(ctx)).Should().Equal(["IDGLOFILIAL", "IDFINDOCUMENTOPARCELA"],
            "a PK da parcela tem a filial em 1º");
        ColunasDaPk(Entidade<DocumentoMovto>(ctx)).Should().Equal(["IDFINDOCUMENTOMOVTO", "IDGLOFILIALMOVTO"],
            "a PK do movimento usa a filial do movimento");
        ColunasDaPk(Entidade<DoctoMovtoItemFinanceiro>(ctx)).Should().Equal(["IDFINITEMFINANCEIRO", "IDFINDOCUMENTOMOVTO", "IDGLOFILIALMOVTO"]);
        ColunasDaPk(Entidade<DocumentoTributo>(ctx)).Should().Equal(["IDFINDOCUMENTO", "IDGLOFILIAL", "IDGLOTRIBUTO"]);
        ColunasDaPk(Entidade<DocumentoComissionado>(ctx)).Should().Equal(["IDFINDOCUMENTO", "IDGLOCOMISSIONADO", "IDGLOFILIAL"]);
    }

    [Fact]
    public void ColunasNuncaGravadasPeloLegado_FicamForaDoModelo()
    {
        using var ctx = Contexto();

        Entidade<DocumentoParcela>(ctx).GetProperties().Select(p => p.GetColumnName())
            .Should().NotContain("IDGLOINDICEECONOMICO", "DÚVIDA-E4-9: o legado nunca grava");
        Entidade<DocumentoMovto>(ctx).GetProperties().Select(p => p.GetColumnName())
            .Should().NotContain("IDFINLIQUIDACAOESTORNO", "DÚVIDA-E4-9: o legado nunca grava");
    }

    [Fact]
    public void Movimento_ApontaParaAParcelaPelaFilialDoDocumento()
    {
        using var ctx = Contexto();

        var fk = Entidade<DocumentoMovto>(ctx).GetForeignKeys()
            .Single(f => f.PrincipalEntityType.ClrType == typeof(DocumentoParcela));

        fk.Properties.Select(p => p.GetColumnName()).Should().Equal(["IDGLOFILIAL", "IDFINDOCUMENTOPARCELA"]);
    }
}
