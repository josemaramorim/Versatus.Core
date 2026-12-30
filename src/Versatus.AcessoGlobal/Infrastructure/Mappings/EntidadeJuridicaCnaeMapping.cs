using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Entities;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>GLOENTIDADEJURIDICACNAE — colunas do banco de dev (spec_entidade_cnaes_empresas §1).</summary>
public class EntidadeJuridicaCnaeMapping : IEntityTypeConfiguration<EntidadeJuridicaCnae>
{
    public void Configure(EntityTypeBuilder<EntidadeJuridicaCnae> builder)
    {
        builder.ToTable("GloEntidadeJuridicaCnae");
        builder.HasKey(e => e.IdEntidadeJuridicaCnae);
        builder.Property(e => e.IdEntidadeJuridicaCnae).HasColumnName("IdGloEntidadeJuridicaCnae").ValueGeneratedNever();
        builder.Property(e => e.IdEntidade).HasColumnName("IdGloEntidade").IsRequired();
        builder.Property(e => e.IdCnae).HasColumnName("IdGloCnae").IsRequired();
        builder.Property(e => e.CnaePrincipal).HasColumnName("CnaePrincipal").IsRequired();

        // A FK do banco é para a jurídica: a ordem de gravação fica jurídica → CNAE.
        builder.HasOne<DadosPessoaJuridica>().WithMany(p => p.Cnaes).HasForeignKey(c => c.IdEntidade).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(c => c.Cnae).WithMany().HasForeignKey(c => c.IdCnae).OnDelete(DeleteBehavior.Restrict);
    }
}
