using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Classification;
using Versatus.AcessoGlobal.Domain.Entities;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

/// <summary>Colunas comuns dos papéis simples — spec_entidade_prospecto_outro_contador §2 (conferidas no banco de dev).</summary>
internal static class PapelAuditadoMapping
{
    public static void Configurar<T>(EntityTypeBuilder<T> builder, string tabela, string colunaId) where T : PapelAuditado
    {
        builder.ToTable(tabela);
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasColumnName(colunaId).ValueGeneratedNever();
        builder.Property(p => p.Ativo).HasColumnName("Ativo").IsRequired();
        builder.Property(p => p.IdUsuarioInclusao).HasColumnName("IdGloUsuarioInclusao");
        builder.Property(p => p.DataInclusao).HasColumnName("DataInclusao").HasColumnType("datetime");
        builder.Property(p => p.HoraInclusao).HasColumnName("HoraInclusao").HasColumnType("datetime");
        builder.Property(p => p.IdUsuarioAlteracao).HasColumnName("IdGloUsuarioAlteracao");
        builder.Property(p => p.DataAlteracao).HasColumnName("DataAlteracao").HasColumnType("datetime");
        builder.Property(p => p.HoraAlteracao).HasColumnName("HoraAlteracao").HasColumnType("datetime");
        builder.HasOne<Entidade>().WithOne().HasForeignKey<T>(p => p.Id).OnDelete(DeleteBehavior.Restrict);
    }

    public static void ConfigurarCategoria<T>(EntityTypeBuilder<T> builder) where T : PapelComCategoria
    {
        builder.Property(p => p.IdCategoria).HasColumnName("IdGloCategoria");
        builder.HasOne<Categoria>().WithMany().HasForeignKey(p => p.IdCategoria).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>GLOPROSPECTO.</summary>
public class ProspectoMapping : IEntityTypeConfiguration<Prospecto>
{
    public void Configure(EntityTypeBuilder<Prospecto> builder)
    {
        PapelAuditadoMapping.Configurar(builder, "GloProspecto", "IdGloProspecto");
        PapelAuditadoMapping.ConfigurarCategoria(builder);
    }
}

/// <summary>GLOENTIDADEOUTRO.</summary>
public class EntidadeOutroMapping : IEntityTypeConfiguration<EntidadeOutro>
{
    public void Configure(EntityTypeBuilder<EntidadeOutro> builder)
    {
        PapelAuditadoMapping.Configurar(builder, "GloEntidadeOutro", "IdGloEntidadeOutro");
        PapelAuditadoMapping.ConfigurarCategoria(builder);
    }
}

/// <summary>GLOCONTADOR (CRC varchar(15) NN, NOMECONTADOR varchar(50), CPFCONTADOR varchar(14)).</summary>
public class ContadorMapping : IEntityTypeConfiguration<Contador>
{
    public void Configure(EntityTypeBuilder<Contador> builder)
    {
        PapelAuditadoMapping.Configurar(builder, "GloContador", "IdGloContador");
        builder.Property(c => c.Crc).HasColumnName("CRC").HasMaxLength(15).IsRequired();
        builder.Property(c => c.NomeContador).HasColumnName("NomeContador").HasMaxLength(50);
        builder.Property(c => c.CpfContador).HasColumnName("CpfContador").HasMaxLength(14);
    }
}

/// <summary>GLOINTERMEDIADORCOMERCIAL.</summary>
public class IntermediadorComercialMapping : IEntityTypeConfiguration<IntermediadorComercial>
{
    public void Configure(EntityTypeBuilder<IntermediadorComercial> builder)
    {
        PapelAuditadoMapping.Configurar(builder, "GloIntermediadorComercial", "IdGloIntermediadorComercial");
        PapelAuditadoMapping.ConfigurarCategoria(builder);
    }
}

/// <summary>GLOINTERMEDIADORCOMERCIALFILIAL (PK intermediador + filial; IDENTIFICACAOINTERMEDIADOR varchar(60)).</summary>
public class IntermediadorComercialFilialMapping : IEntityTypeConfiguration<IntermediadorComercialFilial>
{
    public void Configure(EntityTypeBuilder<IntermediadorComercialFilial> builder)
    {
        builder.ToTable("GloIntermediadorComercialFilial");
        builder.HasKey(f => new { f.IdIntermediadorComercial, f.IdFilial });
        builder.Property(f => f.IdIntermediadorComercial).HasColumnName("IdGloIntermediadorComercial").ValueGeneratedNever();
        builder.Property(f => f.IdFilial).HasColumnName("IdGloFilial").ValueGeneratedNever();
        builder.Property(f => f.Ativo).HasColumnName("Ativo").IsRequired();
        builder.Property(f => f.IdentificacaoIntermediador).HasColumnName("IdentificacaoIntermediador").HasMaxLength(60);
        builder.HasOne<IntermediadorComercial>().WithMany().HasForeignKey(f => f.IdIntermediadorComercial).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Versatus.AcessoGlobal.Domain.Organization.Filial>().WithMany().HasForeignKey(f => f.IdFilial).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>GLOAGENCIA (NUMERO varchar(4) NN, DIGITO varchar(1), DESCRICAO varchar(100) NN).</summary>
public class AgenciaMapping : IEntityTypeConfiguration<Agencia>
{
    public void Configure(EntityTypeBuilder<Agencia> builder)
    {
        PapelAuditadoMapping.Configurar(builder, "GloAgencia", "IdGloAgencia");
        builder.Property(a => a.IdBanco).HasColumnName("IdGloBanco").IsRequired();
        builder.Property(a => a.Numero).HasColumnName("Numero").HasMaxLength(4).IsRequired();
        builder.Property(a => a.Digito).HasColumnName("Digito").HasMaxLength(1);
        builder.Property(a => a.Descricao).HasColumnName("Descricao").HasMaxLength(100).IsRequired();
        builder.HasOne<Versatus.AcessoGlobal.Domain.Finance.Banco>().WithMany().HasForeignKey(a => a.IdBanco).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>FINCONTABANCARIA — só a chave e a agência (IA-D5); as outras 50+ colunas são do GestaoFinanceira.</summary>
public class ContaBancariaAgenciaMapping : IEntityTypeConfiguration<ContaBancariaAgencia>
{
    public void Configure(EntityTypeBuilder<ContaBancariaAgencia> builder)
    {
        builder.ToTable("FinContaBancaria");
        builder.HasKey(c => new { c.IdCaixaBanco, c.IdFilial });
        builder.Property(c => c.IdCaixaBanco).HasColumnName("IdFinCaixaBanco").ValueGeneratedNever();
        builder.Property(c => c.IdFilial).HasColumnName("IdGloFilial").ValueGeneratedNever();
        builder.Property(c => c.IdAgencia).HasColumnName("IdGloAgencia");
    }
}
