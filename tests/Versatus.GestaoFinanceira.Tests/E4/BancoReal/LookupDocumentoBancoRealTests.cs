using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Versatus.GestaoFinanceira.Infrastructure;
using Versatus.GestaoFinanceira.Infrastructure.Repositories;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E4.BancoReal;

// Cobre (E4-T09a0): o SQL das listas da tela do documento contra o banco de dev (só leitura).
// Os ids esperados são cadastros reais do banco de dev, conferidos antes de escrever o teste.
[Trait("Categoria", "BancoReal")]
public sealed class LookupDocumentoBancoRealTests : IDisposable
{
    private const int Filial = 1;

    private readonly GestaoFinanceiraReadDbContext _leitura;
    private readonly LookupFinanceiroConsulta _consulta;

    public LookupDocumentoBancoRealTests()
    {
        var conexao = Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION");
        if (string.IsNullOrWhiteSpace(conexao))
            throw new InvalidOperationException("Defina VERSATUS_SQL_CONNECTION para rodar os testes BancoReal.");
        _leitura = new GestaoFinanceiraReadDbContext(new DbContextOptionsBuilder<GestaoFinanceiraReadDbContext>()
            .UseSqlServer(conexao).UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking).Options);
        _consulta = new LookupFinanceiroConsulta(_leitura);
    }

    public void Dispose() => _leitura.Dispose();

    [Fact]
    public async Task Operacoes_SoDoTipo()
    {
        var receber = await _consulta.ListarOperacoesAsync((int)OperacaoTipo.Receber, null);
        var pagar = await _consulta.ListarOperacoesAsync((int)OperacaoTipo.Pagar, null);

        receber.Select(o => o.Id).Should().Contain([9, 28, 41]);
        pagar.Select(o => o.Id).Should().NotContain([9, 28, 41]);
    }

    [Fact]
    public async Task Operacoes_FiltroPorTextoEPorId()
    {
        (await _consulta.ListarOperacoesAsync((int)OperacaoTipo.Receber, "9")).Should().Contain(o => o.Id == 9);
        (await _consulta.ListarOperacoesAsync((int)OperacaoTipo.Receber, "Provisão"))
            .Should().NotBeEmpty().And.OnlyContain(o => o.Descricao.Contains("Provisão"));
    }

    [Fact]
    public async Task TiposDocumento_SoDasDisponibilidades()
    {
        var receber = await _consulta.ListarTiposDocumentoAsync(
            [(int)DisponibilidadeTipoDocumento.Ambos, (int)DisponibilidadeTipoDocumento.Receber], null);
        var soPagar = await _consulta.ListarTiposDocumentoAsync([(int)DisponibilidadeTipoDocumento.Pagar], null);

        receber.Select(t => t.Id).Should().Contain([2, 3, 4]);
        soPagar.Select(t => t.Id).Should().NotContain([2, 3, 4]);
    }

    [Fact]
    public async Task DemaisListas_Respondem()
    {
        (await _consulta.ListarPortadoresAsync(Filial, null)).Should().Contain(p => p.Id == 1);
        (await _consulta.ListarPortadoresAsync(999_999, null)).Should().BeEmpty();
        (await _consulta.ListarIndicesEconomicosAsync(null)).Should().Contain(i => i.Id == 1);
        (await _consulta.ListarItensFinanceirosAsync(null)).Select(i => i.Id).Should().Contain([1, 2]);
        (await _consulta.ListarTributosAsync(null)).Should().NotBeNull();
        (await _consulta.ListarComissionadosAsync(Filial, null)).Should().NotBeNull();
        (await _consulta.ListarBandeirasCartaoAsync(null)).Should().NotBeNull();
    }

    [Fact]
    public async Task NomesDaGrade_SoOsIdsPedidos()
    {
        var entidades = await _consulta.ObterNomesEntidadesAsync([2, 999_999]);
        var operacoes = await _consulta.ObterDescricoesOperacoesAsync([9, 999_999]);

        entidades.Should().ContainSingle().Which.Id.Should().Be(2);
        entidades[0].Descricao.Should().NotBeNullOrWhiteSpace();
        operacoes.Should().ContainSingle().Which.Id.Should().Be(9);
        operacoes[0].Descricao.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task SiglasDosTiposDeDocumento_SoOsIdsPedidos()
    {
        var siglas = await _consulta.ObterSiglasTiposDocumentoAsync([9, 999_999]);

        siglas.Should().ContainSingle().Which.Id.Should().Be(9);
    }
}
