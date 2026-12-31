using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Security;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>GLOUSUARIOFILIAL (só leitura) — spec_entidade_cliente_parte3 CL3-D2.</summary>
public class UsuarioFilialMapping : IEntityTypeConfiguration<UsuarioFilial>
{
    public void Configure(EntityTypeBuilder<UsuarioFilial> builder)
    {
        builder.ToTable("GloUsuarioFilial");
        builder.HasKey(x => new { x.IdUsuario, x.IdFilial, x.IdEmpresa });
        builder.Property(x => x.IdUsuario).HasColumnName("IdGloUsuario").ValueGeneratedNever();
        builder.Property(x => x.IdFilial).HasColumnName("IdGloFilial").ValueGeneratedNever();
        builder.Property(x => x.IdEmpresa).HasColumnName("IdGloEmpresa").ValueGeneratedNever();
    }
}
