using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Location;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>GLOENDERECO (base de CEP, só leitura) — tamanhos e nulidade do INFORMATION_SCHEMA (spec_entidade_enderecos EN-D2).</summary>
public class EnderecoMapping : IEntityTypeConfiguration<Endereco>
{
    public void Configure(EntityTypeBuilder<Endereco> builder)
    {
        builder.ToTable("GloEndereco");
        builder.HasKey(e => e.IdEndereco);
        builder.Property(e => e.IdEndereco).HasColumnName("IdGloEndereco").ValueGeneratedNever();
        builder.Property(e => e.IdCidade).HasColumnName("IdGloCidade");
        builder.Property(e => e.IdBairroInicial).HasColumnName("IdGloBairroInicial");
        builder.Property(e => e.IdBairroFinal).HasColumnName("IdGloBairroFinal");
        builder.Property(e => e.IdTipoLogradouro).HasColumnName("IdGloTipoLogradouro");
        builder.Property(e => e.Cep).HasColumnName("Cep").HasMaxLength(8);
        builder.Property(e => e.Logradouro).HasColumnName("Logradouro").HasMaxLength(100);
        builder.Property(e => e.Complemento).HasColumnName("Complemento").HasMaxLength(60);

        // FKs do banco (sem navegação: a entidade só é lida pela sugestão do CEP)
        builder.HasOne<Cidade>().WithMany().HasForeignKey(e => e.IdCidade).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Bairro>().WithMany().HasForeignKey(e => e.IdBairroInicial).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Bairro>().WithMany().HasForeignKey(e => e.IdBairroFinal).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<TipoLogradouro>().WithMany().HasForeignKey(e => e.IdTipoLogradouro).OnDelete(DeleteBehavior.Restrict);
    }
}
