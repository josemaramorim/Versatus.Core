using FluentAssertions;
using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.GestaoFinanceira.Application.Ports;

namespace Versatus.GestaoFinanceira.Tests.E4;

// Cobre (E4-T07a1): OP-E4-01 (passo do histórico padrão) — HistoricoPadrao.GerarHistorico + Entidade.GetInfoEntidade.
public class HistoricoPadraoCalculoTests
{
    private static readonly EntidadeHistoricoInfo Juridica = new("Fantasia", true, false, "Razão Ltda");

    private static string Gerar(string texto, EntidadeHistoricoInfo? entidade = null)
    {
        var dados = new HistoricoPadraoCalculo.DadosHistoricoDocumento(42, entidade, "Duplicata", "N-1", new DateTime(2026, 12, 3), 1234567.5m);
        return HistoricoPadraoCalculo.GerarHistorico(texto, p => HistoricoPadraoCalculo.HistoricoValorDocumento(p, dados));
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("sem marcação", "sem marcação")]
    public void TextoSemMarcacao_FicaIgual(string? texto, string esperado)
        => HistoricoPadraoCalculo.GerarHistorico(texto, _ => "x").Should().Be(esperado);

    [Fact]
    public void ValorEData_FormatadosEmPtBr()
        => Gerar("{ValorTotal} em {DataEmissao}").Should().Be("1.234.567,50 em 03/12/2026");

    [Fact]
    public void PropriedadeDesconhecida_ViraNaoDefinido_EIgnoraCaixa()
        => Gerar("{numero}/{Xpto}").Should().Be("N-1/(n/d)");

    [Theory]
    [InlineData("{Entidade}", "42 - Fantasia")]
    [InlineData("{EntidadeRazao}", "42 - Razão Ltda")]
    [InlineData("{EntidadeNomeRazao}", "42 - Fantasia (Razão Ltda)")]
    public void Entidade_JuridicaPorTipoDeInformacao(string texto, string esperado)
        => Gerar(texto, Juridica).Should().Be(esperado);

    [Fact]
    public void Entidade_FisicaUsaSoONome_ERazaoIgualAoNomeNaoRepete()
    {
        Gerar("{EntidadeRazao}", new EntidadeHistoricoInfo("João", false, false, "Outra")).Should().Be("42 - João");
        Gerar("{EntidadeNomeRazao}", new EntidadeHistoricoInfo("Igual", true, false, "Igual")).Should().Be("42 - Igual");
    }

    [Fact]
    public void SemEntidade_FicaVazio()
        => Gerar("[{Entidade}]").Should().Be("[]");
}
