using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Commercial;
using Versatus.AcessoGlobal.Domain.Entities;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

// As cinco listas do cliente — colunas do banco de dev (docs/spec_entidade_cliente_parte2.md §2). Enumerados gravados
// como o código do GLOTIPOENUMERADO (int); bool como smallint pela conversão global.

/// <summary>GLOCLIENTECARTAO.</summary>
public class ClienteCartaoMapping : IEntityTypeConfiguration<ClienteCartao>
{
    public void Configure(EntityTypeBuilder<ClienteCartao> builder)
    {
        builder.ToTable("GloClienteCartao");
        builder.HasKey(c => c.IdClienteCartao);
        builder.Property(c => c.IdClienteCartao).HasColumnName("IdGloClienteCartao").ValueGeneratedNever();
        builder.Property(c => c.IdCliente).HasColumnName("IdGloCliente").IsRequired();
        builder.Property(c => c.TipoCartao).HasColumnName("IdTipoCartao").HasConversion<int>().IsRequired();
        builder.Property(c => c.Nome).HasColumnName("Nome").HasMaxLength(30).IsUnicode(false).IsRequired();
        builder.HasOne<Cliente>().WithMany().HasForeignKey(c => c.IdCliente).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>GLOCLIENTEREFERENCIA.</summary>
public class ClienteReferenciaMapping : IEntityTypeConfiguration<ClienteReferencia>
{
    public void Configure(EntityTypeBuilder<ClienteReferencia> builder)
    {
        builder.ToTable("GloClienteReferencia");
        builder.HasKey(c => c.IdClienteReferencia);
        builder.Property(c => c.IdClienteReferencia).HasColumnName("IdGloClienteReferencia").ValueGeneratedNever();
        builder.Property(c => c.IdCliente).HasColumnName("IdGloCliente").IsRequired();
        builder.Property(c => c.TipoReferencia).HasColumnName("IdTipoReferencia").HasConversion<int>().IsRequired();
        builder.Property(c => c.Nome).HasColumnName("Nome").HasMaxLength(50).IsUnicode(false).IsRequired();
        builder.Property(c => c.Telefone).HasColumnName("Telefone").HasMaxLength(30).IsUnicode(false);
        builder.Property(c => c.DataCadastro).HasColumnName("DataCadastro").HasColumnType("datetime");
        builder.Property(c => c.Observacao).HasColumnName("Observacao").HasColumnType("text");
        builder.HasOne<Cliente>().WithMany().HasForeignKey(c => c.IdCliente).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>GLOCLIENTEBEM.</summary>
public class ClienteBemMapping : IEntityTypeConfiguration<ClienteBem>
{
    public void Configure(EntityTypeBuilder<ClienteBem> builder)
    {
        builder.ToTable("GloClienteBem");
        builder.HasKey(c => c.IdClienteBem);
        builder.Property(c => c.IdClienteBem).HasColumnName("IdGloClienteBem").ValueGeneratedNever();
        builder.Property(c => c.IdCliente).HasColumnName("IdGloCliente").IsRequired();
        builder.Property(c => c.IdTipoBem).HasColumnName("IdGloTipoBem").IsRequired();
        builder.Property(c => c.Descricao).HasColumnName("Descricao").HasMaxLength(50).IsUnicode(false).IsRequired();
        builder.Property(c => c.Valor).HasColumnName("Valor").HasPrecision(23, 8).IsRequired();
        builder.Property(c => c.SituacaoBem).HasColumnName("IdSituacaoBem").HasConversion<int>().IsRequired();
        builder.Property(c => c.Observacao).HasColumnName("Observacao").HasColumnType("text");
        builder.HasOne<Cliente>().WithMany().HasForeignKey(c => c.IdCliente).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<TipoBem>().WithMany().HasForeignKey(c => c.IdTipoBem).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>GLOCLIENTEPARENTE.</summary>
public class ClienteParenteMapping : IEntityTypeConfiguration<ClienteParente>
{
    public void Configure(EntityTypeBuilder<ClienteParente> builder)
    {
        builder.ToTable("GloClienteParente");
        builder.HasKey(c => c.IdClienteParente);
        builder.Property(c => c.IdClienteParente).HasColumnName("IdGloClienteParente").ValueGeneratedNever();
        builder.Property(c => c.IdCliente).HasColumnName("IdGloCliente").IsRequired();
        builder.Property(c => c.TipoParente).HasColumnName("IdTipoParentesco").HasConversion<int>().IsRequired();
        builder.Property(c => c.GrauParente).HasColumnName("IdGrauParentesco").HasConversion<int>().IsRequired();
        builder.Property(c => c.Nome).HasColumnName("Nome").HasMaxLength(50).IsUnicode(false).IsRequired();
        builder.Property(c => c.DataNascimento).HasColumnName("DataNascimento").HasColumnType("datetime");
        builder.Property(c => c.Telefone).HasColumnName("Telefone").HasMaxLength(30).IsUnicode(false);
        builder.Property(c => c.Renda).HasColumnName("Renda").HasPrecision(23, 8);
        builder.Property(c => c.Observacao).HasColumnName("Observacao").HasColumnType("text");
        builder.HasOne<Cliente>().WithMany().HasForeignKey(c => c.IdCliente).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>GLOCLIENTESOCIO.</summary>
public class ClienteSocioMapping : IEntityTypeConfiguration<ClienteSocio>
{
    public void Configure(EntityTypeBuilder<ClienteSocio> builder)
    {
        builder.ToTable("GloClienteSocio");
        builder.HasKey(c => c.IdClienteSocio);
        builder.Property(c => c.IdClienteSocio).HasColumnName("IdGloClienteSocio").ValueGeneratedNever();
        builder.Property(c => c.IdCliente).HasColumnName("IdGloCliente").IsRequired();
        builder.Property(c => c.Nome).HasColumnName("Nome").HasMaxLength(50).IsUnicode(false).IsRequired();
        builder.Property(c => c.Cpf).HasColumnName("Cpf").HasMaxLength(11).IsUnicode(false);
        builder.Property(c => c.Rg).HasColumnName("Rg").HasMaxLength(30).IsUnicode(false);
        builder.Property(c => c.DataNascimento).HasColumnName("DataNascimento").HasColumnType("datetime");
        builder.Property(c => c.Assina).HasColumnName("Assina").IsRequired();
        builder.Property(c => c.Participacao).HasColumnName("Participacao").HasPrecision(8, 4);
        builder.Property(c => c.Ativo).HasColumnName("Ativo").IsRequired();
        builder.HasOne<Cliente>().WithMany().HasForeignKey(c => c.IdCliente).OnDelete(DeleteBehavior.Restrict);
    }
}
