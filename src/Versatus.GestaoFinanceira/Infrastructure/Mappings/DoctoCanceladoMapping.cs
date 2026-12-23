using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.GestaoFinanceira.Domain.Documentos;

namespace Versatus.GestaoFinanceira.Infrastructure.Mappings;

// FINDOCTOCANCELADO (10 colunas, todas NOT NULL) — analysis/E4-documento.md §2.6.
public class DoctoCanceladoMapping : IEntityTypeConfiguration<DoctoCancelado>
{
    public void Configure(EntityTypeBuilder<DoctoCancelado> builder)
    {
        builder.ToTable("FINDOCTOCANCELADO");

        // PK (IDFINDOCTOCANCELADO, IDGLOFILIAL) — sequencial por filial.
        builder.HasKey(x => new { x.IdDoctoCancelado, x.IdFilial });

        builder.Property(x => x.IdDoctoCancelado).HasColumnName("IDFINDOCTOCANCELADO").ValueGeneratedNever();
        builder.Property(x => x.IdFilial).HasColumnName("IDGLOFILIAL").ValueGeneratedNever();

        // FK_FINDOCTOCANCELADO_FINDOCUMENTO (IDFINDOCUMENTO, IDGLOFILIAL) — raiz própria, sem navegação.
        builder.Property(x => x.IdDocumento).HasColumnName("IDFINDOCUMENTO").IsRequired();
        builder.HasOne<Documento>()
            .WithMany()
            .HasForeignKey(x => new { x.IdDocumento, x.IdFilial })
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.IdUsuario).HasColumnName("IDGLOUSUARIO").IsRequired();
        builder.Property(x => x.DataMovto).HasColumnName("DATAMOVIMENTO").HasColumnType("datetime").IsRequired();
        builder.Property(x => x.Motivo).HasColumnName("MOTIVO").HasColumnType("text").IsUnicode(false).IsRequired();
        builder.Property(x => x.HoraInclusao).HasColumnName("HORAINCLUSAO").HasColumnType("datetime").IsRequired();
        builder.Property(x => x.DataInclusao).HasColumnName("DATAINCLUSAO").HasColumnType("datetime").IsRequired();
        builder.Property(x => x.IdOrigem).HasColumnName("IDORIGEM").IsRequired();
        builder.Property(x => x.IdProcessoOrigem).HasColumnName("IDPROCESSOORIGEM").HasConversion<int>().IsRequired();

        // Agregado: FK_FINDOCTOCANCELADOPARCELA_FINDOCTOCANCELADO — Artigo V.
        builder.HasMany(x => x.Parcelas)
            .WithOne()
            .HasForeignKey(p => new { p.IdDoctoCancelado, p.IdFilial })
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(x => x.Parcelas).HasField("_parcelas").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
