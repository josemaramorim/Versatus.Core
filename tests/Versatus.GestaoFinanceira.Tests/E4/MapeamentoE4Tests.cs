using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.GestaoFinanceira.Infrastructure;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E4;

/// <summary>
/// E4-T04 — DbSets do épico E4 + teste de mapeamento (InMemory). Cobre E4-T03: tabela e ordem física
/// das PKs compostas (analysis/E4-documento.md §2, E4-parcela.md §2), materialização do agregado
/// Documento → Parcelas → Movimentos → Itens + tributos/itens/comissionados/cartão, cancelamento como
/// raiz própria, colunas anuláveis das bases do E1, propriedades sem coluna e o índice UNIQUE do item.
/// </summary>
public class MapeamentoE4Tests
{
    private static GestaoFinanceiraDbContext NovoContexto(string banco) =>
        new(new DbContextOptionsBuilder<GestaoFinanceiraDbContext>().UseInMemoryDatabase(banco).Options);

    private static readonly DateTime Emissao = new(2026, 12, 23);

    private static Documento NovoDocumento(int id, int filial) => new()
    {
        IdDocumento = id,
        IdFilial = filial,
        IdTipoDocumento = 3,
        IdOperacao = 4,
        IdSituacao = SituacaoDocumento.Aberto,
        IdCondicaoPagamento = 5,
        IdIndiceEconomico = 1,
        IdIndiceConversao = 1,
        IdEntidade = 99,
        PagarReceber = PagarReceberTipo.Receber,
        DataEmissao = Emissao,
        Valor = 300m,
        DataInclusao = Emissao,
        HoraInclusao = Emissao.AddHours(9),
        DataAlteracao = Emissao,
        HoraAlteracao = Emissao.AddHours(9),
    };

    private static DocumentoParcela NovaParcela(int id, int filial, int idDocumento, int numero) => new()
    {
        IdDocumentoParcela = id,
        IdFilial = filial,
        IdDocumento = idDocumento,
        NumeroParcela = numero,
        Ativo = true,
        IdSituacao = SituacaoDocumento.Aberto,
        TipoRegistro = RegistroDocumentoTipo.Normal,
        IdPortador = 2,
        IdFormaCobrancaParcela = 6,
        DataVencimento = Emissao.AddMonths(numero),
        Valor = 150.12345678m,
    };

    [Theory]
    [InlineData("Documentos", typeof(Documento))]
    [InlineData("DocumentoParcelas", typeof(DocumentoParcela))]
    [InlineData("DocumentoMovtos", typeof(DocumentoMovto))]
    [InlineData("DoctoMovtoItensFinanceiros", typeof(DoctoMovtoItemFinanceiro))]
    [InlineData("DocumentoTributos", typeof(DocumentoTributo))]
    [InlineData("DoctoItensFinanceiros", typeof(DoctoItemFinanceiro))]
    [InlineData("DocumentoCartoes", typeof(DocumentoCartao))]
    [InlineData("DocumentoComissionados", typeof(DocumentoComissionado))]
    [InlineData("DoctosCancelados", typeof(DoctoCancelado))]
    [InlineData("DoctoCanceladoParcelas", typeof(DoctoCanceladoParcela))]
    public void DbContext_DeveExporDbSetDaEntidadeE4(string propriedade, Type entidade)
    {
        var prop = typeof(GestaoFinanceiraDbContext).GetProperty(propriedade);

        prop.Should().NotBeNull($"o DbSet {propriedade} deve estar registrado");
        prop!.PropertyType.Should().Be(typeof(DbSet<>).MakeGenericType(entidade));
    }

