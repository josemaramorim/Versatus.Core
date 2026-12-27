using FluentAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Versatus.GestaoFinanceira.Infrastructure;
using Versatus.GestaoFinanceira.Infrastructure.Repositories;

namespace Versatus.GestaoFinanceira.Tests.E5.BancoReal;

// Cobre (E5-T04d1): a consulta de conta vinculada (VAL-E5-77) no SQL Server real, comparada com a coluna
// POSSUICONTAVINCULADA da VWLCAIXABANCOUSUARIO, que é a fonte do legado. Só leitura. O CI pula esta classe.
[Trait("Categoria", "BancoReal")]
public sealed class TransferenciaContasBancoRealTests : IAsyncLifetime
{
    private SqlConnection _conexao = null!;
    private GestaoFinanceiraDbContext _context = null!;
    private GestaoFinanceiraReadDbContext _read = null!;

    public async Task InitializeAsync()
    {
        var conexao = Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION");
        if (string.IsNullOrWhiteSpace(conexao))
            throw new InvalidOperationException("Defina VERSATUS_SQL_CONNECTION para rodar os testes BancoReal.");

        _conexao = new SqlConnection(conexao);
        await _conexao.OpenAsync();
        _context = new GestaoFinanceiraDbContext(new DbContextOptionsBuilder<GestaoFinanceiraDbContext>().UseSqlServer(_conexao).Options);
        _read = new GestaoFinanceiraReadDbContext(new DbContextOptionsBuilder<GestaoFinanceiraReadDbContext>().UseSqlServer(_conexao).Options);
    }

    public async Task DisposeAsync()
    {
        await _read.DisposeAsync();
        await _context.DisposeAsync();
        await _conexao.DisposeAsync();
    }

    private sealed record LinhaView(int IdCaixaBanco, int IdFilial, int PossuiContaVinculada);

    [Fact]
    public async Task Possui_conta_vinculada_igual_a_view_do_legado()
    {
        var linhas = await _read.Database.SqlQuery<LinhaView>($"""
            SELECT IDFINCAIXABANCO AS IdCaixaBanco, IDGLOFILIAL AS IdFilial, POSSUICONTAVINCULADA AS PossuiContaVinculada
            FROM VWLCAIXABANCOUSUARIO
            """).ToListAsync();
        linhas.Should().NotBeEmpty();

        var repositorio = new ContaBancariaRepository(_context, _read);
        foreach (var l in linhas)
            (await repositorio.PossuiContaVinculadaAsync(l.IdCaixaBanco, l.IdFilial)).Should().Be(l.PossuiContaVinculada == 1, $"conta {l.IdCaixaBanco}");
    }
}
