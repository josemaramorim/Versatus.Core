using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Location;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.Framework.Validation;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// docs/spec_entidade_dados_gerais.md (RV-39b): tipo específico da Entidade — OP-TE-01/02, VAL-TE-01..03 e os
/// parâmetros PAR-48/49 (padrão) e PAR-52/53/54 (obrigatoriedade), um teste por valor (Regra 21).
/// </summary>
public class EntidadeTipoEspecificoTests
{
    private static TipoEspecificoEntidade Tipo(EntidadeTipoPessoa fj, bool autoMarcar = false) =>
        new() { IdTipoEspecificoEntidade = 5, Descricao = "T", FisicaJuridica = fj, AutoMarcarEntidadeFisicaJuridica = autoMarcar };

    // ---- PAR-48 / PAR-49: padrão do tipo específico (OP-TE-01, VAL-TE-01)

    [Theory]
    [InlineData(EntidadeTipoPessoa.Fisica, "TipoEspecificoEntidadeFisica")]
    [InlineData(EntidadeTipoPessoa.Juridica, "TipoEspecificoEntidadeJuridica")]
    public void Par48e49_ParametroDoTipoDePessoa(EntidadeTipoPessoa tipo, string chave) =>
        Assert.Equal(chave, EntidadeTipoEspecifico.ParametroPadrao(tipo));

