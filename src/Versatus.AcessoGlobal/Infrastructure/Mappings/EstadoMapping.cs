using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Location;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>GLOESTADO — PK UF (INFORMATION_SCHEMA); IDSEQUENCIALESTADO anulável; sem país (spec_cadastro_dinamico §3.1).
/// ALIQUOTAREDUCAOCOMPRAGOVERNO não está na classe do legado: não mapeada (default 0 do banco).</summary>
public class EstadoMapping : IEntityTypeConfiguration<Estado>
{
    public void Configure(EntityTypeBuilder<Estado> builder)
    {
        builder.ToTable("GloEstado");
        builder.HasKey(e => e.Uf);
        builder.Property(e => e.Uf).HasColumnName("Uf").HasMaxLength(2).IsRequired();
        builder.Property(e => e.IdSequencialEstado).HasColumnName("IdSequencialEstado").IsRequired(false);
        builder.Property(e => e.Descricao).HasColumnName("Descricao").HasMaxLength(30).IsRequired();
        builder.Property(e => e.CodigoIBGE).HasColumnName("CodigoIBGE").HasMaxLength(2).IsRequired();
        builder.Property(e => e.Ativo).HasColumnName("Ativo");
        builder.Property(e => e.ExigeIdentificacaoTecnico).HasColumnName("ExigeIdentificacaoTecnico");
        builder.Property(e => e.ExigeRegistroSistema).HasColumnName("ExigeRegistroSistema");
        builder.Property(e => e.IdUsuarioInclusao).HasColumnName("IdGloUsuarioInclusao");
        builder.Property(e => e.DataInclusao).HasColumnName("DataInclusao");
        builder.Property(e => e.HoraInclusao).HasColumnName("HoraInclusao");
        builder.Property(e => e.IdUsuarioAlteracao).HasColumnName("IdGloUsuarioAlteracao");
        builder.Property(e => e.DataAlteracao).HasColumnName("DataAlteracao");
        builder.Property(e => e.HoraAlteracao).HasColumnName("HoraAlteracao");
    }
}