    [Theory]
    [InlineData(typeof(Documento), "FINDOCUMENTO", new[] { "IDFINDOCUMENTO", "IDGLOFILIAL" })]
    [InlineData(typeof(DocumentoParcela), "FINDOCUMENTOPARCELA", new[] { "IDGLOFILIAL", "IDFINDOCUMENTOPARCELA" })]
    [InlineData(typeof(DocumentoMovto), "FINDOCUMENTOMOVTO", new[] { "IDFINDOCUMENTOMOVTO", "IDGLOFILIALMOVTO" })]
    [InlineData(typeof(DoctoMovtoItemFinanceiro), "FINDOCTOMOVTOITEMFINANCEIRO", new[] { "IDFINITEMFINANCEIRO", "IDFINDOCUMENTOMOVTO", "IDGLOFILIALMOVTO" })]
    [InlineData(typeof(DocumentoTributo), "FINDOCUMENTOTRIBUTO", new[] { "IDFINDOCUMENTO", "IDGLOFILIAL", "IDGLOTRIBUTO" })]
    [InlineData(typeof(DoctoItemFinanceiro), "FINDOCTOITEMFINANCEIRO", new[] { "IDFINDOCTOITEMFINANCEIRO", "IDGLOFILIAL" })]
    [InlineData(typeof(DocumentoCartao), "FINDOCUMENTOCARTAO", new[] { "IDFINDOCUMENTO", "IDGLOFILIAL" })]
    [InlineData(typeof(DocumentoComissionado), "FINDOCUMENTOCOMISSIONADO", new[] { "IDFINDOCUMENTO", "IDGLOCOMISSIONADO", "IDGLOFILIAL" })]
    [InlineData(typeof(DoctoCancelado), "FINDOCTOCANCELADO", new[] { "IDFINDOCTOCANCELADO", "IDGLOFILIAL" })]
    [InlineData(typeof(DoctoCanceladoParcela), "FINDOCTOCANCELADOPARCELA", new[] { "IDFINDOCTOCANCELADOPARCELA", "IDGLOFILIAL" })]
    public void Mapeamento_DeveUsarTabelaEPkNaOrdemFisica(Type entidade, string tabela, string[] colunasPk)
    {
        using var ctx = NovoContexto(nameof(Mapeamento_DeveUsarTabelaEPkNaOrdemFisica));
        var tipo = ctx.Model.FindEntityType(entidade)!;

        tipo.GetTableName().Should().Be(tabela);
        tipo.FindPrimaryKey()!.Properties.Select(p => p.GetColumnName()).Should().Equal(colunasPk);
    }

    [Fact]
    public async Task Documento_DevePersistirEMaterializarOAgregadoInteiro()
    {
        var banco = Guid.NewGuid().ToString();
        await using (var ctx = NovoContexto(banco))
        {
            var documento = NovoDocumento(1, 10);
            documento.ValorParcelado = 290m;
            documento.IdProcessoOrigem = ProcessoOrigem.Documento;
            documento.IdOrigem = 1;
            documento.Historico = "Histórico padrão";

            var parcela = NovaParcela(1, 10, 1, 1);
            var movimento = new DocumentoMovto
            {
                IdDocumentoMovto = 1, IdFilialMovimento = 10, IdFilial = 10, IdDocumentoParcela = 1,
                IdOperacao = 4, TipoMovimento = TipoDocumentoMovimento.Liquidacao, IdIndiceLiquidacao = 1,
                DataMovimento = Emissao, Valor = 100m, ValorMovimento = 102m, IdPortador = 2,
                IdProcessoOrigem = ProcessoOrigem.Liquidacao, IdOrigem = 55,
            };
            movimento.AdicionarItemFinanceiro(new DoctoMovtoItemFinanceiro
            {
                IdItemFinanceiro = 7, IdDocumentoMovto = 1, IdFilialMovimento = 10,
                IdAplicar = ItemFinanceiroAplicar.DepoisVencimento, IdAplicacao = ItemFinanceiroAplicacao.ValorParcelado,
                Valor = 2m, ValorCalculado = 2m,
            });
            parcela.AdicionarMovimento(movimento);
            documento.AdicionarParcela(parcela);
            documento.AdicionarParcela(NovaParcela(2, 10, 1, 2));

            documento.AdicionarTributo(new DocumentoTributo { IdDocumento = 1, IdFilial = 10, IdTributo = 3, BaseCalculo = 300m, Percentual = 3.33333333m, Valor = 10m });
            documento.AdicionarItemFinanceiro(new DoctoItemFinanceiro
            {
                IdDoctoItemFinanceiro = 1, IdFilial = 10, IdDocumento = 1, IdItemFinanceiro = 7,
                IdAplicar = ItemFinanceiroAplicar.DepoisVencimento, IdAplicacao = ItemFinanceiroAplicacao.ValorParcelado, Valor = 2m,
            });
            documento.AdicionarComissionado(new DocumentoComissionado { IdDocumento = 1, IdComissionado = 8, IdFilial = 10, Percentual = 2.5m });
            documento.Cartao = new DocumentoCartao { IdDocumento = 1, IdFilial = 10, IdBandeiraCartao = 1, TipoCartao = TipoCartao.Credito, Taxa = 1.99m };

            ctx.Documentos.Add(documento);
            await ctx.SaveChangesAsync();
        }

        await using (var ctx = NovoContexto(banco))
        {
            var lido = await ctx.Documentos
                .Include(d => d.Parcelas).ThenInclude(p => p.Movimentos).ThenInclude(m => m.ItensFinanceiros)
                .Include(d => d.Tributos)
                .Include(d => d.ItensFinanceiros)
                .Include(d => d.Comissionados)
                .Include(d => d.Cartao)
                .SingleAsync();

            lido.ValorParcelado.Should().Be(290m);
            lido.IdProcessoOrigem.Should().Be(ProcessoOrigem.Documento);
            lido.Historico.Should().Be("Histórico padrão");
            lido.Parcelas.Should().HaveCount(2);
            lido.Parcelas.Single(p => p.NumeroParcela == 1).Valor.Should().Be(150.12345678m);

            var movimento = lido.Parcelas.Single(p => p.NumeroParcela == 1).Movimentos.Should().ContainSingle().Subject;
            movimento.TipoMovimento.Should().Be(TipoDocumentoMovimento.Liquidacao);
            movimento.ItensFinanceiros.Should().ContainSingle().Which.ValorCalculado.Should().Be(2m);

            lido.Tributos.Should().ContainSingle().Which.Percentual.Should().Be(3.33333333m);
            lido.ItensFinanceiros.Should().ContainSingle().Which.IdItemFinanceiro.Should().Be(7);
            lido.Comissionados.Should().ContainSingle().Which.Percentual.Should().Be(2.5m);
            lido.Cartao!.TipoCartao.Should().Be(TipoCartao.Credito);
        }
    }

