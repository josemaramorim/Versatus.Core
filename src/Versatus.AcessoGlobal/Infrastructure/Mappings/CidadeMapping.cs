using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Location;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>GLOCIDADE — tamanhos e nulidade do INFORMATION_SCHEMA (spec_cadastro_cidade_bairro §3.1).
/// ALIQUOTAREDUCAOCOMPRAGOVERNO não está na classe do legado: não mapeada (RV-46).</summary>
public class CidadeMapping : IEntityTypeConfiguration<Cidade>
{
    public void Configure(EntityTypeBuilder<Cidade> builder)
    {
        builder.ToTable("GloCidade");
        builder.HasKey(c => c.IdCidade);
        builder.Property(c => c.IdCidade).HasColumnName("IdGloCidade").ValueGeneratedNever(); // GeradorSequencial "Cidade"
        builder.Property(c => c.Uf).HasColumnName("Uf").HasMaxLength(2).IsRequired();
        builder.Property(c => c.IdPais).HasColumnName("IdGloPais").IsRequired();
        builder.Property(c => c.Descricao).HasColumnName("Descricao").HasMaxLength(50).IsRequired();
        builder.Property(c => c.Cep).HasColumnName("Cep").HasMaxLength(8).IsRequired(false);
        builder.Property(c => c.Ativo).HasColumnName("Ativo").IsRequired();
        builder.Property(c => c.CodigoIBGE).HasColumnName("CodigoIBGE").HasMaxLength(7).IsRequired(false);
        builder.Property(c => c.Chave).HasColumnName("Chave").HasMaxLength(10).IsRequired(false);
        builder.Property(c => c.CodigoCidade).HasColumnName("CodigoCidade");
        builder.Property(c => c.CodigoCidadeSubdistrito).HasColumnName("CodigoCidadeSubdistrito");
        builder.Property(c => c.Sistema).HasColumnName("Sistema").IsRequired();
        builder.Property(c => c.Latitude).HasColumnName("Latitude").HasPrecision(23, 8);
        builder.Property(c => c.Longitude).HasColumnName("Longitude").HasPrecision(23, 8);
        builder.Property(c => c.IdTipoCidade).HasColumnName("IdTipoCidade").IsRequired();

        builder.HasOne(c => c.Pais).WithMany().HasForeignKey(c => c.IdPais).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.Estado).WithMany().HasForeignKey(c => c.Uf).HasPrincipalKey(e => e.Uf).OnDelete(DeleteBehavior.Restrict);

        builder.Property(c => c.IdUsuarioInclusao).HasColumnName("IdGloUsuarioInclusao");
        builder.Property(c => c.DataInclusao).HasColumnName("DataInclusao");
        builder.Property(c => c.HoraInclusao).HasColumnName("HoraInclusao");
        builder.Property(c => c.IdUsuarioAlteracao).HasColumnName("IdGloUsuarioAlteracao");
        builder.Property(c => c.DataAlteracao).HasColumnName("DataAlteracao");
        builder.Property(c => c.HoraAlteracao).HasColumnName("HoraAlteracao");
    }
}
