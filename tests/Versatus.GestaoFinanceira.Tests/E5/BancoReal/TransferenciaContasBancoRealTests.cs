using FluentAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.Framework.Context;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Infrastructure;
using Versatus.GestaoFinanceira.Infrastructure.Repositories;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E5.BancoReal;

// Cobre (E5-T04d1): a consulta de conta vinculada (VAL-E5-77) no SQL Server real, comparada com a coluna
// POSSUICONTAVINCULADA da VWLCAIXABANCOUSUARIO, que é a fonte do legado; e (E5-T04d2) o adapter dos valores padrão
// (TransferenciaCadastroConsulta) contra os cadastros do banco de dev. Só leitura. O CI pula esta classe.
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

    private TransferenciaCadastroConsulta Consulta()
    {
        var contexto = new Mock<IContextoExecucao>();
        contexto.SetupGet(x => x.IdFilial).Returns(1);
        contexto.SetupGet(x => x.IdUsuario).Returns(1);
        return new TransferenciaCadastroConsulta(_read, contexto.Object);
    }

    [Fact]
    public async Task Conta_da_view_E5_T04d2()
    {
        (await Consulta().ObterContaAsync(1)).Should().Be(new CaixaBancoTransferenciaInfo(1, ContaTipo.Caixa, TipoContaCaixa.Normal, null, false, null));
        (await Consulta().ObterContaAsync(2)).Should().Be(new CaixaBancoTransferenciaInfo(2, ContaTipo.Banco, null, TipoContaBancaria.ContaCorrente, false, null));
        (await Consulta().ObterContaAsync(-1)).Should().BeNull();
    }

    [Fact]
    public async Task Primeira_conta_pelos_filtros_E5_T04d2()
    {
        var c = Consulta();
        (await c.ObterPrimeiraContaAsync(new FiltroContaTransferencia(ContaTipo.Caixa, ContaCaixaTipo: TipoContaCaixa.Normal))).Should().Be(1);
        (await c.ObterPrimeiraContaAsync(new FiltroContaTransferencia(ContaTipo.Caixa, IdCaixaBanco: 3))).Should().Be(3);
        (await c.ObterPrimeiraContaAsync(new FiltroContaTransferencia(ContaTipo.Banco, ContaBancariaTipo: TipoContaBancaria.ContaCorrente))).Should().Be(2);
        (await c.ObterPrimeiraContaAsync(new FiltroContaTransferencia(ContaTipo.Caixa, ContaCaixaTipo: TipoContaCaixa.Cofre))).Should().BeNull();
        (await c.ObterPrimeiraContaAsync(new FiltroContaTransferencia(ContaTipo.Banco, ContaBancariaTipo: TipoContaBancaria.ContaCorrente,
            UsaCaixaVinculado: true, PossuiContaVinculada: false, IdContaBancariaVinculada: null))).Should().NotBe(0);
        (await c.ObterPrimeiraContaAsync(new FiltroContaTransferencia(ContaTipo.Banco, PossuiContaVinculada: true))).Should().BeNull();
        (await c.ObterPrimeiraContaAsync(new FiltroContaTransferencia(ContaTipo.Banco, IdContaBancariaVinculada: 2))).Should().BeNull();
    }

    [Fact]
    public async Task Operacao_com_as_derivadas_E5_T04d2()
    {
        (await Consulta().ObterOperacaoAsync(5)).Should().Be(new OperacaoTransferenciaInfo(5, (int)OperacaoTipo.Banco, null, null, null, null));
        (await Consulta().ObterOperacaoAsync(4)).Should().Be(new OperacaoTransferenciaInfo(4, (int)OperacaoTipo.Caixa, null, null, null, null));
        (await Consulta().ObterOperacaoAsync(-1)).Should().BeNull();
    }
}
