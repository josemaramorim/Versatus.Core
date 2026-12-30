using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Entities;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>GLOENTIDADEEMPRESA — colunas do banco de dev (spec_entidade_cnaes_empresas §1).</summary>
public class EntidadeEmpresaMapping : IEntityTypeConfiguration<EntidadeEmpresa>
{
    public void Configure(EntityTypeBuilder<EntidadeEmpresa> builder)
    {
        builder.ToTable("GloEntidadeEmpresa");
        builder.HasKey(e => new { e.IdEmpresa, e.IdEntidade });
        builder.Property(e => e.IdEmpresa).HasColumnName("IdGloEmpresa").ValueGeneratedNever();
        builder.Property(e => e.IdEntidade).HasColumnName("IdGloEntidade").ValueGeneratedNever();
        builder.Property(e => e.Ativo).HasColumnName("Ativo").IsRequired();
        builder.Property(e => e.IdUsuarioInclusao).HasColumnName("IdGloUsuarioInclusao");
        builder.Property(e => e.IdUsuarioAlteracao).HasColumnName("IdGloUsuarioAlteracao");
        builder.Property(e => e.DataInclusao).HasColumnName("DataInclusao").HasColumnType("datetime");
        builder.Property(e => e.HoraInclusao).HasColumnName("HoraInclusao").HasColumnType("datetime");
        builder.Property(e => e.DataAlteracao).HasColumnName("DataAlteracao").HasColumnType("datetime");
        builder.Property(e => e.HoraAlteracao).HasColumnName("HoraAlteracao").HasColumnType("datetime");

        builder.HasOne<Entidade>().WithMany(e => e.Empresas).HasForeignKey(e => e.IdEntidade).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(e => e.Empresa).WithMany().HasForeignKey(e => e.IdEmpresa).OnDelete(DeleteBehavior.Restrict);
    }
}
