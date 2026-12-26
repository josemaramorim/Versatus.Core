using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Versatus.GestaoFinanceira.Domain.ItensFinanceiros;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.GestaoFinanceira.Infrastructure;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E5;

/// <summary>
/// E5-T03 — DbSets do épico E5 + teste de mapeamento (InMemory). Cobre E5-T02: tabela e ordem física das
/// PKs compostas (analysis/E5-movimento.md §2, E5-item-rateio.md §2), materialização do movimento com
/// enums e anuláveis, do agregado ItemFinanceiro → Operações e do VALOR do item pela propriedade privada.
/// </summary>
public class MapeamentoE5Tests
{
    private static GestaoFinanceiraDbContext NovoContexto(string banco) =>
        new(new DbContextOptionsBuilder<GestaoFinanceiraDbContext>().UseInMemoryDatabase(banco).Options);

    private static readonly DateTime Data = new(2026, 12, 26);

    [Theory]
    [InlineData("MovimentosFinanceiros", typeof(MovimentoFinanceiro))]
    [InlineData("ItensFinanceiros", typeof(ItemFinanceiro))]
    [InlineData("ItemFinanceiroOperacoes", typeof(ItemFinanceiroOperacao))]
    public void DbContext_DeveExporDbSetDaEntidadeE5(string propriedade, Type entidade)
    {
        var prop = typeof(GestaoFinanceiraDbContext).GetProperty(propriedade);

        prop.Should().NotBeNull($"o DbSet {propriedade} deve estar registrado");
        prop!.PropertyType.Should().Be(typeof(DbSet<>).MakeGenericType(entidade));
    }

    [Fact]
    public void ContextoDeLeitura_HerdaOsDbSetsDoE5()
    {
        typeof(GestaoFinanceiraReadDbContext).GetProperty(nameof(GestaoFinanceiraDbContext.MovimentosFinanceiros)).Should().NotBeNull();
        typeof(GestaoFinanceiraReadDbContext).GetProperty(nameof(GestaoFinanceiraDbContext.ItensFinanceiros)).Should().NotBeNull();
    }

    [Theory]
    [InlineData(typeof(MovimentoFinanceiro), "FINMOVIMENTO", new[] { "IDFINMOVIMENTO", "IDGLOFILIAL" })]
    [InlineData(typeof(ItemFinanceiro), "FINITEMFINANCEIRO", new[] { "IDFINITEMFINANCEIRO" })]
    [InlineData(typeof(ItemFinanceiroOperacao), "FINITEMFINANCEIROOPERACAO", new[] { "IDGLOOPERACAO", "IDGLOFILIAL", "IDFINITEMFINANCEIRO" })]
    public void Mapeamento_DeveUsarTabelaEPkNaOrdemFisica(Type entidade, string tabela, string[] colunasPk)
    {
        using var ctx = NovoContexto(nameof(Mapeamento_DeveUsarTabelaEPkNaOrdemFisica));
        var tipo = ctx.Model.FindEntityType(entidade)!;

        tipo.GetTableName().Should().Be(tabela);
        tipo.FindPrimaryKey()!.Properties.Select(p => p.GetColumnName()).Should().Equal(colunasPk);
    }

    [Fact]
    public async Task Movimento_MesmoIdEmFiliaisDiferentes_SaoLinhasDistintas()
    {
        var banco = nameof(Movimento_MesmoIdEmFiliaisDiferentes_SaoLinhasDistintas);
        await using (var ctx = NovoContexto(banco))
        {
            ctx.MovimentosFinanceiros.Add(NovoMovimento(1, filial: 1));
            ctx.MovimentosFinanceiros.Add(NovoMovimento(1, filial: 2));
            await ctx.SaveChangesAsync();
        }

        await using var leitura = NovoContexto(banco);
        (await leitura.MovimentosFinanceiros.CountAsync(m => m.IdMovimentoFinanceiro == 1)).Should().Be(2);
    }

