using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Location;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>GLOCNAE — tamanhos do INFORMATION_SCHEMA (spec_cadastro_cnae §4).</summary>
public class CnaeMapping : IEntityTypeConfiguration<Cnae>
{
    public void Configure(EntityTypeBuilder<Cnae> builder)
    {
        builder.ToTable("GloCnae");
        builder.HasKey(t => t.IdCnae);
        builder.Property(t => t.IdCnae).HasColumnName("IdGloCnae").ValueGeneratedNever(); // "Cnae"
        builder.Property(t => t.Descricao).HasColumnName("Descricao").HasMaxLength(200).IsRequired();
        builder.Property(t => t.Classificacao).HasColumnName("Classificacao").HasMaxLength(9).IsRequired();
        builder.Property(t => t.ClassificacaoAnterior).HasColumnName("ClassificacaoAnterior").HasMaxLength(7).IsRequired(false);
        builder.Property(t => t.Ativo).HasColumnName("Ativo");
        builder.Property(t => t.IdUsuarioInclusao).HasColumnName("IdGloUsuarioInclusao");
        builder.Property(t => t.DataInclusao).HasColumnName("DataInclusao");
        builder.Property(t => t.HoraInclusao).HasColumnName("HoraInclusao");
        builder.Property(t => t.IdUsuarioAlteracao).HasColumnName("IdGloUsuarioAlteracao");
        builder.Property(t => t.DataAlteracao).HasColumnName("DataAlteracao");
        builder.Property(t => t.HoraAlteracao).HasColumnName("HoraAlteracao");
    }
}
