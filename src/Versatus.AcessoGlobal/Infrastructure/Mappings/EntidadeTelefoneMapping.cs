using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Entities;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>GLOENTIDADETELEFONE — colunas do banco de dev (spec_entidade_telefones_contatos §2).</summary>
public class EntidadeTelefoneMapping : IEntityTypeConfiguration<EntidadeTelefone>
{
    public void Configure(EntityTypeBuilder<EntidadeTelefone> builder)
    {
        builder.ToTable("GloEntidadeTelefone");
        builder.HasKey(e => e.IdEntidadeTelefone);
        builder.Property(e => e.IdEntidadeTelefone).HasColumnName("IdGloEntidadeTelefone").ValueGeneratedNever();
        builder.Property(e => e.IdEntidade).HasColumnName("IdGloEntidade");
        builder.Property(e => e.TipoTelefone).HasColumnName("IdTipoTelefone");
        builder.Property(e => e.Ddd).HasColumnName("DDD").HasMaxLength(3).IsUnicode(false);
        builder.Property(e => e.Ddi).HasColumnName("DDI").HasMaxLength(3).IsUnicode(false);
        builder.Property(e => e.Telefone).HasColumnName("Telefone").HasMaxLength(15).IsUnicode(false);
        builder.Property(e => e.Observacao).HasColumnName("Observacao").HasMaxLength(30).IsUnicode(false);

        builder.HasOne<Entidade>().WithMany(e => e.Telefones).HasForeignKey(t => t.IdEntidade).OnDelete(DeleteBehavior.Cascade);
    }
}
