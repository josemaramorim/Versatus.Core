using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Commercial;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>GLOTIPOBEM — tamanhos do INFORMATION_SCHEMA (spec_cadastros_cliente_grade §2).</summary>
public class TipoBemMapping : IEntityTypeConfiguration<TipoBem>
{
    public void Configure(EntityTypeBuilder<TipoBem> builder)
    {
        builder.ToTable("GloTipoBem");
        builder.HasKey(t => t.IdTipoBem);
        builder.Property(t => t.IdTipoBem).HasColumnName("IdGloTipoBem").ValueGeneratedNever();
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
