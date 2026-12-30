using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Commercial;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>GLOPORTADOR — tamanhos do INFORMATION_SCHEMA (spec_cadastros_cliente_grade §2).</summary>
public class PortadorMapping : IEntityTypeConfiguration<Portador>
{
    public void Configure(EntityTypeBuilder<Portador> builder)
    {
        builder.ToTable("GloPortador");
        builder.HasKey(t => new { t.IdPortador, t.IdFilial });
        builder.Property(t => t.IdPortador).HasColumnName("IdGloPortador").ValueGeneratedNever();
        builder.Property(t => t.IdFilial).HasColumnName("IdGloFilial");
        builder.Property(t => t.Nome).HasColumnName("Nome").HasMaxLength(50).IsRequired();
        builder.Property(t => t.Ativo).HasColumnName("Ativo");
        builder.Property(t => t.IdUsuarioInclusao).HasColumnName("IdGloUsuarioInclusao");
        builder.Property(t => t.DataInclusao).HasColumnName("DataInclusao");
        builder.Property(t => t.HoraInclusao).HasColumnName("HoraInclusao");
        builder.Property(t => t.IdUsuarioAlteracao).HasColumnName("IdGloUsuarioAlteracao");
        builder.Property(t => t.DataAlteracao).HasColumnName("DataAlteracao");
        builder.Property(t => t.HoraAlteracao).HasColumnName("HoraAlteracao");
    }
}
