using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Entities;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

public class DadosPessoaJuridicaMapping : IEntityTypeConfiguration<DadosPessoaJuridica>
{
    public void Configure(EntityTypeBuilder<DadosPessoaJuridica> builder)
    {
        builder.ToTable("GloEntidadeJuridica");

        builder.HasKey(p => p.IdEntidade);

        builder.Property(p => p.IdEntidade)
            .HasColumnName("IdGloEntidade")
            .ValueGeneratedNever();

        builder.Property(p => p.Cnpj)
            .HasColumnName("CNPJ")
            .HasMaxLength(14)
            .IsRequired(false);

        builder.Property(p => p.RazaoSocial)
            .HasColumnName("RazaoSocial")
            .HasMaxLength(100)
            .IsRequired();

        // 0 no banco = não informado (o legado grava 0): spec_entidade_dados_gerais DG-D3.
        builder.Property(p => p.RegimeTributario).HasColumnName("IdRegimeTributario").HasConversion(EnumZeroNulo.Conversor<RegimeTributarioTipo>());
        builder.Property(p => p.Enquadramento).HasColumnName("IdEnquadramento").HasConversion(EnumZeroNulo.Conversor<EnquadramentoTipo>());
        builder.Property(p => p.IdCnaePrincipal).HasColumnName("IdGloCnaePrincipal");
    }
}
