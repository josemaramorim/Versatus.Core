using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.GestaoFinanceira.Domain.Documentos;

namespace Versatus.GestaoFinanceira.Infrastructure.Mappings;

// FINDOCUMENTOCARTAO (6 colunas) — analysis/E4-documento.md §2.4. A FK 1:1 para o documento está
// em DocumentoMapping.
public class DocumentoCartaoMapping : IEntityTypeConfiguration<DocumentoCartao>
{
    public void Configure(EntityTypeBuilder<DocumentoCartao> builder)
    {
        builder.ToTable("FINDOCUMENTOCARTAO");

        // PK (IDFINDOCUMENTO, IDGLOFILIAL) — a mesma do documento.
        builder.HasKey(x => new { x.IdDocumento, x.IdFilial });

        builder.Property(x => x.IdDocumento).HasColumnName("IDFINDOCUMENTO").ValueGeneratedNever();
        builder.Property(x => x.IdFilial).HasColumnName("IDGLOFILIAL").ValueGeneratedNever();
        builder.Property(x => x.IdBandeiraCartao).HasColumnName("IDGLOBANDEIRACARTAO").IsRequired();
        builder.Property(x => x.NumeroAutorizacao).HasColumnName("NUMEROAUTORIZACAO").HasMaxLength(20).IsUnicode(false);
        builder.Property(x => x.TipoCartao).HasColumnName("IDTIPOCARTAO").HasConversion<int>().IsRequired();
        builder.Property(x => x.Taxa).HasColumnName("TAXA").HasPrecision(23, 8);
    }
}
