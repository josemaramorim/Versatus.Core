using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Location;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>GLOTIPOLOGRADOURO — tamanhos do INFORMATION_SCHEMA (spec_cadastro_dinamico §3.1).</summary>
public class TipoLogradouroMapping : IEntityTypeConfiguration<TipoLogradouro>
{
    public void Configure(EntityTypeBuilder<TipoLogradouro> builder)
    {
        builder.ToTable("GloTipoLogradouro");
        builder.HasKey(t => t.IdTipoLogradouro);
        builder.Property(t => t.IdTipoLogradouro).HasColumnName("IdGloTipoLogradouro").ValueGeneratedNever(); // "TipoLogradouro"
        builder.Property(t => t.Abreviacao).HasColumnName("Abreviacao").HasMaxLength(5).IsRequired(false);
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
