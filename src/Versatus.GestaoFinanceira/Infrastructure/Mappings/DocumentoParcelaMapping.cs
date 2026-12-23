using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.GestaoFinanceira.Domain.Bancos;
using Versatus.GestaoFinanceira.Domain.Documentos;

namespace Versatus.GestaoFinanceira.Infrastructure.Mappings;

// FINDOCUMENTOPARCELA (55 colunas, 54 mapeadas) — analysis/E4-parcela.md §2.1.
// FKs para outros módulos (GLO*) e para FINPROGRAMACAOCOBRANCA (E12, ainda não mapeada) ficam
// como int lógico (Artigo VIII).
public class DocumentoParcelaMapping : IEntityTypeConfiguration<DocumentoParcela>
{
    public void Configure(EntityTypeBuilder<DocumentoParcela> builder)
    {
        // TRGFINDOCUMENTOPARCELA (INSERT/UPDATE/DELETE — estatística do cliente, OP-E4-28): o EF não
        // pode usar OUTPUT sem INTO numa tabela com trigger. A trigger lê uma linha por comando:
        // gravar uma parcela por comando é decidido no E4-T07 (DÚVIDA-E4-6).
        builder.ToTable("FINDOCUMENTOPARCELA", t => t.HasTrigger("TRGFINDOCUMENTOPARCELA"));

        // PK_FINDOCUMENTOPARCELA (IDGLOFILIAL, IDFINDOCUMENTOPARCELA) — filial em 1º; sequencial por filial.
        builder.HasKey(x => new { x.IdFilial, x.IdDocumentoParcela });

        builder.Property(x => x.IdDocumentoParcela).HasColumnName("IDFINDOCUMENTOPARCELA").ValueGeneratedNever();
        builder.Property(x => x.IdFilial).HasColumnName("IDGLOFILIAL").ValueGeneratedNever();
        builder.Property(x => x.IdDocumento).HasColumnName("IDFINDOCUMENTO").IsRequired();

        builder.Property(x => x.NumeroParcela).HasColumnName("NUMEROPARCELA").IsRequired();
        builder.Property(x => x.Ativo).HasColumnName("ATIVO").IsRequired();
        builder.Property(x => x.IdSituacao).HasColumnName("IDSITUACAO").HasConversion<int>().IsRequired();
        builder.Property(x => x.TipoRegistro).HasColumnName("IDTIPOREGISTRO").HasConversion<int>().IsRequired();
        builder.Property(x => x.IdPortador).HasColumnName("IDGLOPORTADOR").IsRequired();
        builder.Property(x => x.DataVencimento).HasColumnName("DATAVENCIMENTO").HasColumnType("datetime").IsRequired();
        builder.Property(x => x.Valor).HasColumnName("VALOR").HasPrecision(23, 8).IsRequired();
        builder.Property(x => x.ValorLiquidado).HasColumnName("VALORLIQUIDADO").HasPrecision(23, 8);
        builder.Property(x => x.ValorRevertido).HasColumnName("VALORREVERTIDO").HasPrecision(23, 8);
        builder.Property(x => x.ValorConvertido).HasColumnName("VALORCONVERTIDO").HasPrecision(23, 8);
        builder.Property(x => x.DataUltimaLiquidacao).HasColumnName("DATAULTIMALIQUIDACAO").HasColumnType("datetime");
        builder.Property(x => x.ItemFinanceiroConvertido).HasColumnName("ITEMFINANCEIROCONVERTIDO").HasPrecision(23, 8);
        builder.Property(x => x.ItemFinanceiro).HasColumnName("ITEMFINANCEIRO").HasPrecision(23, 8);
        builder.Property(x => x.AVista).HasColumnName("AVISTA");
        builder.Property(x => x.IdFormaCobrancaParcela).HasColumnName("IDGLOFORMACOBRANCA").IsRequired();
        builder.Property(x => x.DataCobranca).HasColumnName("DATACOBRANCA").HasColumnType("datetime");
        builder.Property(x => x.HoraCobranca).HasColumnName("HORACOBRANCA").HasColumnType("datetime");
        builder.Property(x => x.ValorCancelado).HasColumnName("VALORCANCELADO").HasPrecision(23, 8);

        // FK_FINDOCUMENTOPARCELA_FINCONTABANCARIA (IDFINCAIXABANCO, IDGLOFILIAL) — [E14] conta do boleto.
        builder.Property(x => x.IdCaixaBancoParcela).HasColumnName("IDFINCAIXABANCO");
        builder.HasOne<ContaBancaria>()
            .WithMany()
            .HasForeignKey(x => new { x.IdCaixaBancoParcela, x.IdFilial })
            .OnDelete(DeleteBehavior.Restrict);

        // FK_FINDOCUMENTOPARCELA_FINCOBRADOR (IDFINCOBRADOR, IDGLOFILIAL)
        builder.Property(x => x.IdCobrador).HasColumnName("IDFINCOBRADOR");
        builder.HasOne<Cobrador>()
            .WithMany()
            .HasForeignKey(x => new { x.IdCobrador, x.IdFilial })
            .OnDelete(DeleteBehavior.Restrict);

        // Aprovação (E14-T06)
        builder.Property(x => x.IdUsuarioAprovacao).HasColumnName("IDGLOUSUARIOAPROVACAO");
        builder.Property(x => x.DataAprovacao).HasColumnName("DATAAPROVACAO").HasColumnType("datetime");
        builder.Property(x => x.HoraAprovacao).HasColumnName("HORAAPROVACAO").HasColumnType("datetime");
        builder.Property(x => x.DocumentoAprovado).HasColumnName("DOCUMENTOAPROVADO").IsRequired();

        // Favorecido
        builder.Property(x => x.IdBanco).HasColumnName("IDGLOBANCO");
        Texto(builder.Property(x => x.NumeroAgencia), "NUMEROAGENCIA", 4);
        Texto(builder.Property(x => x.DigitoAgencia), "DIGITOAGENCIA", 1);
        Texto(builder.Property(x => x.ContaCorrente), "CONTACORRENTE", 10);
        Texto(builder.Property(x => x.DigitoConta), "DIGITOCONTA", 2);
        Texto(builder.Property(x => x.Favorecido), "FAVORECIDO", 50);
        Texto(builder.Property(x => x.TipoConta), "TIPOCONTA", 20);
        Texto(builder.Property(x => x.CpfCnpjFavorecido), "CPFCNPJFAVORECIDO", 20);
        Texto(builder.Property(x => x.Complemento), "COMPLEMENTO", 50);

        builder.Property(x => x.IdProgramacaoCobrancaUltimo).HasColumnName("IDFINPROGRAMACAOCOBRANCAULTIMO");

        // [E14] Boleto / remessa
        builder.Property(x => x.Boleto).HasColumnName("BOLETO").IsRequired();
        Texto(builder.Property(x => x.NossoNumero), "NOSSONUMERO", 20);
        Texto(builder.Property(x => x.NossoNumeroDigito), "DIGITONOSSONUMERO", 1);
        Texto(builder.Property(x => x.CodigoBarras), "CODIGOBARRA", 60);
        Texto(builder.Property(x => x.LinhaDigitavel), "LINHADIGITAVEL", 100);
        Texto(builder.Property(x => x.CodigoBarraFormatado), "CODIGOBARRAFORMATADO", 100);
        Texto(builder.Property(x => x.NossoNumeroFormatado), "NOSSONUMEROFORMATADO", 30);
        Texto(builder.Property(x => x.AgenciaCodigoCedenteFormatado), "AGENCIACODIGOCEDENTEFORMATADO", 20);
        Texto(builder.Property(x => x.NomeArquivoRemessa), "NOMEARQUIVOREMESSA", 20);
        builder.Property(x => x.DataArquivoRemessa).HasColumnName("DATAREMESSA").HasColumnType("datetime");
        builder.Property(x => x.HoraArquivoRemessa).HasColumnName("HORAREMESSA").HasColumnType("datetime");
        builder.Property(x => x.DataProcessamentoBoleto).HasColumnName("DATAPROCESSAMENTOBOLETO").HasColumnType("datetime");
        Texto(builder.Property(x => x.InstrucaoComplementar), "INSTRUCAOCOMPLEMENTAR", 100);
        builder.Property(x => x.MensagemErroEnvioEmailBoleto).HasColumnName("MENSAGEMERROENVIOEMAILBOLETO").HasColumnType("text").IsUnicode(false);
        builder.Property(x => x.StatusEnvioEmailBoleto).HasColumnName("IDBOLETOENVIADOEMAIL");
        builder.Property(x => x.NossoNumeroSequencial).HasColumnName("NOSSONUMEROSEQUENCIAL").HasPrecision(17, 2);
        builder.Property(x => x.Remessa).HasColumnName("REMESSA");

        // Da base, sem coluna (cálculo em memória). IDGLOINDICEECONOMICO não é mapeada (DÚVIDA-E4-9).
        builder.Ignore(x => x.IdFormaPagamento);
        builder.Ignore(x => x.ParcelaLiquidada);
        builder.Ignore(x => x.DataVencimentoDefinida);
        builder.Ignore(x => x.PercentualDivisao);
        builder.Ignore(x => x.PercentualDivisaoNovo);

        // Agregado: FK_FINDOCUMENTOMOVTO_FINDOCUMENTOPARCELA (IDGLOFILIAL, IDFINDOCUMENTOPARCELA) — Artigo V.
        builder.HasMany(x => x.Movimentos)
            .WithOne()
            .HasForeignKey(m => new { m.IdFilial, m.IdDocumentoParcela })
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(x => x.Movimentos).HasField("_movimentos").UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void Texto(PropertyBuilder<string?> property, string coluna, int tamanho)
        => property.HasColumnName(coluna).HasMaxLength(tamanho).IsUnicode(false);
}
