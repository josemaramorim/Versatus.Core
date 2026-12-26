using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.GestaoFinanceira.Domain.ItensFinanceiros;

namespace Versatus.GestaoFinanceira.Infrastructure.Mappings;

// FINITEMFINANCEIROOPERACAO (11 colunas) — analysis/E5-item-rateio.md §2.2.
// FKs para GLOOPERACAOFILIAL, FINCLASSE, GLOHISTORICOPADRAO e usuários ficam como int lógico (Artigo VIII).
public class ItemFinanceiroOperacaoMapping : IEntityTypeConfiguration<ItemFinanceiroOperacao>
{
    public void Configure(EntityTypeBuilder<ItemFinanceiroOperacao> builder)
    {
        builder.ToTable("FINITEMFINANCEIROOPERACAO");

        // PK_FINITEMFINANCEIROOPERACAO (IDGLOOPERACAO, IDGLOFILIAL, IDFINITEMFINANCEIRO) — sem sequencial.
        builder.HasKey(x => new { x.IdOperacao, x.IdFilial, x.IdItemFinanceiro });

        builder.Property(x => x.IdOperacao).HasColumnName("IDGLOOPERACAO").ValueGeneratedNever();
        builder.Property(x => x.IdFilial).HasColumnName("IDGLOFILIAL").ValueGeneratedNever();
        builder.Property(x => x.IdItemFinanceiro).HasColumnName("IDFINITEMFINANCEIRO").ValueGeneratedNever();
        builder.Property(x => x.IdClasse).HasColumnName("IDFINCLASSE");
        builder.Property(x => x.IdHistoricoPadrao).HasColumnName("IDGLOHISTORICOPADRAO");

        // IDX_FINITEMFINANCEIROOPERACAO1 — UNIQUE, igual ao do banco.
        builder.HasIndex(x => new { x.IdOperacao, x.IdFilial, x.IdItemFinanceiro, x.IdClasse })
            .IsUnique()
            .HasDatabaseName("IDX_FINITEMFINANCEIROOPERACAO1");

        // Auditoria
        builder.Property(x => x.IdUsuarioInclusao).HasColumnName("IDGLOUSUARIOINCLUSAO");
        builder.Property(x => x.DataInclusao).HasColumnName("DATAINCLUSAO").HasColumnType("datetime");
        builder.Property(x => x.HoraInclusao).HasColumnName("HORAINCLUSAO").HasColumnType("datetime");
        builder.Property(x => x.IdUsuarioAlteracao).HasColumnName("IDGLOUSUARIOALTERACAO");
        builder.Property(x => x.DataAlteracao).HasColumnName("DATAALTERACAO").HasColumnType("datetime");
        builder.Property(x => x.HoraAlteracao).HasColumnName("HORAALTERACAO").HasColumnType("datetime");
    }
}
