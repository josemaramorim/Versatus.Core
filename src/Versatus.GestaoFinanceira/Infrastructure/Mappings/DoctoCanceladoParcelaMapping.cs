using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.GestaoFinanceira.Domain.Documentos;

namespace Versatus.GestaoFinanceira.Infrastructure.Mappings;

// FINDOCTOCANCELADOPARCELA (5 colunas) — analysis/E4-documento.md §2.7.
public class DoctoCanceladoParcelaMapping : IEntityTypeConfiguration<DoctoCanceladoParcela>
{
    public void Configure(EntityTypeBuilder<DoctoCanceladoParcela> builder)
    {
        builder.ToTable("FINDOCTOCANCELADOPARCELA");

        // PK (IDFINDOCTOCANCELADOPARCELA, IDGLOFILIAL) — sequencial por filial.
        builder.HasKey(x => new { x.IdDoctoCanceladoParcela, x.IdFilial });

        builder.Property(x => x.IdDoctoCanceladoParcela).HasColumnName("IDFINDOCTOCANCELADOPARCELA").ValueGeneratedNever();
        builder.Property(x => x.IdFilial).HasColumnName("IDGLOFILIAL").ValueGeneratedNever();
        builder.Property(x => x.IdDoctoCancelado).HasColumnName("IDFINDOCTOCANCELADO").IsRequired();

        // FK_FINDOCTOCANCELADOPARCELA_FINDOCUMENTOPARCELA (IDGLOFILIAL, IDFINDOCUMENTOPARCELA) — filial em 1º.
        builder.Property(x => x.IdDocumentoParcela).HasColumnName("IDFINDOCUMENTOPARCELA").IsRequired();
        builder.HasOne<DocumentoParcela>()
            .WithMany()
            .HasForeignKey(x => new { x.IdFilial, x.IdDocumentoParcela })
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.ValorPendente).HasColumnName("VALORPENDENTE").HasPrecision(23, 8);
    }
}