    [Fact]
    public async Task Documento_SemCartao_DeveMaterializarComCartaoNulo()
    {
        var banco = Guid.NewGuid().ToString();
        await using (var ctx = NovoContexto(banco))
        {
            ctx.Documentos.Add(NovoDocumento(1, 10));
            await ctx.SaveChangesAsync();
        }

        await using (var ctx = NovoContexto(banco))
        {
            (await ctx.Documentos.Include(d => d.Cartao).SingleAsync()).Cartao.Should().BeNull();
        }
    }

    [Fact]
    public async Task ColunasAnulaveisDasBasesDoE1_DevemAceitarNulo()
    {
        // E4-T03: IdOrigem/IdProcessoOrigem/ValorConvertido do documento, IdCobrador/IdBanco/AVista/
        // ValorCancelado da parcela e Dias/AplicarComissao do item aceitam NULL no banco.
        var banco = Guid.NewGuid().ToString();
        await using (var ctx = NovoContexto(banco))
        {
            var documento = NovoDocumento(1, 10);
            documento.AdicionarParcela(NovaParcela(1, 10, 1, 1));
            documento.AdicionarItemFinanceiro(new DoctoItemFinanceiro
            {
                IdDoctoItemFinanceiro = 1, IdFilial = 10, IdDocumento = 1, IdItemFinanceiro = 7,
                IdAplicar = ItemFinanceiroAplicar.NaoAplicar, IdAplicacao = ItemFinanceiroAplicacao.ValorParcelado, Valor = 1m,
            });
            ctx.Documentos.Add(documento);
            await ctx.SaveChangesAsync();
        }

        await using (var ctx = NovoContexto(banco))
        {
            var lido = await ctx.Documentos.Include(d => d.Parcelas).Include(d => d.ItensFinanceiros).SingleAsync();

            lido.IdOrigem.Should().BeNull();
            lido.IdProcessoOrigem.Should().BeNull();
            lido.ValorConvertido.Should().BeNull();
            var parcela = lido.Parcelas.Single();
            parcela.IdCobrador.Should().BeNull();
            parcela.IdBanco.Should().BeNull();
            parcela.AVista.Should().BeNull();
            parcela.ValorCancelado.Should().BeNull();
            var item = lido.ItensFinanceiros.Single();
            item.Dias.Should().BeNull();
            item.AplicarComissao.Should().BeNull();
        }
    }

