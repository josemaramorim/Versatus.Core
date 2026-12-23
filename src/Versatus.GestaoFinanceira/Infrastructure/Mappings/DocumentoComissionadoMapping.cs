using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.GestaoFinanceira.Domain.Documentos;

namespace Versatus.GestaoFinanceira.Infrastructure.Mappings;

// FINDOCUMENTOCOMISSIONADO (4 colunas) — analysis/E4-documento.md §2.5.
// FK para GLOCOMISSIONADO (MOD-02) fica como int lógico.
public class DocumentoComissionadoMapping : IEntityTypeConfiguration<DocumentoComissionado>
{
    public void Configure(EntityTypeBuilder<DocumentoComissionado> builder)
    {
        builder.ToTable("FINDOCUMENTOCOMISSIONADO");

        // PK (IDFINDOCUMENTO, IDGLOCOMISSIONADO, IDGLOFILIAL) — impede comissionado repetido (VAL-E4-23).
        builder.HasKey(x => new { x.IdDocumento, x.IdComissionado, x.IdFilial });

        builder.Property(x => x.IdDocumento).HasColumnName("IDFINDOCUMENTO").ValueGeneratedNever();
        builder.Property(x => x.IdComissionado).HasColumnName("IDGLOCOMISSIONADO").ValueGeneratedNever();
        builder.Property(x => x.IdFilial).HasColumnName("IDGLOFILIAL").ValueGeneratedNever();
        builder.Property(x => x.Percentual).HasColumnName("PERCENTUAL").HasPrecision(8, 4);
    }
}
