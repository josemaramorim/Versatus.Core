using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Entities;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

// Origem: acesso.global/IndiceEconomico.cs ([TableName("GloIndiceEconomico")], [TableColumn] de cada propriedade).
// Colunas conferidas no INFORMATION_SCHEMA do banco de dev (E5-T09b0c0). DIASUTEIS não é mapeada (o legado não a usa);
// a inclusão fica com o default do banco (FALSO).
public class IndiceEconomicoMapping : IEntityTypeConfiguration<IndiceEconomico>
{
    public void Configure(EntityTypeBuilder<IndiceEconomico> builder)
    {
        builder.ToTable("GLOINDICEECONOMICO");

        builder.HasKey(i => i.IdIndiceEconomico);

        builder.Property(i => i.IdIndiceEconomico)
            .HasColumnName("IDGLOINDICEECONOMICO")
            .ValueGeneratedNever();

        builder.Property(i => i.Descricao)
            .HasColumnName("DESCRICAO")
            .HasMaxLength(50)
            .IsUnicode(false)
            .IsRequired();

        builder.Property(i => i.Sigla)
            .HasColumnName("SIGLA")
            .HasMaxLength(10)
            .IsUnicode(false)
            .IsRequired();

        // smallint: a convenção bool↔short do AcessoGlobalDbContext faz a conversão.
        builder.Property(i => i.Ativo).HasColumnName("ATIVO").IsRequired();

        builder.Property(i => i.IdTipoIndice).HasColumnName("IDTIPOINDICE");
        builder.Property(i => i.IdTipoCorrecao).HasColumnName("IDTIPOCORRECAO");
        builder.Property(i => i.IdModoCorrecao).HasColumnName("IDMODOCORRECAO");
        builder.Property(i => i.CasasDecimais).HasColumnName("CASASDECIMAIS").IsRequired();

        builder.Property(i => i.MoedaSingular).HasColumnName("MOEDASINGULAR").HasMaxLength(10).IsUnicode(false);
        builder.Property(i => i.MoedaPlural).HasColumnName("MOEDAPLURAL").HasMaxLength(10).IsUnicode(false);
    }
}