    [Fact]
    public async Task DoctoCancelado_DevePersistirComParcelasCanceladas()
    {
        var banco = Guid.NewGuid().ToString();
        await using (var ctx = NovoContexto(banco))
        {
            var documento = NovoDocumento(1, 10);
            documento.AdicionarParcela(NovaParcela(1, 10, 1, 1));
            ctx.Documentos.Add(documento);

            var cancelado = new DoctoCancelado
            {
                IdDoctoCancelado = 1, IdFilial = 10, IdDocumento = 1, IdUsuario = 7, DataMovto = Emissao,
                Motivo = "Cancelado a pedido do cliente", DataInclusao = Emissao, HoraInclusao = Emissao.AddHours(10),
                IdOrigem = 1, IdProcessoOrigem = ProcessoOrigem.Documento,
            };
            cancelado.AdicionarParcela(new DoctoCanceladoParcela { IdDoctoCanceladoParcela = 1, IdFilial = 10, IdDoctoCancelado = 1, IdDocumentoParcela = 1, ValorPendente = 150.12345678m });
            ctx.DoctosCancelados.Add(cancelado);
            await ctx.SaveChangesAsync();
        }

        await using (var ctx = NovoContexto(banco))
        {
            var lido = await ctx.DoctosCancelados.Include(c => c.Parcelas).SingleAsync();

            lido.Motivo.Should().Be("Cancelado a pedido do cliente");
            lido.Parcelas.Should().ContainSingle().Which.ValorPendente.Should().Be(150.12345678m);
        }
    }

    [Fact]
    public async Task Parcela_MesmoIdEmFiliaisDiferentes_DeveCoexistir()
    {
        await using var ctx = NovoContexto(Guid.NewGuid().ToString());
        var a = NovoDocumento(1, 10);
        a.AdicionarParcela(NovaParcela(1, 10, 1, 1));
        var b = NovoDocumento(1, 20);
        b.AdicionarParcela(NovaParcela(1, 20, 1, 1));
        ctx.Documentos.AddRange(a, b);
        await ctx.SaveChangesAsync();

        (await ctx.DocumentoParcelas.CountAsync()).Should().Be(2);
    }

    [Fact]
    public void Tributo_PkDuplicada_DeveSerRejeitada()
    {
        // Q9: quem impede tributo repetido é a PK (DÚVIDA-E4-2 — validação antes de gravar no E4-T07).
        using var ctx = NovoContexto(Guid.NewGuid().ToString());
        ctx.DocumentoTributos.Add(new DocumentoTributo { IdDocumento = 1, IdFilial = 10, IdTributo = 3 });

        var acao = () => ctx.DocumentoTributos.Add(new DocumentoTributo { IdDocumento = 1, IdFilial = 10, IdTributo = 3 });

        acao.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void DoctoItemFinanceiro_DeveTerIndiceUnicoPorFilialDocumentoItem()
    {
        using var ctx = NovoContexto(Guid.NewGuid().ToString());
        var tipo = ctx.Model.FindEntityType(typeof(DoctoItemFinanceiro))!;

        var indice = tipo.GetIndexes().Single(i => i.GetDatabaseName() == "IDX_FINDOCTOITEMFINANCEIRO01");

        indice.IsUnique.Should().BeTrue();
        indice.Properties.Select(p => p.GetColumnName()).Should().Equal("IDGLOFILIAL", "IDFINDOCUMENTO", "IDFINITEMFINANCEIRO");
    }

    [Theory]
    [InlineData(typeof(Documento), nameof(Documento.IdPortador))]
    [InlineData(typeof(Documento), nameof(Documento.IdFormaCobranca))]
    [InlineData(typeof(DocumentoParcela), nameof(DocumentoParcela.IdFormaPagamento))]
    [InlineData(typeof(DocumentoParcela), nameof(DocumentoParcela.ParcelaLiquidada))]
    [InlineData(typeof(DocumentoParcela), nameof(DocumentoParcela.DataVencimentoDefinida))]
    [InlineData(typeof(DocumentoParcela), nameof(DocumentoParcela.PercentualDivisao))]
    [InlineData(typeof(DocumentoParcela), nameof(DocumentoParcela.PercentualDivisaoNovo))]
    [InlineData(typeof(DoctoItemFinanceiro), nameof(DoctoItemFinanceiro.IdCalculo))]
    [InlineData(typeof(DoctoItemFinanceiro), nameof(DoctoItemFinanceiro.IdIndiceEconomico))]
    public void PropriedadeDaBaseSemColuna_NaoDeveSerMapeada(Type entidade, string propriedade)
    {
        using var ctx = NovoContexto(Guid.NewGuid().ToString());

        ctx.Model.FindEntityType(entidade)!.FindProperty(propriedade).Should().BeNull(
            $"{entidade.Name}.{propriedade} é dado em memória, sem coluna na tabela");
    }
}
