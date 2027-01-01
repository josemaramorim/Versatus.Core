using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Entities;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>
/// GLOFORNECEDORREPRESENTANTE (PK composta). Nesta tarefa só é lida, para a trava RP-D3 (spec_entidade_representante);
/// a sub-aba Representantes do Fornecedor vem na tarefa do papel Fornecedor.
/// </summary>
public class FornecedorRepresentanteMapping : IEntityTypeConfiguration<FornecedorRepresentante>
{
    public void Configure(EntityTypeBuilder<FornecedorRepresentante> builder)
    {
        builder.ToTable("GloFornecedorRepresentante");
        builder.HasKey(r => new { r.IdFornecedor, r.IdRepresentante });
        builder.Property(r => r.IdFornecedor).HasColumnName("IdGloFornecedor");
        builder.Property(r => r.IdRepresentante).HasColumnName("IdGloRepresentante");
        builder.HasOne<Fornecedor>().WithMany().HasForeignKey(r => r.IdFornecedor).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Representante>().WithMany().HasForeignKey(r => r.IdRepresentante).OnDelete(DeleteBehavior.Restrict);
    }
}
