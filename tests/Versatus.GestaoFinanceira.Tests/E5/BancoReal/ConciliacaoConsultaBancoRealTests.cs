using FluentAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Infrastructure;
using Versatus.GestaoFinanceira.Infrastructure.Repositories;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E5.BancoReal;

// Cobre (E5-T04b2): as consultas da conciliação (OP-E5-42) traduzidas para o SQL Server real (FINMOVIMENTO), com todos
// os filtros ligados. Só leitura (ReadContext). O CI pula esta classe.
[Trait("Categoria", "BancoReal")]
public sealed class ConciliacaoConsultaBancoRealTests : IAsyncLifetime
{
    private SqlConnection _conexao = null!;
    private GestaoFinanceiraDbContext _write = null!;
    private GestaoFinanceiraReadDbContext _read = null!;

    public async Task InitializeAsync()
    {
        var conexao = Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION");
        if (string.IsNullOrWhiteSpace(conexao))
            throw new InvalidOperationException("Defina VERSATUS_SQL_CONNECTION para rodar os testes BancoReal.");

        _conexao = new SqlConnection(conexao);
        await _conexao.OpenAsync();
        _write = new GestaoFinanceiraDbContext(new DbContextOptionsBuilder<GestaoFinanceiraDbContext>().UseSqlServer(_conexao).Options);
        _read = new GestaoFinanceiraReadDbContext(new DbContextOptionsBuilder<GestaoFinanceiraReadDbContext>().UseSqlServer(_conexao).Options);
    }

    public async Task DisposeAsync()
    {
        await _read.DisposeAsync();
        await _write.DisposeAsync();
        await _conexao.DisposeAsync();
    }

    private MovimentoFinanceiroRepository Repositorio() => new(_write, _read);

    [Fact]
    public async Task Conciliados_na_data_executa_no_banco_real()
    {
        var lista = await Repositorio().ListarConciliadosAsync(1, 1, new DateTime(2026, 12, 20));

        lista.Should().OnlyContain(x => x.Conciliado && x.IdSituacao == SituacaoMovimento.Normal);
    }

    [Theory]
    [InlineData(OpcaoMovimentoConciliacao.ChequeEmitido)]
    [InlineData(OpcaoMovimentoConciliacao.LancamentoPendente)]
    [InlineData(OpcaoMovimentoConciliacao.Ambos)]
    public async Task A_conciliar_com_todos_os_filtros_executa_no_banco_real(OpcaoMovimentoConciliacao opcao)
    {
        var filtro = new FiltroMovimentoAConciliarDto(1, opcao, "NF1", new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 1m, 1000m,
            NaturezaTipo.Credora);

        var lista = await Repositorio().ListarAConciliarAsync(1, filtro);

        lista.Should().OnlyContain(x => !x.Conciliado && x.IdSituacao == SituacaoMovimento.Normal);
    }
}
