using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Commercial;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>GLOCLIENTECONCEITO — tamanhos do INFORMATION_SCHEMA (spec_cadastros_cliente_grade §2).</summary>
public class ClienteConceitoMapping : IEntityTypeConfiguration<ClienteConceito>
{
    public void Configure(EntityTypeBuilder<ClienteConceito> builder)
    {
        builder.ToTable("GloClienteConceito");
        builder.HasKey(t => t.IdClienteConceito);
        builder.Property(t => t.IdClienteConceito).HasColumnName("IdGloClienteConceito").ValueGeneratedNever();
        builder.Property(t => t.Descricao).HasColumnName("Descricao").HasMaxLength(30).IsRequired();
        builder.Property(t => t.Ativo).HasColumnName("Ativo");
        builder.HasMany(t => t.TiposFormaPagamento).WithOne().HasForeignKey(i => i.IdClienteConceito).OnDelete(DeleteBehavior.Cascade);
        builder.Property(t => t.IdUsuarioInclusao).HasColumnName("IdGloUsuarioInclusao");
        builder.Property(t => t.DataInclusao).HasColumnName("DataInclusao");
        builder.Property(t => t.HoraInclusao).HasColumnName("HoraInclusao");
        builder.Property(t => t.IdUsuarioAlteracao).HasColumnName("IdGloUsuarioAlteracao");
        builder.Property(t => t.DataAlteracao).HasColumnName("DataAlteracao");
        builder.Property(t => t.HoraAlteracao).HasColumnName("HoraAlteracao");
    }
}

/// <summary>GLOCLIENTECONCEITOTIPOFORMAPAGTO — PK (conceito, tipo).</summary>
public class ClienteConceitoTipoFormaPagamentoMapping : IEntityTypeConfiguration<ClienteConceitoTipoFormaPagamento>
{
    public void Configure(EntityTypeBuilder<ClienteConceitoTipoFormaPagamento> builder)
    {
        builder.ToTable("GloClienteConceitoTipoFormaPagto");
        builder.HasKey(i => new { i.IdClienteConceito, i.IdTipoFormaPagamento });
        builder.Property(i => i.IdClienteConceito).HasColumnName("IdGloClienteConceito").ValueGeneratedNever();
        builder.Property(i => i.IdTipoFormaPagamento).HasColumnName("IdTipoFormaPagamento").ValueGeneratedNever();
    }
}
