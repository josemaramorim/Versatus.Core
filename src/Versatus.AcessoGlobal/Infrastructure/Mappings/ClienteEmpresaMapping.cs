using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Entities;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>GLOCLIENTEEMPRESA — PK (IDGLOEMPRESA, IDGLOCLIENTE), colunas conferidas no banco (spec_entidade_cliente_parte1).</summary>
public class ClienteEmpresaMapping : IEntityTypeConfiguration<ClienteEmpresa>
{
    public void Configure(EntityTypeBuilder<ClienteEmpresa> builder)
    {
        builder.ToTable("GloClienteEmpresa");

        builder.HasKey(c => new { c.IdEmpresa, c.IdCliente });

        builder.Property(c => c.IdEmpresa).HasColumnName("IdGloEmpresa").ValueGeneratedNever();
        builder.Property(c => c.IdCliente).HasColumnName("IdGloCliente").ValueGeneratedNever();
        builder.Property(c => c.IdMeioPublicidade).HasColumnName("IdGloMeioPublicidade");
        builder.Property(c => c.IdCondicaoPagamento).HasColumnName("IdGloCondicaoPagamento");
        builder.Property(c => c.ValorLimiteCredito).HasColumnName("ValorLimiteCredito").HasPrecision(23, 8);
        builder.Property(c => c.DataLimiteCredito).HasColumnName("DataLimiteCredito");
        builder.Property(c => c.Desconto).HasColumnName("Desconto").HasPrecision(8, 4);
        builder.Property(c => c.Juro).HasColumnName("Juro").HasPrecision(8, 4);
        builder.Property(c => c.Multa).HasColumnName("Multa").HasPrecision(8, 4);
        builder.Property(c => c.Bloqueia).HasColumnName("Bloqueia").IsRequired();
        builder.Property(c => c.Bloqueado).HasColumnName("Bloqueado").IsRequired();
        builder.Property(c => c.SaldoFinanciado).HasColumnName("SaldoFinanciado").HasPrecision(23, 8);
        builder.Property(c => c.SaldoCheque).HasColumnName("SaldoCheque").HasPrecision(23, 8);
        builder.Property(c => c.SaldoChequeDevolvido).HasColumnName("SaldoChequeDevolvido").HasPrecision(23, 8);
        builder.Property(c => c.IdUsuarioInclusao).HasColumnName("IdGloUsuarioInclusao");
        builder.Property(c => c.DataInclusao).HasColumnName("DataInclusao");
        builder.Property(c => c.HoraInclusao).HasColumnName("HoraInclusao");

        builder.HasOne<Cliente>().WithMany().HasForeignKey(c => c.IdCliente);
    }
}
