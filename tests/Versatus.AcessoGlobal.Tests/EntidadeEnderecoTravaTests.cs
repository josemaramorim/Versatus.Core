using System.Reflection;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// Trava dos endereços da Entidade até o RV-38. Gravar a entidade não pode mexer nos endereços
/// gravados (antes eles eram apagados e reincluídos com cidade, logradouro e tipo errados), e o
/// tipo de endereço usa os códigos do legado (Regra 19).
/// </summary>
public class EntidadeEnderecoTravaTests
{
    [Theory]
    [InlineData(EnderecoTipo.ComercialResidencial, 10)]
    [InlineData(EnderecoTipo.Cobranca, 11)]
    [InlineData(EnderecoTipo.Entrega, 12)]
    [InlineData(EnderecoTipo.Correspondencia, 327)]
    public void TipoEndereco_UsaOsCodigosDoLegado(EnderecoTipo tipo, int codigo)
        => Assert.Equal(codigo, (int)tipo);

    [Fact]
    public void TipoEndereco_SoTemOsQuatroValoresDoLegado()
        => Assert.Equal(new[] { 10, 11, 12, 327 }, Enum.GetValues<EnderecoTipo>().Select(v => (int)v).OrderBy(v => v));

    [Fact]
    public void SalvarEntidadeDto_NaoRecebeListasFilhas()
    {
        var nomes = typeof(SalvarEntidadeDto).GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.Name).ToList();
        foreach (var lista in new[] { "Enderecos", "Telefones", "Contatos", "Cnaes" })
            Assert.DoesNotContain(lista, nomes);
    }

    [Fact]
    public void EntidadeService_NaoGravaEnderecos()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md"))) dir = dir.Parent;
        Assert.NotNull(dir);
        var fonte = File.ReadAllText(Path.Combine(dir!.FullName, "src", "Versatus.AcessoGlobal", "Domain", "Services", "EntidadeService.cs"));
        foreach (var escrita in new[] { "EntidadeEnderecos.Add", "EntidadeEnderecos.Remove", "EntidadeEnderecos.Update", "new EntidadeEndereco" })
            Assert.DoesNotContain(escrita, fonte);
    }
}
