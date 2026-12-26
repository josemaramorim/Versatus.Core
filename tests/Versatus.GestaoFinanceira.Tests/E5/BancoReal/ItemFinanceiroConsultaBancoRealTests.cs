using FluentAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.GestaoFinanceira.Infrastructure;
using Versatus.GestaoFinanceira.Infrastructure.Repositories;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E5.BancoReal;

// Cobre (E5-T04a): o SQL do adapter ItemFinanceiroConsulta contra as tabelas reais (FINCLASSE, as 7 tabelas com FK
// para FINITEMFINANCEIRO, GLOTIPOENUMERADO). Só leitura. O CI pula esta classe.
[Trait("Categoria", "BancoReal")]
public sealed class ItemFinanceiroConsultaBancoRealTests : IAsyncLifetime
{
    private SqlConnection _conexao = null!;
    private GestaoFinanceiraReadDbContext _ctx = null!;

    public async Task InitializeAsync()
    {
        var conexao = Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION");
        if (string.IsNullOrWhiteSpace(conexao))
            throw new InvalidOperationException("Defina VERSATUS_SQL_CONNECTION para rodar os testes BancoReal.");

        _conexao = new SqlConnection(conexao);
        await _conexao.OpenAsync();
        _ctx = new GestaoFinanceiraReadDbContext(new DbContextOptionsBuilder<GestaoFinanceiraReadDbContext>().UseSqlServer(_conexao).Options);
    }

    public async Task DisposeAsync()
    {
        await _ctx.DisposeAsync();
        await _conexao.DisposeAsync();
    }

    private sealed record ClasseLinha(int IdClasse, int IdFilial, int IdTipo);

    [Fact]
    public async Task TipoDaClasse_VemDaFilialPedida()
    {
        var classe = (await _ctx.Database.SqlQuery<ClasseLinha>($"""
            SELECT TOP 1 IDFINCLASSE AS IdClasse, IDGLOFILIAL AS IdFilial, IDTIPO AS IdTipo FROM FINCLASSE
            WHERE IDTIPO = {ItemFinanceiroService.IdSintetico} ORDER BY IDFINCLASSE
            """).ToListAsync()).Single();
        var consulta = new ItemFinanceiroConsulta(_ctx);

        (await consulta.ObterTipoClasseAsync(classe.IdClasse, classe.IdFilial)).Should().Be(ItemFinanceiroService.IdSintetico);
        (await consulta.ObterTipoClasseAsync(classe.IdClasse, -1)).Should().BeNull();
    }

    [Fact]
    public async Task ItemEmUso_ConsultaAsTabelasReais()
    {
        var consulta = new ItemFinanceiroConsulta(_ctx);
        var ids = await _ctx.ItensFinanceiros.AsNoTracking().Select(i => i.IdItemFinanceiro).ToListAsync();

        (await consulta.ItemEmUsoAsync(-1)).Should().BeFalse();
        foreach (var id in ids)
            await consulta.ItemEmUsoAsync(id); // não falha: todas as tabelas e colunas existem
    }

    [Fact]
    public async Task RotuloDoEnumerado_VemDeGloTipoEnumerado()
    {
        var rotulo = await new ItemFinanceiroConsulta(_ctx).ObterRotuloEnumeradoAsync((int)CalculoItemFinanceiro.Somar);

        rotulo.Should().NotBeNullOrWhiteSpace();
    }
}
