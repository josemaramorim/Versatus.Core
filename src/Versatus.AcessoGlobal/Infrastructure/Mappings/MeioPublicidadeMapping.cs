using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Commercial;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>GLOMEIOPUBLICIDADE — tamanhos do INFORMATION_SCHEMA (spec_cadastros_cliente_grade §2).</summary>
public class MeioPublicidadeMapping : IEntityTypeConfiguration<MeioPublicidade>
{
    public void Configure(EntityTypeBuilder<MeioPublicidade> builder)
    {
        builder.ToTable("GloMeioPublicidade");
        builder.HasKey(t => t.IdMeioPublicidade);
        builder.Property(t => t.IdMeioPublicidade).HasColumnName("IdGloMeioPublicidade").ValueGeneratedNever();
        builder.Property(t => t.Descricao).HasColumnName("Descricao").HasMaxLength(50).IsRequired();
        builder.Property(t => t.Ativo).HasColumnName("Ativo");
        builder.Property(t => t.IdUsuarioInclusao).HasColumnName("IdGloUsuarioInclusao");
        builder.Property(t => t.DataInclusao).HasColumnName("DataInclusao");
        builder.Property(t => t.HoraInclusao).HasColumnName("HoraInclusao");
        builder.Property(t => t.IdUsuarioAlteracao).HasColumnName("IdGloUsuarioAlteracao");
        builder.Property(t => t.DataAlteracao).HasColumnName("DataAlteracao");
        builder.Property(t => t.HoraAlteracao).HasColumnName("HoraAlteracao");
    }
}
