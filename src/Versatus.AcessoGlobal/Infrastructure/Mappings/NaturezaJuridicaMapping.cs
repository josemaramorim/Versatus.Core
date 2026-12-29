using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Location;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>GLONATUREZAJURIDICA — tamanhos do INFORMATION_SCHEMA (spec_cadastro_natureza_grau §4).</summary>
public class NaturezaJuridicaMapping : IEntityTypeConfiguration<NaturezaJuridica>
{
    public void Configure(EntityTypeBuilder<NaturezaJuridica> builder)
    {
        builder.ToTable("GloNaturezaJuridica");
        builder.HasKey(t => t.IdNaturezaJuridica);
        builder.Property(t => t.IdNaturezaJuridica).HasColumnName("IdGloNaturezaJuridica").ValueGeneratedNever(); // "NaturezaJuridica"
        builder.Property(t => t.Descricao).HasColumnName("Descricao").HasMaxLength(100).IsRequired();
        builder.Property(t => t.Classificacao).HasColumnName("Classificacao").HasMaxLength(5).IsRequired(false);
        builder.Property(t => t.Ativo).HasColumnName("Ativo");
        builder.Property(t => t.TipoNaturezaJuridica).HasColumnName("IdIndicadorNaturezaJuridica");
        builder.Property(t => t.IdTipoEnteGovernamental).HasColumnName("IdTipoEnteGovernamental");
        builder.Property(t => t.IdUsuarioInclusao).HasColumnName("IdGloUsuarioInclusao");
        builder.Property(t => t.DataInclusao).HasColumnName("DataInclusao");
        builder.Property(t => t.HoraInclusao).HasColumnName("HoraInclusao");
        builder.Property(t => t.IdUsuarioAlteracao).HasColumnName("IdGloUsuarioAlteracao");
        builder.Property(t => t.DataAlteracao).HasColumnName("DataAlteracao");
        builder.Property(t => t.HoraAlteracao).HasColumnName("HoraAlteracao");
    }
}
