using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.GestaoFinanceira.Domain.Documentos;

namespace Versatus.GestaoFinanceira.Infrastructure.Mappings;

// FINDOCUMENTO (32 colunas) — analysis/E4-documento.md §2.1.
// FKs para tabelas de outros módulos (GLO*) não são mapeadas: int lógico (Artigo VIII).
public class DocumentoMapping : IEntityTypeConfiguration<Documento>
{
    public void Configure(EntityTypeBuilder<Documento> builder)
    {
        builder.ToTable("FINDOCUMENTO");

        // PK_FINDOCUMENTO (IDFINDOCUMENTO, IDGLOFILIAL) — sequencial por filial via GeradorSequencialService.
        builder.HasKey(x => new { x.IdDocumento, x.IdFilial });

        builder.Property(x => x.IdDocumento).HasColumnName("IDFINDOCUMENTO").ValueGeneratedNever();
        builder.Property(x => x.IdFilial).HasColumnName("IDGLOFILIAL").ValueGeneratedNever();

        builder.Property(x => x.IdTipoDocumento).HasColumnName("IDGLOTIPODOCUMENTO").IsRequired();
        builder.Property(x => x.NumeroDocumento).HasColumnName("NUMERODOCUMENTO").HasMaxLength(50).IsUnicode(false).IsRequired(false);
        builder.Property(x => x.IdOperacao).HasColumnName("IDGLOOPERACAO").IsRequired();
        builder.Property(x => x.IdSituacao).HasColumnName("IDSITUACAO").HasConversion<int>().IsRequired();
        builder.Property(x => x.IdCondicaoPagamento).HasColumnName("IDGLOCONDICAOPAGAMENTO").IsRequired();
        builder.Property(x => x.IdIndiceEconomico).HasColumnName("IDGLOINDICEECONOMICO").IsRequired();
        builder.Property(x => x.DataEmissao).HasColumnName("DATAEMISSAO").HasColumnType("datetime").IsRequired();
        builder.Property(x => x.Valor).HasColumnName("VALOR").HasPrecision(23, 8).IsRequired();
        builder.Property(x => x.ValorLiquidado).HasColumnName("VALORLIQUIDADO").HasPrecision(23, 8);
        builder.Property(x => x.ValorRevertido).HasColumnName("VALORREVERTIDO").HasPrecision(23, 8);
        builder.Property(x => x.ValorParcelado).HasColumnName("VALORPARCELADO").HasPrecision(23, 8);
        builder.Property(x => x.IdEntidade).HasColumnName("IDGLOENTIDADE").IsRequired();
        builder.Property(x => x.PagarReceber).HasColumnName("IDRECEBERPAGAR").HasConversion<int>().IsRequired();
        builder.Property(x => x.IdIndiceConversao).HasColumnName("IDGLOINDICECONVERSAO").IsRequired();
        builder.Property(x => x.ValorConvertido).HasColumnName("VALORCONVERTIDO").HasPrecision(23, 8);
        builder.Property(x => x.IdProcessoOrigem).HasColumnName("IDPROCESSOORIGEM").HasConversion<int?>();
        builder.Property(x => x.IdOrigem).HasColumnName("IDORIGEM");
        builder.Property(x => x.Historico).HasColumnName("HISTORICO").HasColumnType("text").IsUnicode(false).IsRequired(false);
        builder.Property(x => x.ValorCancelado).HasColumnName("VALORCANCELADO").HasPrecision(23, 8);
        builder.Property(x => x.NumeroCedente).HasColumnName("NUMEROCEDENTE").HasMaxLength(20).IsUnicode(false).IsRequired(false);

        // Liberação (RN-05-015)
        builder.Property(x => x.IdUsuarioLiberacao).HasColumnName("IDGLOUSUARIOLIBERACAO");
        builder.Property(x => x.DataLiberacao).HasColumnName("DATALIBERACAO").HasColumnType("datetime");
        builder.Property(x => x.HoraLiberacao).HasColumnName("HORALIBERACAO").HasColumnType("datetime");
        builder.Property(x => x.DocumentoLiberado).HasColumnName("DOCUMENTOLIBERADO").IsRequired();

        // Auditoria — inclusão e alteração NOT NULL (o legado grava a alteração também na inclusão — Q2).
        builder.Property(x => x.IdUsuarioInclusao).HasColumnName("IDGLOUSUARIOINCLUSAO");
        builder.Property(x => x.DataInclusao).HasColumnName("DATAINCLUSAO").HasColumnType("datetime").IsRequired();
        builder.Property(x => x.HoraInclusao).HasColumnName("HORAINCLUSAO").HasColumnType("datetime").IsRequired();
        builder.Property(x => x.IdUsuarioAlteracao).HasColumnName("IDGLOUSUARIOALTERACAO");
        builder.Property(x => x.DataAlteracao).HasColumnName("DATAALTERACAO").HasColumnType("datetime").IsRequired();
        builder.Property(x => x.HoraAlteracao).HasColumnName("HORAALTERACAO").HasColumnType("datetime").IsRequired();

        // Da base, sem coluna em FINDOCUMENTO (defaults das parcelas).
        builder.Ignore(x => x.IdPortador);
        builder.Ignore(x => x.IdFormaCobranca);

        // Agregado — Artigo V.
        // FK_FINDOCUMENTOPARCELA_FINDOCUMENTO (IDFINDOCUMENTO, IDGLOFILIAL)
        builder.HasMany(x => x.Parcelas)
            .WithOne()
            .HasForeignKey(p => new { p.IdDocumento, p.IdFilial })
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(x => x.Parcelas).HasField("_parcelas").UsePropertyAccessMode(PropertyAccessMode.Field);

        // FK_FINDOCUMENTOTRIBUTO_FINDOCUMENTO
        builder.HasMany(x => x.Tributos)
            .WithOne()
            .HasForeignKey(t => new { t.IdDocumento, t.IdFilial })
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(x => x.Tributos).HasField("_tributos").UsePropertyAccessMode(PropertyAccessMode.Field);

        // FK_FINDOCTOITEMFINANCEIRO_FINDOCUMENTO
        builder.HasMany(x => x.ItensFinanceiros)
            .WithOne()
            .HasForeignKey(i => new { i.IdDocumento, i.IdFilial })
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(x => x.ItensFinanceiros).HasField("_itensFinanceiros").UsePropertyAccessMode(PropertyAccessMode.Field);

        // FK_FINDOCUMENTOCOMISSIONADO_FINFOCUMENTO (sic)
        builder.HasMany(x => x.Comissionados)
            .WithOne()
            .HasForeignKey(c => new { c.IdDocumento, c.IdFilial })
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(x => x.Comissionados).HasField("_comissionados").UsePropertyAccessMode(PropertyAccessMode.Field);

        // FK_FINDOCUMENTOCARTAO_FINDOCUMENTO — 1:1 (a PK do cartão é a do documento).
        builder.HasOne(x => x.Cartao)
            .WithOne()
            .HasForeignKey<DocumentoCartao>(c => new { c.IdDocumento, c.IdFilial })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
