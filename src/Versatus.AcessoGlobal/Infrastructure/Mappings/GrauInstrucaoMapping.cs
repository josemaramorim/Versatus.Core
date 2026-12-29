using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Location;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>RHGRAUINSTRUCAO — tamanhos do INFORMATION_SCHEMA (spec_cadastro_natureza_grau §4).</summary>
public class GrauInstrucaoMapping : IEntityTypeConfiguration<GrauInstrucao>
{
    public void Configure(EntityTypeBuilder<GrauInstrucao> builder)
    {
        builder.ToTable("RhGrauInstrucao");
        builder.HasKey(t => t.IdGrauInstrucao);
        builder.Property(t => t.IdGrauInstrucao).HasColumnName("IdRhGrauInstrucao").ValueGeneratedNever(); // "GrauInstrucao"
        builder.Property(t => t.Descricao).HasColumnName("Descricao").HasMaxLength(50).IsRequired();
        builder.Property(t => t.CodigoGrauInstrucao).HasColumnName("CodigoGrauInstrucao");
        builder.Property(t => t.Ativo).HasColumnName("Ativo");
        builder.Property(t => t.IdUsuarioInclusao).HasColumnName("IdGloUsuarioInclusao");
        builder.Property(t => t.DataInclusao).HasColumnName("DataInclusao");
        builder.Property(t => t.HoraInclusao).HasColumnName("HoraInclusao");
        builder.Property(t => t.IdUsuarioAlteracao).HasColumnName("IdGloUsuarioAlteracao");
        builder.Property(t => t.DataAlteracao).HasColumnName("DataAlteracao");
        builder.Property(t => t.HoraAlteracao).HasColumnName("HoraAlteracao");
    }
}
