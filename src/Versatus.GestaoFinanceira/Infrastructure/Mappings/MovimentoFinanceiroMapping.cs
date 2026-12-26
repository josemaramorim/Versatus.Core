using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.GestaoFinanceira.Domain.Movimentos;

namespace Versatus.GestaoFinanceira.Infrastructure.Mappings;

// FINMOVIMENTO (31 colunas) — analysis/E5-movimento.md §2.
// FKs para tabelas de outros módulos (GLO*) e do E2/E3 ficam como int lógico (Artigo VIII).
public class MovimentoFinanceiroMapping : IEntityTypeConfiguration<MovimentoFinanceiro>
{
    public void Configure(EntityTypeBuilder<MovimentoFinanceiro> builder)
    {
        // Trigger que desmarca o saldo conferido — trata uma linha por comando (DÚVIDA-E5-5).
        builder.ToTable("FINMOVIMENTO", t => t.HasTrigger("TRGFINMOVIMENTOSALDOCAIXABANCO"));

        // PK_FINMOVIMENTO (IDFINMOVIMENTO, IDGLOFILIAL) — sequencial por filial via GeradorSequencialService.
        builder.HasKey(x => new { x.IdMovimentoFinanceiro, x.IdFilial });

        builder.Property(x => x.IdMovimentoFinanceiro).HasColumnName("IDFINMOVIMENTO").ValueGeneratedNever();
        builder.Property(x => x.IdFilial).HasColumnName("IDGLOFILIAL").ValueGeneratedNever();
        builder.Property(x => x.IdCaixaBanco).HasColumnName("IDFINCAIXABANCO").IsRequired();
        builder.Property(x => x.IdOperacao).HasColumnName("IDGLOOPERACAO").IsRequired();
        builder.Property(x => x.DataMovimento).HasColumnName("DATAMOVIMENTO").HasColumnType("datetime").IsRequired();
        builder.Property(x => x.Historico).HasColumnName("HISTORICO").HasColumnType("text").IsUnicode(false).IsRequired(false);
        builder.Property(x => x.IdNatureza).HasColumnName("IDNATUREZA").HasConversion<int>().IsRequired();
        builder.Property(x => x.Valor).HasColumnName("VALOR").HasPrecision(23, 8).IsRequired();
        builder.Property(x => x.Documento).HasColumnName("DOCUMENTO").HasMaxLength(50).IsUnicode(false).IsRequired(false);
        builder.Property(x => x.IdSituacao).HasColumnName("IDSITUACAO").HasConversion<int>().IsRequired();

        // Conciliação
        builder.Property(x => x.Conciliado).HasColumnName("CONCILIADO").IsRequired();
        builder.Property(x => x.DataConciliacao).HasColumnName("DATACONCILIACAO").HasColumnType("datetime");
        builder.Property(x => x.DataEfetivacaoConciliacao).HasColumnName("DATAEFETIVACAOCONCILIACAO").HasColumnType("datetime");
        builder.Property(x => x.HoraEfetivacaoConciliacao).HasColumnName("HORAEFETIVACAOCONCILIACAO").HasColumnType("datetime");
        builder.Property(x => x.IdUsuarioEfetivacaoConciliacao).HasColumnName("IDGLOUSUARIOEFETIVACAOCONCILIACAO");
        builder.Property(x => x.DataDesconciliacao).HasColumnName("DATADESCONCILIACAO").HasColumnType("datetime");
        builder.Property(x => x.HoraDesconciliacao).HasColumnName("HORADESCONCILIACAO").HasColumnType("datetime");
        builder.Property(x => x.IdUsuarioDesconciliacao).HasColumnName("IDGLOUSUARIODESCONCILIACAO");
        builder.Property(x => x.ExtratoAutomatico).HasColumnName("EXTRATOAUTOMATICO").IsRequired();

        // Origem e transação entre filiais
        builder.Property(x => x.IdProcessoOrigem).HasColumnName("IDPROCESSOORIGEM").HasConversion<int?>();
        builder.Property(x => x.IdOrigem).HasColumnName("IDORIGEM");
        builder.Property(x => x.IdOrigemTransacao).HasColumnName("IDORIGEMTRANSACAO");
        builder.Property(x => x.IdProcessoOrigemTransacao).HasColumnName("IDPROCESSOORIGEMTRANSACAO").HasConversion<int?>();

        builder.Property(x => x.IdDominioPeriodo).HasColumnName("IDFINDOMINIOPERIODO");

        // Movimento de entidade
        builder.Property(x => x.IdEntidade).HasColumnName("IDGLOENTIDADE");
        builder.Property(x => x.LancaMovtoEntidade).HasColumnName("LANCAMOVTOENTIDADE").IsRequired();
        builder.Property(x => x.IdNaturezaEntidade).HasColumnName("IDNATUREZAMOVTOENTIDADE").HasConversion<int?>();
        builder.Property(x => x.TipoEntidade).HasColumnName("IDTIPOENTIDADE");

        // Auditoria (só inclusão)
        builder.Property(x => x.IdUsuarioInclusao).HasColumnName("IDGLOUSUARIOINCLUSAO");
        builder.Property(x => x.DataInclusao).HasColumnName("DATAINCLUSAO").HasColumnType("datetime");
        builder.Property(x => x.HoraInclusao).HasColumnName("HORAINCLUSAO").HasColumnType("datetime");

        // IDX_FINMOVIMENTO01 / 02 — não únicos, iguais aos do banco.
        builder.HasIndex(x => new { x.IdFilial, x.DataMovimento, x.IdCaixaBanco, x.IdEntidade, x.IdMovimentoFinanceiro })
            .HasDatabaseName("IDX_FINMOVIMENTO01");
        builder.HasIndex(x => new { x.IdFilial, x.IdProcessoOrigem, x.IdOrigem, x.IdMovimentoFinanceiro })
            .HasDatabaseName("IDX_FINMOVIMENTO02");
    }
}