    [Fact]
    public async Task Movimento_MaterializaEnumsBoolsEAnulaveis()
    {
        var banco = nameof(Movimento_MaterializaEnumsBoolsEAnulaveis);
        await using (var ctx = NovoContexto(banco))
        {
            var mov = NovoMovimento(10, filial: 1);
            mov.Conciliado = true;
            mov.DataConciliacao = Data;
            mov.IdProcessoOrigem = ProcessoOrigem.CaixaBanco;
            mov.IdOrigem = 77;
            mov.IdNaturezaEntidade = NaturezaTipo.Credora;
            mov.LancaMovtoEntidade = true;
            ctx.MovimentosFinanceiros.Add(mov);
            await ctx.SaveChangesAsync();
        }

        await using var leitura = NovoContexto(banco);
        var lido = await leitura.MovimentosFinanceiros.AsNoTracking().SingleAsync(m => m.IdMovimentoFinanceiro == 10);

        lido.IdNatureza.Should().Be(NaturezaTipo.Devedora);
        lido.IdSituacao.Should().Be(SituacaoMovimento.Normal);
        lido.Valor.Should().Be(123.45678901m);
        lido.Conciliado.Should().BeTrue();
        lido.DataConciliacao.Should().Be(Data);
        lido.IdProcessoOrigem.Should().Be(ProcessoOrigem.CaixaBanco);
        lido.IdOrigem.Should().Be(77);
        lido.IdNaturezaEntidade.Should().Be(NaturezaTipo.Credora);
        lido.LancaMovtoEntidade.Should().BeTrue();
        lido.IdDominioPeriodo.Should().BeNull();
        lido.Historico.Should().Be("Suprimento");
    }

    [Fact]
    public async Task ItemFinanceiro_MaterializaOAgregadoComAsOperacoes()
    {
        var banco = nameof(ItemFinanceiro_MaterializaOAgregadoComAsOperacoes);
        await using (var ctx = NovoContexto(banco))
        {
            var item = NovoItem(5);
            item.AdicionarOperacao(new ItemFinanceiroOperacao { IdOperacao = 9, IdFilial = 1, IdItemFinanceiro = 5, IdClasse = 3 });
            item.AdicionarOperacao(new ItemFinanceiroOperacao { IdOperacao = 9, IdFilial = 2, IdItemFinanceiro = 5 });
            ctx.ItensFinanceiros.Add(item);
            await ctx.SaveChangesAsync();
        }

        await using var leitura = NovoContexto(banco);
        var lido = await leitura.ItensFinanceiros.AsNoTracking().Include(i => i.Operacoes).SingleAsync(i => i.IdItemFinanceiro == 5);

        lido.Descricao.Should().Be("Juros");
        lido.Valor.Should().Be(2.5m, "VALOR passa pela propriedade privada ValorColuna");
        lido.IdNatureza.Should().Be(NaturezaTipo.Credora);
        lido.IdCalculo.Should().Be(CalculoItemFinanceiro.PercentualSomar);
        lido.Ativo.Should().BeTrue();
        lido.Operacoes.Should().HaveCount(2);
        lido.Operacoes.Single(o => o.IdFilial == 1).IdClasse.Should().Be(3);
    }

    [Fact]
    public async Task ItemFinanceiro_RemoverOperacao_ApagaALinhaFilha()
    {
        var banco = nameof(ItemFinanceiro_RemoverOperacao_ApagaALinhaFilha);
        await using (var ctx = NovoContexto(banco))
        {
            var item = NovoItem(6);
            item.AdicionarOperacao(new ItemFinanceiroOperacao { IdOperacao = 9, IdFilial = 1, IdItemFinanceiro = 6 });
            ctx.ItensFinanceiros.Add(item);
            await ctx.SaveChangesAsync();
        }

        await using (var ctx = NovoContexto(banco))
        {
            var item = await ctx.ItensFinanceiros.Include(i => i.Operacoes).SingleAsync(i => i.IdItemFinanceiro == 6);
            item.RemoverOperacao(item.Operacoes[0]).Should().BeTrue();
            await ctx.SaveChangesAsync(); // filho órfão de FK obrigatória: o EF apaga a linha
        }

        await using var leitura = NovoContexto(banco);
        (await leitura.ItemFinanceiroOperacoes.CountAsync()).Should().Be(0);
    }

    private static MovimentoFinanceiro NovoMovimento(int id, int filial) => new()
    {
        IdMovimentoFinanceiro = id,
        IdFilial = filial,
        IdCaixaBanco = 1,
        IdOperacao = 4,
        DataMovimento = Data,
        Historico = "Suprimento",
        IdNatureza = NaturezaTipo.Devedora,
        Valor = 123.45678901m,
        DataInclusao = Data,
        HoraInclusao = Data.AddHours(9),
    };

    private static ItemFinanceiro NovoItem(int id) => new()
    {
        IdItemFinanceiro = id,
        Descricao = "Juros",
        IdNatureza = NaturezaTipo.Credora,
        IdCalculo = CalculoItemFinanceiro.PercentualSomar,
        Valor = 2.5m,
    };
}
