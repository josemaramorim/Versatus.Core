using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Commercial;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>GLOAREAVENDA — tamanhos do INFORMATION_SCHEMA (spec_cadastros_cliente_grade §2).</summary>
public class AreaVendaMapping : IEntityTypeConfiguration<AreaVenda>
{
    public void Configure(EntityTypeBuilder<AreaVenda> builder)
    {
        builder.ToTable("GloAreaVenda");
        builder.HasKey(t => new { t.IdAreaVenda, t.IdFilial });
        builder.Property(t => t.IdAreaVenda).HasColumnName("IdGloAreaVenda").ValueGeneratedNever();
        builder.Property(t => t.IdFilial).HasColumnName("IdGloFilial");
        builder.Property(t => t.Descricao).HasColumnName("Descricao").HasMaxLength(100).IsRequired();
        builder.Property(t => t.Ativo).HasColumnName("Ativo");
        builder.Property(t => t.IdComissionado).HasColumnName("IdGloComissionado");
        builder.Property(t => t.IdUsuarioInclusao).HasColumnName("IdGloUsuarioInclusao");
        builder.Property(t => t.DataInclusao).HasColumnName("DataInclusao");
        builder.Property(t => t.HoraInclusao).HasColumnName("HoraInclusao");
        builder.Property(t => t.IdUsuarioAlteracao).HasColumnName("IdGloUsuarioAlteracao");
        builder.Property(t => t.DataAlteracao).HasColumnName("DataAlteracao");
        builder.Property(t => t.HoraAlteracao).HasColumnName("HoraAlteracao");
    }
}
