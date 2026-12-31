using FluentAssertions;
using Versatus.Framework.Validation;

namespace Versatus.GestaoFinanceira.Tests.E4;

// AcessoGlobalFactory.ValidarDataBloqueio (1372-1412) — base de VAL-E4-01/28/29.
public class DataBloqueioTests
{
    private static readonly DateTime Hoje = new(2026, 12, 23);

    [Fact]
    public void DataAntesDoLimite_Recusa_ComADataDeBloqueio()
        => DataBloqueio.Validar("emissão", new DateTime(2026, 12, 12), Hoje, 10)
            .Should().Be("A data emissão informada '12/12/2026' deve ser superior a data configurada para bloqueio (13/12/2026).");

    [Fact]
    public void DataNoLimite_Passa()
        => DataBloqueio.Validar("vencimento", new DateTime(2026, 12, 13), Hoje, 10).Should().BeNull();

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void ParametroAusenteOuNaoPositivo_Vale365Dias(int dias)
    {
        DataBloqueio.Validar("emissão", Hoje.AddDays(-365), Hoje, dias).Should().BeNull();
        DataBloqueio.Validar("emissão", Hoje.AddDays(-366), Hoje, dias).Should().NotBeNull();
    }

    [Fact]
    public void ParametroAcimaDe7300_Recusa()
        => DataBloqueio.Validar("cobrança", Hoje, Hoje, 7301)
            .Should().Be("O número de dias configurado para bloqueio, deve ser inferior a 7.300 dias.");

    [Fact]
    public void DataAntesDaMinima_Recusa_AntesDeOlharOParametro()
        => DataBloqueio.Validar("emissão", new DateTime(1800, 1, 1), Hoje, 7301)
            .Should().Be("A data emissão informada '01/01/1800' deve ser superior a data mínima (23/12/1812).");
}
