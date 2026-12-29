using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Entities;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>GLOENTIDADECONTATO — colunas do banco de dev (spec_entidade_telefones_contatos §2).</summary>
public class EntidadeContatoMapping : IEntityTypeConfiguration<EntidadeContato>
{
    public void Configure(EntityTypeBuilder<EntidadeContato> builder)
    {
        builder.ToTable("GloEntidadeContato");
        builder.HasKey(e => e.IdEntidadeContato);
        builder.Property(e => e.IdEntidadeContato).HasColumnName("IdGloEntidadeContato").ValueGeneratedNever();
        builder.Property(e => e.IdEntidade).HasColumnName("IdGloEntidade").IsRequired();
        builder.Property(e => e.IdTipoContato).HasColumnName("IdGloTipoContato").IsRequired();
        builder.Property(e => e.Nome).HasColumnName("Nome").HasMaxLength(50).IsUnicode(false).IsRequired();
        builder.Property(e => e.Cpf).HasColumnName("Cpf").HasMaxLength(11).IsUnicode(false);
        builder.Property(e => e.Rg).HasColumnName("Rg").HasMaxLength(15).IsUnicode(false);
        builder.Property(e => e.DataNascimento).HasColumnName("DataNascimento").HasColumnType("datetime");
        builder.Property(e => e.Ddi).HasColumnName("DDI").HasMaxLength(3).IsUnicode(false);
        builder.Property(e => e.Ddd).HasColumnName("DDD").HasMaxLength(3).IsUnicode(false);
        builder.Property(e => e.Telefone).HasColumnName("Telefone").HasMaxLength(15).IsUnicode(false);
        builder.Property(e => e.Email).HasColumnName("Email").HasMaxLength(50).IsUnicode(false);
        builder.Property(e => e.Observacao).HasColumnName("Observacao").HasColumnType("text");

        builder.HasOne<Entidade>().WithMany(e => e.Contatos).HasForeignKey(c => c.IdEntidade).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(c => c.TipoContato).WithMany().HasForeignKey(c => c.IdTipoContato).OnDelete(DeleteBehavior.Restrict);
    }
}
