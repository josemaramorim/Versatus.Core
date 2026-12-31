using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Entities;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>GLOCLIENTEFILIAL — PK (IDGLOCLIENTE, IDGLOFILIAL), colunas conferidas no banco (spec_entidade_cliente_parte1).</summary>
public class ClienteFilialMapping : IEntityTypeConfiguration<ClienteFilial>
{
    public void Configure(EntityTypeBuilder<ClienteFilial> builder)
    {
        builder.ToTable("GloClienteFilial");

        builder.HasKey(c => new { c.IdCliente, c.IdFilial });

        builder.Property(c => c.IdCliente).HasColumnName("IdGloCliente").ValueGeneratedNever();
        builder.Property(c => c.IdFilial).HasColumnName("IdGloFilial").ValueGeneratedNever();
        builder.Property(c => c.IdPortador).HasColumnName("IdGloPortador");
        builder.Property(c => c.IdRotaVenda).HasColumnName("IdGloRotaVenda");
        builder.Property(c => c.IdRotaEntrega).HasColumnName("IdGloRotaEntrega");
        builder.Property(c => c.IdRotaCobranca).HasColumnName("IdGloRotaCobranca");
        builder.Property(c => c.IdAreaVenda).HasColumnName("IdGloAreaVenda");
        builder.Property(c => c.IdComissionado).HasColumnName("IdGloComissionado");
        builder.Property(c => c.IdProjetos).HasColumnName("IdGloProjetos");
        builder.Property(c => c.Ativo).HasColumnName("Ativo").IsRequired();
        builder.Property(c => c.SaldoFinanciado).HasColumnName("SaldoFinanciado").HasPrecision(23, 8);
        builder.Property(c => c.SaldoCheque).HasColumnName("SaldoCheque").HasPrecision(23, 8);
        builder.Property(c => c.SaldoChequeDevolvido).HasColumnName("SaldoChequeDevolvido").HasPrecision(23, 8);
        builder.Property(c => c.IdOrigem).HasColumnName("IdOrigem");
        builder.Property(c => c.IdProcessoOrigem).HasColumnName("IdProcessoOrigem");
        builder.Property(c => c.ContaContabil).HasColumnName("ContaContabil").HasMaxLength(20);
        builder.Property(c => c.IdPlanoContabil).HasColumnName("IdConPlanoContabil");
        builder.Property(c => c.IdUsuarioInclusao).HasColumnName("IdGloUsuarioInclusao");
        builder.Property(c => c.DataInclusao).HasColumnName("DataInclusao");
        builder.Property(c => c.HoraInclusao).HasColumnName("HoraInclusao");

        builder.HasOne<Cliente>().WithMany().HasForeignKey(c => c.IdCliente);
    }
}
