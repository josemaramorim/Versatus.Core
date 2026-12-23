using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.GestaoFinanceira.Domain.Bancos;
using Versatus.GestaoFinanceira.Domain.Documentos;

namespace Versatus.GestaoFinanceira.Infrastructure.Mappings;

// FINDOCUMENTOMOVTO (20 colunas, 19 mapeadas) — analysis/E4-parcela.md §2.3.
// IDFINLIQUIDACAOESTORNO não é mapeada: o legado nunca grava (Q3, DÚVIDA-E4-9).
public class DocumentoMovtoMapping : IEntityTypeConfiguration<DocumentoMovto>
{
    public void Configure(EntityTypeBuilder<DocumentoMovto> builder)
    {
        builder.ToTable("FINDOCUMENTOMOVTO");

        // PK_FINDOCUMENTOMOVTO (IDFINDOCUMENTOMOVTO, IDGLOFILIALMOVTO) — filial DO MOVIMENTO.
        builder.HasKey(x => new { x.IdDocumentoMovto, x.IdFilialMovimento });

        builder.Property(x => x.IdDocumentoMovto).HasColumnName("IDFINDOCUMENTOMOVTO").ValueGeneratedNever();
        builder.Property(x => x.IdFilialMovimento).HasColumnName("IDGLOFILIALMOVTO").ValueGeneratedNever();
        builder.Property(x => x.IdFilial).HasColumnName("IDGLOFILIAL").IsRequired();
        builder.Property(x => x.IdDocumentoParcela).HasColumnName("IDFINDOCUMENTOPARCELA").IsRequired();
        builder.Property(x => x.IdOperacao).HasColumnName("IDGLOOPERACAO").IsRequired();
        builder.Property(x => x.TipoMovimento).HasColumnName("IDTIPODOCTOMOVTO").HasConversion<int>().IsRequired();
        builder.Property(x => x.IdIndiceLiquidacao).HasColumnName("IDGLOINDICELIQUIDACAO").IsRequired();
        builder.Property(x => x.DataMovimento).HasColumnName("DATAMOVTO").HasColumnType("datetime").IsRequired();
        builder.Property(x => x.Valor).HasColumnName("VALOR").HasPrecision(23, 8).IsRequired();
        builder.Property(x => x.ValorMovimento).HasColumnName("VALORMOVTO").HasPrecision(23, 8).IsRequired();
        builder.Property(x => x.ValorMovimentoConvertido).HasColumnName("VALORMOVTOCONVERTIDO").HasPrecision(23, 8);
        builder.Property(x => x.VariacaoCambial).HasColumnName("VARIACAOCAMBIAL").HasPrecision(23, 8);
        builder.Property(x => x.ValorConvertido).HasColumnName("VALORCONVERTIDO").HasPrecision(23, 8);
        builder.Property(x => x.IdPortador).HasColumnName("IDGLOPORTADOR").IsRequired();
        builder.Property(x => x.IdProcessoOrigem).HasColumnName("IDPROCESSOORIGEM").HasConversion<int>().IsRequired();
        builder.Property(x => x.IdOrigem).HasColumnName("IDORIGEM").IsRequired();
        builder.Property(x => x.IdUsuarioAprovacao).HasColumnName("IDGLOUSUARIOAPROVACAO");
        builder.Property(x => x.DataAprovacao).HasColumnName("DATAAPROVACAO").HasColumnType("datetime");

        // FK_FINDOCUMENTOMOVTO_FINCOBRADOR (IDFINCOBRADOR, IDGLOFILIAL)
        builder.Property(x => x.IdCobrador).HasColumnName("IDFINCOBRADOR");
        builder.HasOne<Cobrador>()
            .WithMany()
            .HasForeignKey(x => new { x.IdCobrador, x.IdFilial })
            .OnDelete(DeleteBehavior.Restrict);

        // Agregado: FK_FINDOCTOMOVTOITEMFINANCEIRO_FINDOCUMENTOMOVTO (IDFINDOCUMENTOMOVTO, IDGLOFILIALMOVTO).
        builder.HasMany(x => x.ItensFinanceiros)
            .WithOne()
            .HasForeignKey(i => new { i.IdDocumentoMovto, i.IdFilialMovimento })
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(x => x.ItensFinanceiros).HasField("_itensFinanceiros").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
