using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.GestaoFinanceira.Domain.Documentos;

namespace Versatus.GestaoFinanceira.Infrastructure.Mappings;

// FINDOCTOMOVTOITEMFINANCEIRO (11 colunas) — analysis/E4-parcela.md §2.4.
// FK para FINITEMFINANCEIRO (E5, ainda não mapeada) fica como int lógico.
public class DoctoMovtoItemFinanceiroMapping : IEntityTypeConfiguration<DoctoMovtoItemFinanceiro>
{
    public void Configure(EntityTypeBuilder<DoctoMovtoItemFinanceiro> builder)
    {
        builder.ToTable("FINDOCTOMOVTOITEMFINANCEIRO");

        // PK (IDFINITEMFINANCEIRO, IDFINDOCUMENTOMOVTO, IDGLOFILIALMOVTO) — sem sequencial.
        builder.HasKey(x => new { x.IdItemFinanceiro, x.IdDocumentoMovto, x.IdFilialMovimento });

        builder.Property(x => x.IdItemFinanceiro).HasColumnName("IDFINITEMFINANCEIRO").ValueGeneratedNever();
        builder.Property(x => x.IdDocumentoMovto).HasColumnName("IDFINDOCUMENTOMOVTO").ValueGeneratedNever();
        builder.Property(x => x.IdFilialMovimento).HasColumnName("IDGLOFILIALMOVTO").ValueGeneratedNever();
        builder.Property(x => x.IdAplicar).HasColumnName("IDAPLICAR").HasConversion<int>().IsRequired();
        builder.Property(x => x.IdAplicacao).HasColumnName("IDAPLICACAO").HasConversion<int>().IsRequired();
        builder.Property(x => x.Dias).HasColumnName("DIAS");
        builder.Property(x => x.Valor).HasColumnName("VALOR").HasPrecision(23, 8).IsRequired();
        builder.Property(x => x.ValorCalculado).HasColumnName("VALORCALCULADO").HasPrecision(23, 8).IsRequired();
        builder.Property(x => x.ValorOriginal).HasColumnName("VALORORIGINAL").HasPrecision(23, 8);
        builder.Property(x => x.ValorCalculadoOriginal).HasColumnName("VALORCALCULADOORIGINAL").HasPrecision(23, 8);
        builder.Property(x => x.AplicarComissao).HasColumnName("APLICARCOMISSAO").IsRequired();
    }
}
