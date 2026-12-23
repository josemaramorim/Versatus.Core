using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.GestaoFinanceira.Domain.Documentos;

namespace Versatus.GestaoFinanceira.Infrastructure.Mappings;

// FINDOCTOITEMFINANCEIRO (9 colunas) — analysis/E4-documento.md §2.3.
// FK para FINITEMFINANCEIRO (E5, ainda não mapeada) fica como int lógico.
public class DoctoItemFinanceiroMapping : IEntityTypeConfiguration<DoctoItemFinanceiro>
{
    public void Configure(EntityTypeBuilder<DoctoItemFinanceiro> builder)
    {
        builder.ToTable("FINDOCTOITEMFINANCEIRO");

        // PK (IDFINDOCTOITEMFINANCEIRO, IDGLOFILIAL) — sequencial por filial.
        builder.HasKey(x => new { x.IdDoctoItemFinanceiro, x.IdFilial });

        builder.Property(x => x.IdDoctoItemFinanceiro).HasColumnName("IDFINDOCTOITEMFINANCEIRO").ValueGeneratedNever();
        builder.Property(x => x.IdFilial).HasColumnName("IDGLOFILIAL").ValueGeneratedNever();
        builder.Property(x => x.IdDocumento).HasColumnName("IDFINDOCUMENTO").IsRequired();
        builder.Property(x => x.IdItemFinanceiro).HasColumnName("IDFINITEMFINANCEIRO").IsRequired();
        builder.Property(x => x.IdAplicar).HasColumnName("IDAPLICAR").HasConversion<int>().IsRequired();
        builder.Property(x => x.IdAplicacao).HasColumnName("IDAPLICACAO").HasConversion<int>().IsRequired();
        builder.Property(x => x.Dias).HasColumnName("DIAS");
        builder.Property(x => x.Valor).HasColumnName("VALOR").HasPrecision(23, 8).IsRequired();
        builder.Property(x => x.AplicarComissao).HasColumnName("APLICARCOMISSAO");

        // IDX_FINDOCTOITEMFINANCEIRO01 — UNIQUE: o mesmo item uma vez por documento (VAL-E4-19).
        builder.HasIndex(x => new { x.IdFilial, x.IdDocumento, x.IdItemFinanceiro })
            .IsUnique()
            .HasDatabaseName("IDX_FINDOCTOITEMFINANCEIRO01");

        // Da base, sem coluna (vêm do cadastro do item).
        builder.Ignore(x => x.IdCalculo);
        builder.Ignore(x => x.IdIndiceEconomico);
    }
}
