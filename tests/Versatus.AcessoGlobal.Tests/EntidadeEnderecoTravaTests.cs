using System.Reflection;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Entities;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// Códigos do tipo de endereço (Regra 19) e a trava que ainda vale para telefones, contatos e CNAEs (RV-38b/c).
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
    public void SalvarEntidadeDto_AindaNaoRecebeTelefonesContatosCnaes()
    {
        // Endereços entram no RV-38a1; telefones, contatos e CNAEs só no RV-38b/c.
        var nomes = typeof(SalvarEntidadeDto).GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.Name).ToList();
        Assert.Contains("Enderecos", nomes);
        foreach (var lista in new[] { "Telefones", "Contatos", "Cnaes" })
            Assert.DoesNotContain(lista, nomes);
    }
}
