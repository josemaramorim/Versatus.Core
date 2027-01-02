using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Finance;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

public class FornecedorContaMapping : IEntityTypeConfiguration<FornecedorConta>
{
    public void Configure(EntityTypeBuilder<FornecedorConta> builder)
    {
        builder.ToTable("GloFornecedorConta");
        builder.HasKey(c => c.IdFornecedorConta);
        builder.Property(c => c.IdFornecedorConta).HasColumnName("IdGloFornecedorConta").ValueGeneratedNever();
        builder.Property(c => c.IdFornecedor).HasColumnName("IdGloFornecedor").IsRequired();
        builder.Property(c => c.IdBanco).HasColumnName("IdGloBanco").IsRequired();
        builder.Property(c => c.Agencia).HasColumnName("Agencia").HasMaxLength(4).IsRequired();
        builder.Property(c => c.DigitoAgencia).HasColumnName("DigitoAgencia").HasMaxLength(1).IsRequired();
        builder.Property(c => c.ContaCorrente).HasColumnName("ContaCorrente").HasMaxLength(10).IsRequired();
        builder.Property(c => c.DigitoConta).HasColumnName("DigitoConta").HasMaxLength(2).IsRequired();
        builder.Property(c => c.TipoConta).HasColumnName("TipoConta").HasMaxLength(20);
        builder.Property(c => c.Favorecido).HasColumnName("Favorecido").HasMaxLength(50);
        builder.Property(c => c.CpfCnpjFavorecido).HasColumnName("CpfCnpjFavorecido").HasMaxLength(20);
        builder.Property(c => c.Complemento).HasColumnName("Complemento").HasMaxLength(50);

        builder.HasOne<Fornecedor>().WithMany().HasForeignKey(c => c.IdFornecedor).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Banco>().WithMany().HasForeignKey(c => c.IdBanco).OnDelete(DeleteBehavior.Restrict);
    }
}
