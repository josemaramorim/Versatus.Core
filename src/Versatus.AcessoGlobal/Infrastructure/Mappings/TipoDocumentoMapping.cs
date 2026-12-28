using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Entities;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

// Origem: acesso.global/TipoDocumento.cs ([TableName("GloTipoDocumento")], [TableColumn] de cada propriedade).
// Colunas conferidas no INFORMATION_SCHEMA do banco de dev (E5-T09b0b). IDGLOSERIEDOCUMENTO não é mapeada
// (o legado não a usa); a alteração não a toca.
public class TipoDocumentoMapping : IEntityTypeConfiguration<TipoDocumento>
{
    public void Configure(EntityTypeBuilder<TipoDocumento> builder)
    {
        builder.ToTable("GLOTIPODOCUMENTO");

        builder.HasKey(t => t.IdTipoDocumento);

        builder.Property(t => t.IdTipoDocumento)
            .HasColumnName("IDGLOTIPODOCUMENTO")
            .ValueGeneratedNever();

        builder.Property(t => t.Descricao)
            .HasColumnName("DESCRICAO")
            .HasMaxLength(100)
            .IsUnicode(false)
            .IsRequired();

        builder.Property(t => t.SiglaDocumento)
            .HasColumnName("SIGLADOCUMENTO")
            .HasMaxLength(5)
            .IsUnicode(false)
            .IsRequired();

        // smallint: a convenção bool↔short do AcessoGlobalDbContext faz a conversão.
        builder.Property(t => t.Ativo).HasColumnName("ATIVO").IsRequired();
        builder.Property(t => t.Sequencial).HasColumnName("SEQUENCIAL").IsRequired();

        builder.Property(t => t.IdDisponibilidade).HasColumnName("IDDISPONIBILIDADE").IsRequired();

        builder.Property(t => t.IdUsuarioInclusao).HasColumnName("IDGLOUSUARIOINCLUSAO");
        builder.Property(t => t.DataInclusao).HasColumnName("DATAINCLUSAO");
        builder.Property(t => t.HoraInclusao).HasColumnName("HORAINCLUSAO");
        builder.Property(t => t.IdUsuarioAlteracao).HasColumnName("IDGLOUSUARIOALTERACAO");
        builder.Property(t => t.DataAlteracao).HasColumnName("DATAALTERACAO");
        builder.Property(t => t.HoraAlteracao).HasColumnName("HORAALTERACAO");
    }
}
