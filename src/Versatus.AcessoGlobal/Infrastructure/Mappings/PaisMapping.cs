using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Location;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>GLOPAIS — tamanhos e nulidade do INFORMATION_SCHEMA (spec_cadastro_dinamico §3.1).
/// ALIQUOTAREDUCAOCOMPRAGOVERNO não está na classe do legado: não mapeada (default 0 do banco).</summary>
public class PaisMapping : IEntityTypeConfiguration<Pais>
{
    public void Configure(EntityTypeBuilder<Pais> builder)
    {
        builder.ToTable("GloPais");
        builder.HasKey(p => p.IdPais);
        builder.Property(p => p.IdPais).HasColumnName("IdGloPais").ValueGeneratedNever(); // GeradorSequencial "Pais"
        builder.Property(p => p.CodigoBACEN).HasColumnName("CodigoBACEN").HasMaxLength(4).IsRequired(false);
        builder.Property(p => p.Abreviacao).HasColumnName("Abreviacao").HasMaxLength(3).IsRequired(false);
        builder.Property(p => p.Descricao).HasColumnName("Descricao").HasMaxLength(50).IsRequired();
        builder.Property(p => p.Ativo).HasColumnName("Ativo").IsRequired();
        builder.Property(p => p.IdUsuarioInclusao).HasColumnName("IdGloUsuarioInclusao");
        builder.Property(p => p.DataInclusao).HasColumnName("DataInclusao");
        builder.Property(p => p.HoraInclusao).HasColumnName("HoraInclusao");
        builder.Property(p => p.IdUsuarioAlteracao).HasColumnName("IdGloUsuarioAlteracao");
        builder.Property(p => p.DataAlteracao).HasColumnName("DataAlteracao");
        builder.Property(p => p.HoraAlteracao).HasColumnName("HoraAlteracao");
    }
}
