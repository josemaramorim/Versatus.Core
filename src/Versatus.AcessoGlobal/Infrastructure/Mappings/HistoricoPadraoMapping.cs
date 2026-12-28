using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Entities;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

// Origem: acesso.global/HistoricoPadrao.cs ([TableName("GloHistoricoPadrao")], [TableColumn] de cada propriedade).
// Colunas conferidas no INFORMATION_SCHEMA do banco de dev (E5-T09b0a).
public class HistoricoPadraoMapping : IEntityTypeConfiguration<HistoricoPadrao>
{
    public void Configure(EntityTypeBuilder<HistoricoPadrao> builder)
    {
        builder.ToTable("GLOHISTORICOPADRAO");

        builder.HasKey(h => h.IdHistoricoPadrao);

        builder.Property(h => h.IdHistoricoPadrao)
            .HasColumnName("IDGLOHISTORICOPADRAO")
            .ValueGeneratedNever();

        builder.Property(h => h.IdProcesso).HasColumnName("IDPROCESSO");

        builder.Property(h => h.Descricao)
            .HasColumnName("DESCRICAO")
            .HasMaxLength(100)
            .IsUnicode(false)
            .IsRequired();

        builder.Property(h => h.TextoPadrao)
            .HasColumnName("TEXTOPADRAO")
            .HasColumnType("text");

        // smallint: a convenção bool↔short do AcessoGlobalDbContext faz a conversão.
        builder.Property(h => h.Ativo)
            .HasColumnName("ATIVO")
            .IsRequired();

        builder.Property(h => h.IdUsuarioInclusao).HasColumnName("IDGLOUSUARIOINCLUSAO");
        builder.Property(h => h.DataInclusao).HasColumnName("DATAINCLUSAO");
        builder.Property(h => h.HoraInclusao).HasColumnName("HORAINCLUSAO");
        builder.Property(h => h.IdUsuarioAlteracao).HasColumnName("IDGLOUSUARIOALTERACAO");
        builder.Property(h => h.DataAlteracao).HasColumnName("DATAALTERACAO");
        builder.Property(h => h.HoraAlteracao).HasColumnName("HORAALTERACAO");
    }
}
