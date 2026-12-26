using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.GestaoFinanceira.Domain.ItensFinanceiros;

namespace Versatus.GestaoFinanceira.Infrastructure.Mappings;

// FINITEMFINANCEIRO (21 colunas) — analysis/E5-item-rateio.md §2.1. Cadastro global (sem IDGLOFILIAL).
// FKs para GLO* (operação, índice, usuários, enumerados) ficam como int lógico (Artigo VIII).
public class ItemFinanceiroMapping : IEntityTypeConfiguration<ItemFinanceiro>
{
    public void Configure(EntityTypeBuilder<ItemFinanceiro> builder)
    {
        builder.ToTable("FINITEMFINANCEIRO");

        // PK_FINITEMFINANCEIRO (IDFINITEMFINANCEIRO) — sequencial global via GeradorSequencialService.
        builder.HasKey(x => x.IdItemFinanceiro);

        builder.Property(x => x.IdItemFinanceiro).HasColumnName("IDFINITEMFINANCEIRO").ValueGeneratedNever();
        builder.Property(x => x.Descricao).HasColumnName("DESCRICAO").HasMaxLength(100).IsUnicode(false).IsRequired();
        builder.Property(x => x.IdAplicar).HasColumnName("IDAPLICAR").HasConversion<int>().IsRequired();
        builder.Property(x => x.IdAplicacao).HasColumnName("IDAPLICACAO").HasConversion<int>().IsRequired();
        builder.Property(x => x.IdNatureza).HasColumnName("IDNATUREZA").HasConversion<int>().IsRequired();
        builder.Property(x => x.IdCalculo).HasColumnName("IDCALCULO").HasConversion<int>().IsRequired();
        builder.Property(x => x.IdIndiceEconomico).HasColumnName("IDGLOINDICEECONOMICO");
        builder.Property(x => x.IdOperacao).HasColumnName("IDGLOOPERACAO");
        builder.Property(x => x.Dias).HasColumnName("DIAS");
        // VALOR aceita NULL (default 0) e a base tem Valor decimal: a coluna é mapeada na propriedade privada
        // ValorColuna (decimal?), que lê NULL como 0 (decisão do usuário, 2026-12-26). Valor fica fora do modelo.
        builder.Ignore(x => x.Valor);
        builder.Property<decimal?>("ValorColuna").HasColumnName("VALOR").HasPrecision(23, 8).IsRequired(false);
        builder.Property(x => x.Padrao).HasColumnName("PADRAO").IsRequired();
        builder.Property(x => x.Ativo).HasColumnName("ATIVO").IsRequired();
        builder.Property(x => x.Composto).HasColumnName("COMPOSTO").IsRequired();
        builder.Property(x => x.ConsideraDiasCalculo).HasColumnName("CONSIDERADIASCALCULO").IsRequired();
        builder.Property(x => x.AplicarComissao).HasColumnName("APLICARCOMISSAO");

        // Agregado: operações do item (FK_FINITEMFINANCEIROOPERACAO_FINITEMFINANCEIROVALOR) — Artigo V.
        builder.HasMany(x => x.Operacoes)
            .WithOne()
            .HasForeignKey(o => o.IdItemFinanceiro)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(x => x.Operacoes)
            .HasField("_operacoes")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        // Auditoria
        builder.Property(x => x.IdUsuarioInclusao).HasColumnName("IDGLOUSUARIOINCLUSAO");
        builder.Property(x => x.DataInclusao).HasColumnName("DATAINCLUSAO").HasColumnType("datetime");
        builder.Property(x => x.HoraInclusao).HasColumnName("HORAINCLUSAO").HasColumnType("datetime");
        builder.Property(x => x.IdUsuarioAlteracao).HasColumnName("IDGLOUSUARIOALTERACAO");
        builder.Property(x => x.DataAlteracao).HasColumnName("DATAALTERACAO").HasColumnType("datetime");
        builder.Property(x => x.HoraAlteracao).HasColumnName("HORAALTERACAO").HasColumnType("datetime");
    }
}
