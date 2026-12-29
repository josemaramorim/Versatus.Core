using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Location;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>GLOTIPOCONTATO — tamanhos do INFORMATION_SCHEMA (spec_cadastro_tipo_contato §4).</summary>
public class TipoContatoMapping : IEntityTypeConfiguration<TipoContato>
{
    public void Configure(EntityTypeBuilder<TipoContato> builder)
    {
        builder.ToTable("GloTipoContato");
        builder.HasKey(t => t.IdTipoContato);
        builder.Property(t => t.IdTipoContato).HasColumnName("IdGloTipoContato").ValueGeneratedNever(); // "TipoContato"
        builder.Property(t => t.Descricao).HasColumnName("Descricao").HasMaxLength(30).IsRequired();
        builder.Property(t => t.Ativo).HasColumnName("Ativo");
        builder.Property(t => t.IdUsuarioInclusao).HasColumnName("IdGloUsuarioInclusao");
        builder.Property(t => t.DataInclusao).HasColumnName("DataInclusao");
        builder.Property(t => t.HoraInclusao).HasColumnName("HoraInclusao");
        builder.Property(t => t.IdUsuarioAlteracao).HasColumnName("IdGloUsuarioAlteracao");
        builder.Property(t => t.DataAlteracao).HasColumnName("DataAlteracao");
        builder.Property(t => t.HoraAlteracao).HasColumnName("HoraAlteracao");
    }
}