    [Theory]
    [InlineData("5", 5)]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("0", null)]
    [InlineData("abc", null)]
    public void Par48e49_ValorLidoComoNumero(string? valor, int? esperado) =>
        Assert.Equal(esperado, EntidadeTipoEspecifico.LerPadrao(valor));

    [Theory]
    [InlineData(EntidadeTipoPessoa.Fisica)]
    [InlineData(EntidadeTipoPessoa.Juridica)]
    public void Par48e49_TipoDoMesmoTipoDePessoa_ViraOPadrao(EntidadeTipoPessoa tipo)
    {
        var erros = new List<ValidationError>();
        Assert.Equal(5, EntidadeTipoEspecifico.Padrao(5, Tipo(tipo), tipo, erros));
        Assert.Empty(erros);
    }

    [Fact]
    public void Par48e49_TipoDeOutroTipoDePessoa_Recusa()
    {
        var erros = new List<ValidationError>();
        Assert.Null(EntidadeTipoEspecifico.Padrao(5, Tipo(EntidadeTipoPessoa.Juridica), EntidadeTipoPessoa.Fisica, erros));
        Assert.Equal("Para o parâmetro 'Tipo específico entidade padrão p/ pessoa 'Fisica', deve ser informado o tipo específico da entidade do tipo 'Fisica'.",
            Assert.Single(erros).Mensagem);
    }

    [Fact]
    public void Par48e49_SemValorOuTipoInexistente_SemPadrao()
    {
        var erros = new List<ValidationError>();
        Assert.Null(EntidadeTipoEspecifico.Padrao(null, null, EntidadeTipoPessoa.Fisica, erros));
        Assert.Null(EntidadeTipoEspecifico.Padrao(5, null, EntidadeTipoPessoa.Fisica, erros));
        Assert.Empty(erros);
    }

    // ---- VAL-TE-02

    [Fact]
    public void VAL_TE_02_TipoDeOutroTipoDePessoa_Recusa()
    {
        var erros = new List<ValidationError>();
        EntidadeTipoEspecifico.ValidarTipo(5, Tipo(EntidadeTipoPessoa.Fisica), EntidadeTipoPessoa.Juridica, erros);
        Assert.Equal("Deve ser informado tipo específico da entidade do tipo 'Juridica'.", Assert.Single(erros).Mensagem);
    }

    [Fact]
    public void VAL_TE_02_TipoCertoOuVazio_Passa_E_TipoInexistente_Recusa()
    {
        var erros = new List<ValidationError>();
        EntidadeTipoEspecifico.ValidarTipo(5, Tipo(EntidadeTipoPessoa.Juridica), EntidadeTipoPessoa.Juridica, erros);
        EntidadeTipoEspecifico.ValidarTipo(null, null, EntidadeTipoPessoa.Juridica, erros);
        Assert.Empty(erros);
        EntidadeTipoEspecifico.ValidarTipo(77, null, EntidadeTipoPessoa.Juridica, erros);
        Assert.Equal("Código de tipo específico inválido: 77.", Assert.Single(erros).Mensagem);
    }

    // ---- OP-TE-02

    [Fact]
    public void OP_TE_02_SoTipoDeFisicaComAutoMarcar_MarcaACaracteristica()
    {
        Assert.True(EntidadeTipoEspecifico.MarcaCaracteristica(Tipo(EntidadeTipoPessoa.Fisica, true), EntidadeTipoPessoa.Fisica));
        Assert.False(EntidadeTipoEspecifico.MarcaCaracteristica(Tipo(EntidadeTipoPessoa.Fisica), EntidadeTipoPessoa.Fisica));
        Assert.False(EntidadeTipoEspecifico.MarcaCaracteristica(Tipo(EntidadeTipoPessoa.Juridica, true), EntidadeTipoPessoa.Juridica));
        Assert.False(EntidadeTipoEspecifico.MarcaCaracteristica(null, EntidadeTipoPessoa.Fisica));
    }

    // ---- PAR-52 / PAR-53 / PAR-54: obrigatoriedade (VAL-TE-03)

    private static (List<ValidationError> Erros, string? Aviso) Obrig(string? p52, bool cliente = false, string? p53 = null,
        bool fornecedor = false, string? p54 = null, int? id = null)
    {
        var erros = new List<ValidationError>();
        var aviso = EntidadeTipoEspecifico.ValidarObrigatoriedade(id, p52, cliente, p53, fornecedor, p54, erros);
        return (erros, aviso);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("NaoValidar")]
    [InlineData("1161")]
    public void Par52_SemValorNaoValidarOuNumero_Passa(string? valor)
    {
        var (erros, aviso) = Obrig(valor);
        Assert.Empty(erros);
        Assert.Null(aviso);
    }

    [Fact]
    public void Par52_Avisar_GravaComAviso()
    {
        var (erros, aviso) = Obrig("Avisar");
        Assert.Empty(erros);
        Assert.Equal("É recomendado preencher o tipo específico da entidade.", aviso);
    }

    [Fact]
    public void Par52_BloquearSalvar_Recusa() =>
        Assert.Equal("Deve ser informado o tipo específico da entidade.", Assert.Single(Obrig("BloquearSalvar").Erros).Mensagem);

    [Fact]
    public void Par52_ComTipoEspecifico_NaoConfere() =>
        Assert.Empty(Obrig("BloquearSalvar", id: 5).Erros);

    [Theory]
    [InlineData("BloquearSalvar", true, false)]
    [InlineData("Avisar", false, true)]
    [InlineData("NaoValidar", false, false)]
    [InlineData(null, false, false)]
    public void Par53_ClienteAtivo_ValeOParametroDoCliente(string? p53, bool recusa, bool avisa)
    {
        var (erros, aviso) = Obrig("Avisar", cliente: true, p53: p53);
        Assert.Equal(recusa, erros.Count == 1);
        Assert.Equal(avisa, aviso is not null);
    }

    [Fact]
    public void Par53_SemClienteAtivo_NaoValeEPar52Bloquear_Prevalece()
    {
        Assert.Empty(Obrig(null, cliente: false, p53: "BloquearSalvar").Erros);
        Assert.Single(Obrig("BloquearSalvar", cliente: true, p53: "NaoValidar").Erros);
    }

    [Theory]
    [InlineData("BloquearSalvar", true, false)]
    [InlineData("Avisar", false, true)]
    [InlineData("NaoValidar", false, false)]
    [InlineData(null, false, false)]
    public void Par54_FornecedorAtivo_ValeOParametroDoFornecedor(string? p54, bool recusa, bool avisa)
    {
        var (erros, aviso) = Obrig(null, fornecedor: true, p54: p54);
        Assert.Equal(recusa, erros.Count == 1);
        Assert.Equal(avisa, aviso is not null);
    }

    [Fact]
    public void Par54_ClienteJaRecusou_FornecedorNaoConfere() =>
        Assert.Single(Obrig(null, cliente: true, p53: "BloquearSalvar", fornecedor: true, p54: "NaoValidar").Erros);
}
