using FluentAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.Framework.Context;
using Versatus.GestaoFinanceira.Infrastructure;
using Versatus.GestaoFinanceira.Infrastructure.Repositories;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E5.BancoReal;

// Cobre (E5-T04c1): as consultas do adapter das formas de pagamento (IFormaPagamentoCadastroConsulta) no SQL Server real,
// contra os cadastros do banco de dev (GLOFORMAPAGAMENTO, GLOFORMAPAGAMENTOFILIAL, GLOINSTITUICAOFINANCEIRAFILIAL,
// FINCONTABANCARIA, VWLCAIXABANCOUSUARIO, GLOENTIDADESALDO, GLOBANDEIRACARTAO, GLOBANCO) e, na E5-T04c2, as da regra de cartão
// (GLOREGRACARTAO, ...VIGENCIA, ...VIGENCIATAXA, ...VIGENCIATAXABANDEIRA) e da condição (GLOCONDICAOPAGAMENTO). Só leitura. O CI pula esta classe.
[Trait("Categoria", "BancoReal")]
public sealed class FormaPagamentoCadastroBancoRealTests : IAsyncLifetime
{
    private SqlConnection _conexao = null!;
    private GestaoFinanceiraReadDbContext _read = null!;
    private readonly Mock<IContextoExecucao> _contexto = new();

    public async Task InitializeAsync()
    {
        var conexao = Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION");
        if (string.IsNullOrWhiteSpace(conexao))
            throw new InvalidOperationException("Defina VERSATUS_SQL_CONNECTION para rodar os testes BancoReal.");

        _conexao = new SqlConnection(conexao);
        await _conexao.OpenAsync();
        _read = new GestaoFinanceiraReadDbContext(new DbContextOptionsBuilder<GestaoFinanceiraReadDbContext>().UseSqlServer(_conexao).Options);

        _contexto.SetupGet(x => x.IdEmpresa).Returns(1);
        _contexto.SetupGet(x => x.IdFilial).Returns(1);
        _contexto.SetupGet(x => x.IdUsuario).Returns(1);
    }

    public async Task DisposeAsync()
    {
        await _read.DisposeAsync();
        await _conexao.DisposeAsync();
    }

    private FormaPagamentoCadastroConsulta Consulta() => new(_read, _contexto.Object);

    [Fact]
    public async Task Forma_e_forma_do_tipo_leem_GLOFORMAPAGAMENTO()
    {
        var cartao = await Consulta().ObterFormaPagamentoAsync(3);
        cartao.Should().NotBeNull();
        cartao!.Tipo.Should().Be(FormaPagtoTipo.CartaoCredito);
        cartao.ReceberDadosFilial.Should().BeTrue();
        cartao.IdIndicadorParcelaCartaoCredito.Should().BeNull();

        (await Consulta().ObterFormaPagamentoDoTipoAsync(FormaPagtoTipo.Dinheiro))!.IdFormaPagamento.Should().Be(1);
        (await Consulta().ObterFormaPagamentoDoTipoAsync(FormaPagtoTipo.Deposito))!.IdFormaPagamento.Should().Be(6);
        (await Consulta().ObterFormaPagamentoAsync(-1)).Should().BeNull();
    }

    [Fact]
    public async Task Forma_na_filial_e_instituicao_na_filial()
    {
        var fpf = await Consulta().ObterFormaPagamentoFilialAsync(3);
        fpf.Should().Be(new Application.Ports.FormaPagamentoFilialInfo(1, 4, null, true));
        (await Consulta().ObterFormaPagamentoFilialAsync(1)).Should().BeNull();

        var iff = await Consulta().ObterInstituicaoFinanceiraFilialAsync(4);
        iff!.IdContaBancaria.Should().Be(2);
        (await Consulta().ObterInstituicaoFinanceiraFilialAsync(-1)).Should().BeNull();
    }

    [Fact]
    public async Task Caixas_vinculados_saldo_da_entidade_e_descricoes_executam()
    {
        (await Consulta().ListarCaixasBancoVinculadosUsuarioAsync((int)ContaTipo.Caixa)).Should().NotBeNull();
        (await Consulta().ObterSaldoAtualEntidadeAsync(1, 6, DateTime.Today)).Should().Be(0m);
        (await Consulta().ObterDescricaoBandeiraCartaoAsync(1)).Should().Be("VISA");
        (await Consulta().ObterDescricaoBancoAsync(1)).Should().Be("Banco do Brasil S.A.");
    }

    [Fact]
    public async Task Regra_de_cartao_vigencia_e_taxas_E5_T04c2()
    {
        (await Consulta().ObterRegraCartaoAsync(1)).Should().Be(new Application.Ports.RegraCartaoInfo(1, "Cartao Crédito", true));
        (await Consulta().ObterRegraCartaoAsync(-1)).Should().BeNull();

        var taxas = await Consulta().ListarTaxasVigentesRegraCartaoAsync(1, new DateTime(2026, 12, 20));
        taxas.Should().Equal(
            new Application.Ports.RegraCartaoTaxaInfo(1, 1, 271, 3m, false),
            new Application.Ports.RegraCartaoTaxaInfo(2, 2, 274, 3.5m, false));

        // Vigência começa em 2010-01-01: antes disso não há vigência.
        (await Consulta().ListarTaxasVigentesRegraCartaoAsync(1, new DateTime(2009, 12, 31))).Should().BeNull();
        (await Consulta().ObterTaxaBandeiraAsync(1, 1)).Should().BeNull();
    }

    [Fact]
    public async Task Condicao_de_pagamento_executa_E5_T04c2()
    {
        var id = await _read.Database.SqlQuery<int>($"SELECT TOP 1 IDGLOCONDICAOPAGAMENTO AS Value FROM GLOCONDICAOPAGAMENTO ORDER BY IDGLOCONDICAOPAGAMENTO").SingleAsync();

        var cp = await Consulta().ObterCondicaoPagamentoAsync(id);
        cp.Should().NotBeNull();
        cp!.IdCondicaoPagamento.Should().Be(id);
        cp.Descricao.Should().NotBeNullOrEmpty();
        (await Consulta().ObterCondicaoPagamentoAsync(-1)).Should().BeNull();
    }
}
