using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Security;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>
/// GLOCLIENTESPC — colunas do banco de dev (spec_entidade_cliente_parte4 §2). Enumerados gravados como o código do
/// GLOTIPOENUMERADO (int); bool como smallint pela conversão global.
/// </summary>
public class ClienteSpcMapping : IEntityTypeConfiguration<ClienteSpc>
{
    public void Configure(EntityTypeBuilder<ClienteSpc> builder)
    {
        builder.ToTable("GloClienteSpc");
        builder.HasKey(c => c.IdClienteSpc);
        builder.Property(c => c.IdClienteSpc).HasColumnName("IdGloClienteSpc").ValueGeneratedNever();
        builder.Property(c => c.IdCliente).HasColumnName("IdGloCliente").IsRequired();
        builder.Property(c => c.TipoSpc).HasColumnName("IdTipoSpc").HasConversion<int>().IsRequired();
        builder.Property(c => c.MeioSpc).HasColumnName("IdMeio").HasConversion<int>().IsRequired();
        builder.Property(c => c.Data).HasColumnName("Data").HasColumnType("datetime").IsRequired();
        builder.Property(c => c.Observacao).HasColumnName("Observacao").HasColumnType("text");
        builder.Property(c => c.IdUsuario).HasColumnName("IdGloUsuario").IsRequired();
        builder.Property(c => c.Restricao).HasColumnName("Restricao").IsRequired();
        builder.Property(c => c.DataInclusao).HasColumnName("DataInclusao").HasColumnType("datetime");
        builder.Property(c => c.HoraInclusao).HasColumnName("HoraInclusao").HasColumnType("datetime");
        builder.HasOne<Cliente>().WithMany().HasForeignKey(c => c.IdCliente).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(c => c.IdUsuario).OnDelete(DeleteBehavior.Restrict);
    }
}
