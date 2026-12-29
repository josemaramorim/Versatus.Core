using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Location;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>GLOBAIRRO — tamanhos e nulidade do INFORMATION_SCHEMA (spec_cadastro_cidade_bairro §3.1).</summary>
public class BairroMapping : IEntityTypeConfiguration<Bairro>
{
    public void Configure(EntityTypeBuilder<Bairro> builder)
    {
        builder.ToTable("GloBairro");
        builder.HasKey(b => b.IdBairro);
        builder.Property(b => b.IdBairro).HasColumnName("IdGloBairro").ValueGeneratedNever(); // GeradorSequencial "Bairro"
        builder.Property(b => b.IdCidade).HasColumnName("IdGloCidade").IsRequired();
        builder.Property(b => b.Descricao).HasColumnName("Descricao").HasMaxLength(100).IsRequired();
        builder.Property(b => b.Ativo).HasColumnName("Ativo").IsRequired();
        builder.Property(b => b.Chave).HasColumnName("Chave").HasMaxLength(10).IsRequired(false);
        builder.Property(b => b.Sistema).HasColumnName("Sistema").IsRequired();

        builder.HasOne(b => b.Cidade).WithMany().HasForeignKey(b => b.IdCidade).OnDelete(DeleteBehavior.Restrict);

        builder.Property(b => b.IdUsuarioInclusao).HasColumnName("IdGloUsuarioInclusao");
        builder.Property(b => b.DataInclusao).HasColumnName("DataInclusao");
        builder.Property(b => b.HoraInclusao).HasColumnName("HoraInclusao");
        builder.Property(b => b.IdUsuarioAlteracao).HasColumnName("IdGloUsuarioAlteracao");
        builder.Property(b => b.DataAlteracao).HasColumnName("DataAlteracao");
        builder.Property(b => b.HoraAlteracao).HasColumnName("HoraAlteracao");
    }
}
