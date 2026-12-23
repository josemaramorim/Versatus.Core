using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.GestaoFinanceira.Domain.Documentos;

namespace Versatus.GestaoFinanceira.Infrastructure.Mappings;

// FINDOCUMENTOTRIBUTO (7 colunas) — analysis/E4-documento.md §2.2.
// FK para FINCLASSE (E5, ainda não mapeada) e GLOTRIBUTO ficam como int lógico.
public class DocumentoTributoMapping : IEntityTypeConfiguration<DocumentoTributo>
{
    public void Configure(EntityTypeBuilder<DocumentoTributo> builder)
    {
        builder.ToTable("FINDOCUMENTOTRIBUTO");

        // PK (IDFINDOCUMENTO, IDGLOFILIAL, IDGLOTRIBUTO) — impede tributo repetido (Q9).
        builder.HasKey(x => new { x.IdDocumento, x.IdFilial, x.IdTributo });

        builder.Property(x => x.IdDocumento).HasColumnName("IDFINDOCUMENTO").ValueGeneratedNever();
        builder.Property(x => x.IdFilial).HasColumnName("IDGLOFILIAL").ValueGeneratedNever();
        builder.Property(x => x.IdTributo).HasColumnName("IDGLOTRIBUTO").ValueGeneratedNever();
        builder.Property(x => x.IdClasse).HasColumnName("IDFINCLASSE");
        builder.Property(x => x.BaseCalculo).HasColumnName("BASECALCULO").HasPrecision(23, 8).IsRequired();
        builder.Property(x => x.Percentual).HasColumnName("PERCENTUAL").HasPrecision(12, 8).IsRequired();
        builder.Property(x => x.Valor).HasColumnName("VALOR").HasPrecision(23, 8).IsRequired();
    }
}
