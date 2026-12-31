using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Classification;
using Versatus.AcessoGlobal.Domain.Entities;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>GLOREPRESENTANTE — spec_entidade_representante §2 (colunas conferidas no banco de dev).</summary>
public class RepresentanteMapping : IEntityTypeConfiguration<Representante>
{
    public void Configure(EntityTypeBuilder<Representante> builder)
    {
        builder.ToTable("GloRepresentante");
        builder.HasKey(r => r.IdRepresentante);
        builder.Property(r => r.IdRepresentante).HasColumnName("IdGloRepresentante").ValueGeneratedNever();
        builder.Property(r => r.IdCategoria).HasColumnName("IdGloCategoria");
        builder.Property(r => r.Ativo).HasColumnName("Ativo").IsRequired();
        builder.Property(r => r.IdUsuarioInclusao).HasColumnName("IdGloUsuarioInclusao");
        builder.Property(r => r.DataInclusao).HasColumnName("DataInclusao").HasColumnType("datetime");
        builder.Property(r => r.HoraInclusao).HasColumnName("HoraInclusao").HasColumnType("datetime");
        builder.Property(r => r.IdUsuarioAlteracao).HasColumnName("IdGloUsuarioAlteracao");
        builder.Property(r => r.DataAlteracao).HasColumnName("DataAlteracao").HasColumnType("datetime");
        builder.Property(r => r.HoraAlteracao).HasColumnName("HoraAlteracao").HasColumnType("datetime");

        builder.HasOne<Entidade>().WithOne().HasForeignKey<Representante>(r => r.IdRepresentante).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Categoria>().WithMany().HasForeignKey(r => r.IdCategoria).OnDelete(DeleteBehavior.Restrict);
    }
}
