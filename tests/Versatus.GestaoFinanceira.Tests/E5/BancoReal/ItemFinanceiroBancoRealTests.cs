using FluentAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Versatus.GestaoFinanceira.Infrastructure;

namespace Versatus.GestaoFinanceira.Tests.E5.BancoReal;

// Cobre (E5-T02): FINITEMFINANCEIRO.VALOR nulo lido como 0 no banco real (ItemFinanceiro.ValorColuna). No banco de dev nenhum item tem VALOR nulo, então o
// teste anula o VALOR de um item dentro de UMA transação sempre desfeita no fim: nada fica gravado.
// Também lê os 3 mapeamentos do E5 contra as tabelas reais (FINMOVIMENTO está vazia no dev). O CI pula esta classe.
[Trait("Categoria", "BancoReal")]
public sealed class ItemFinanceiroBancoRealTests : IAsyncLifetime
{
    private SqlConnection _conexao = null!;
    private GestaoFinanceiraDbContext _ctx = null!;
    private IDbContextTransaction _externa = null!;

    public async Task InitializeAsync()
    {
        var conexao = Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION");
        if (string.IsNullOrWhiteSpace(conexao))
            throw new InvalidOperationException("Defina VERSATUS_SQL_CONNECTION para rodar os testes BancoReal.");

        _conexao = new SqlConnection(conexao);
        await _conexao.OpenAsync();
        _ctx = new GestaoFinanceiraDbContext(new DbContextOptionsBuilder<GestaoFinanceiraDbContext>().UseSqlServer(_conexao).Options);
        _externa = await _ctx.Database.BeginTransactionAsync();
    }

    public async Task DisposeAsync()
    {
        await _externa.RollbackAsync();
        await _externa.DisposeAsync();
        await _ctx.DisposeAsync();
        await _conexao.DisposeAsync();
    }

    [Fact]
    public async Task ItemFinanceiro_ComValorNulo_EhLidoComoZero()
    {
        var id = await _ctx.Set<Domain.ItensFinanceiros.ItemFinanceiro>().AsNoTracking()
            .OrderBy(i => i.IdItemFinanceiro).Select(i => i.IdItemFinanceiro).FirstAsync();
        await _ctx.Database.ExecuteSqlInterpolatedAsync($"UPDATE FINITEMFINANCEIRO SET VALOR = NULL WHERE IDFINITEMFINANCEIRO = {id}");

        var item = await _ctx.Set<Domain.ItensFinanceiros.ItemFinanceiro>().AsNoTracking()
            .Include(i => i.Operacoes).SingleAsync(i => i.IdItemFinanceiro == id);

        item.Valor.Should().Be(0m);
    }

    [Fact]
    public async Task MapeamentosDoE5_LeemAsTabelasReais()
    {
        var itens = await _ctx.Set<Domain.ItensFinanceiros.ItemFinanceiro>().AsNoTracking().Include(i => i.Operacoes).ToListAsync();
        var movimentos = await _ctx.Set<Domain.Movimentos.MovimentoFinanceiro>().AsNoTracking().Take(10).ToListAsync();

        itens.Should().NotBeEmpty();
        itens.SelectMany(i => i.Operacoes).Should().NotBeEmpty("o dev tem linhas em FINITEMFINANCEIROOPERACAO");
        movimentos.Should().NotBeNull();
    }
}
