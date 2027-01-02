using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Versatus.AcessoGlobal.Domain.Entities;

namespace Versatus.AcessoGlobal.Infrastructure.Mappings;

// Origem: acesso.global/TipoComissao.cs ([TableName("GloTipoComissao")], [TableColumn]). Colunas conferidas no
// INFORMATION_SCHEMA do banco de dev (spec_ftipocomissao §2): percentuais numeric(8,4) nulos (default ZERO).
public class TipoComissaoMapping : IEntityTypeConfiguration<TipoComissao>
{
    public void Configure(EntityTypeBuilder<TipoComissao> builder)
    {
        builder.ToTable("GLOTIPOCOMISSAO");
        builder.HasKey(t => t.IdTipoComissao);
        builder.Property(t => t.IdTipoComissao).HasColumnName("IDGLOTIPOCOMISSAO").ValueGeneratedNever();
        builder.Property(t => t.Descricao).HasColumnName("DESCRICAO").HasMaxLength(100).IsUnicode(false).IsRequired();
        builder.Property(t => t.Ativo).HasColumnName("ATIVO").IsRequired();

        // Nulos no banco (default ZERO): o serviço lê nulo como 0.
        builder.Property(t => t.PercentualVenda).HasColumnName("PERCENTUALVENDA").HasPrecision(8, 4);
        builder.Property(t => t.PercentualRecebimento).HasColumnName("PERCENTUALRECEBIMENTO").HasPrecision(8, 4);
        builder.Property(t => t.PercentualPedido).HasColumnName("PERCENTUALPEDIDO").HasPrecision(8, 4);

        builder.Property(t => t.IdUsuarioInclusao).HasColumnName("IDGLOUSUARIOINCLUSAO");
        builder.Property(t => t.DataInclusao).HasColumnName("DATAINCLUSAO");
        builder.Property(t => t.HoraInclusao).HasColumnName("HORAINCLUSAO");
        builder.Property(t => t.IdUsuarioAlteracao).HasColumnName("IDGLOUSUARIOALTERACAO");
        builder.Property(t => t.DataAlteracao).HasColumnName("DATAALTERACAO");
        builder.Property(t => t.HoraAlteracao).HasColumnName("HORAALTERACAO");
    }
}

// Origem: acesso.global/TipoComissaoRegra.cs ([TableName("GloTipoComissaoRegra")]). USADESCONTO e USAACRESCIMO aceitam
// nulo no banco (lidos como false).
public class TipoComissaoRegraMapping : IEntityTypeConfiguration<TipoComissaoRegra>
{
    public void Configure(EntityTypeBuilder<TipoComissaoRegra> builder)
    {
        builder.ToTable("GLOTIPOCOMISSAOREGRA");
        builder.HasKey(r => r.IdTipoComissaoRegra);
        builder.Property(r => r.IdTipoComissaoRegra).HasColumnName("IDGLOTIPOCOMISSAOREGRA").ValueGeneratedNever();
        builder.Property(r => r.IdTipoComissao).HasColumnName("IDGLOTIPOCOMISSAO").IsRequired();
        builder.Property(r => r.Prioridade).HasColumnName("PRIORIDADE").IsRequired();
        builder.Property(r => r.ValorBinario).HasColumnName("VALORBINARIO").IsRequired();

        builder.Property(r => r.UtilizaPercentualPadrao).HasColumnName("UTILIZAPERCENTUALPADRAO").IsRequired();
        builder.Property(r => r.AssumirPercentual).HasColumnName("ASSUMIRPERCENTUAL").IsRequired();
        builder.Property(r => r.SairRegraComissao).HasColumnName("SAIRREGRACOMISSAO").IsRequired();
        builder.Property(r => r.UsaComissionado).HasColumnName("USACOMISSIONADO").IsRequired();
        builder.Property(r => r.UsaEstoque).HasColumnName("USAESTOQUE").IsRequired();
        builder.Property(r => r.UsaTabelaPreco).HasColumnName("USATABELAPRECO").IsRequired();
        builder.Property(r => r.UsaGrupo).HasColumnName("USAGRUPO").IsRequired();
        builder.Property(r => r.UsaEstado).HasColumnName("USAESTADO").IsRequired();
        builder.Property(r => r.UsaQtde).HasColumnName("USAQTDE").IsRequired();
        builder.Property(r => r.UsaValor).HasColumnName("USAVALOR").IsRequired();
        builder.Property(r => r.UsaCondicaoPagamento).HasColumnName("USACONDICAOPAGAMENTO").IsRequired();
        builder.Property(r => r.UsaAreaVenda).HasColumnName("USAAREAVENDA").IsRequired();
        builder.Property(r => r.UsaTipoComissao).HasColumnName("USATIPOCOMISSAO").IsRequired();
        builder.Property(r => r.UsaLinha).HasColumnName("USALINHA").IsRequired();
        builder.Property(r => r.UsaFabricante).HasColumnName("USAFABRICANTE").IsRequired();
        builder.Property(r => r.UsaEquipe).HasColumnName("USAEQUIPE").IsRequired();
        builder.Property(r => r.UsaDesconto).HasColumnName("USADESCONTO").HasConversion<short?>();
        builder.Property(r => r.UsaAcrescimo).HasColumnName("USAACRESCIMO").HasConversion<short?>();

        builder.HasOne<TipoComissao>().WithMany().HasForeignKey(r => r.IdTipoComissao).OnDelete(DeleteBehavior.NoAction);
    }
}
