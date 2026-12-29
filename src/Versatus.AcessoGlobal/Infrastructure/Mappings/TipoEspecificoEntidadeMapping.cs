using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Location;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>GLOTIPOESPECIFICOENTIDADE — tamanhos do INFORMATION_SCHEMA (spec_cadastro_tipo_especifico §4).</summary>
public class TipoEspecificoEntidadeMapping : IEntityTypeConfiguration<TipoEspecificoEntidade>
{
    public void Configure(EntityTypeBuilder<TipoEspecificoEntidade> builder)
    {
        builder.ToTable("GloTipoEspecificoEntidade");
        builder.HasKey(t => t.IdTipoEspecificoEntidade);
        builder.Property(t => t.IdTipoEspecificoEntidade).HasColumnName("IdGloTipoEspecificoEntidade").ValueGeneratedNever(); // "TipoEspecificoEntidade"
        builder.Property(t => t.Descricao).HasColumnName("Descricao").HasMaxLength(100).IsRequired();
        builder.Property(t => t.Ativo).HasColumnName("Ativo");
        builder.Property(t => t.AutoMarcarEntidadeFisicaJuridica).HasColumnName("AutoMarcarEntidadeFisicaJuridica");
        builder.Property(t => t.FisicaJuridica).HasColumnName("IdFisicaJuridica").IsRequired();
        builder.Property(t => t.IdUsuarioInclusao).HasColumnName("IdGloUsuarioInclusao");
        builder.Property(t => t.DataInclusao).HasColumnName("DataInclusao");
        builder.Property(t => t.HoraInclusao).HasColumnName("HoraInclusao");
        builder.Property(t => t.IdUsuarioAlteracao).HasColumnName("IdGloUsuarioAlteracao");
        builder.Property(t => t.DataAlteracao).HasColumnName("DataAlteracao");
        builder.Property(t => t.HoraAlteracao).HasColumnName("HoraAlteracao");
    }
}
