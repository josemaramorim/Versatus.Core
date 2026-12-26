using FluentAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.Framework.Context;
using Versatus.GestaoFinanceira.Infrastructure;
using Versatus.GestaoFinanceira.Infrastructure.Repositories;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E5.BancoReal;

// Cobre (E5-T04b1): o SQL do adapter MovimentoCadastroConsulta contra as tabelas reais do MOD-02 (GLOOPERACAO,
// GLOOPERACAOCAIXA, GLOOPERACAOBANCO, GLOOPERACAOFILIAL, GLOHISTORICOPADRAO, GLOENTIDADE, GLOFORMAPAGAMENTO).
// Só leitura. O CI pula esta classe.
[Trait("Categoria", "BancoReal")]
public sealed class MovimentoCadastroConsultaBancoRealTests : IAsyncLifetime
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

    private sealed record OperacaoLinha(int IdOperacao, int IdTipo);

    private async Task<MovimentoCadastroConsulta> ConsultaAsync()
    {
        var filial = (await _ctx.Database.SqlQuery<int>($"SELECT TOP 1 IDGLOFILIAL AS Value FROM GLOFILIAL ORDER BY IDGLOFILIAL").ToListAsync()).Single();
        var contexto = new Mock<IContextoExecucao>();
        contexto.SetupGet(x => x.IdFilial).Returns(filial);
        return new MovimentoCadastroConsulta(_ctx, contexto.Object);
    }

    [Fact]
    public async Task Operacoes_de_caixa_e_banco_sao_lidas_com_o_tipo()
    {
        var consulta = await ConsultaAsync();
        var operacoes = await _ctx.Database.SqlQuery<OperacaoLinha>($"""
            SELECT IDGLOOPERACAO AS IdOperacao, IDGLOTIPOOPERACAO AS IdTipo FROM GLOOPERACAO
            WHERE IDGLOTIPOOPERACAO IN ({(int)OperacaoTipo.Caixa}, {(int)OperacaoTipo.Banco})
            """).ToListAsync();

        operacoes.Should().NotBeEmpty();
        foreach (var o in operacoes)
        {
            var info = await consulta.ObterOperacaoAsync(o.IdOperacao);
            info.Should().NotBeNull();
            info!.IdTipoOperacao.Should().Be(o.IdTipo);
            if (o.IdTipo == (int)OperacaoTipo.Caixa)
                (info.Cheque || info.ContaInvestimento || info.LancaConciliado).Should().BeFalse();
        }
    }

    [Fact]
    public async Task Operacao_inexistente_volta_nula()
        => (await (await ConsultaAsync()).ObterOperacaoAsync(-1)).Should().BeNull();

    [Fact]
    public async Task Papeis_da_entidade_sao_lidos()
    {
        var consulta = await ConsultaAsync();
        var entidade = (await _ctx.Database.SqlQuery<int>($"SELECT TOP 1 IDGLOENTIDADE AS Value FROM GLOENTIDADE ORDER BY IDGLOENTIDADE").ToListAsync()).Single();

        (await consulta.ListarTiposDaEntidadeAsync(-1)).Should().BeEmpty();
        await consulta.ListarTiposDaEntidadeAsync(entidade); // não falha: as 15 colunas de papel existem
    }

    [Fact]
    public async Task Forma_de_pagamento_dinheiro_e_consultada()
        => await (await ConsultaAsync()).ExisteFormaPagamentoDoTipoAsync(FormaPagtoTipo.Dinheiro);
}
