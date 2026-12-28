using System.Linq;
using Versatus.AcessoGlobal.Domain.Services;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// HP-B1 / HP-D2 — cada lista do catálogo conferida contra o HistoricoPropriedades() da classe do legado
/// (arquivo e linha no HistoricoPadraoCatalogo e na spec §6.1).
/// </summary>
public class HistoricoPadraoCatalogoTests
{
    [Theory]
    [InlineData(133, "Entidade,EntidadeRazao,EntidadeNomeRazao,TipoDocumento,Numero,DataEmissao,ValorTotal")]
    [InlineData(132, "DataLiquidacao,ValorLiquidar,Parcelas,ParcelasDe,Entidade,EntidadeRazao,EntidadeNomeRazao,Vencimento")]
    [InlineData(296, "DataEstorno,IdLiquidacao,Parcelas,ParcelasDe,Entidade,EntidadeRazao,EntidadeNomeRazao,Vencimento,ValorLiquidar")]
    [InlineData(196, "DataMovimento,Documento,Entidade,EntidadeRazao,EntidadeNomeRazao,CaixaBanco")]
    [InlineData(500, "ContaBancaria,Cheque,DataEmissao,DataVencimento,Nominal,DataMovimento,Entidade,EntidadeRazao,EntidadeNomeRazao")]
    [InlineData(135, "Banco,Agencia,Conta,Cheque,DataEmissao,DataVencimento,Titular,DataMovimento")]
    [InlineData(130, "Entidade,EntidadeRazao,EntidadeNomeRazao,DataEmissao,NumeroDocumento,IdDocumentoVenda")]
    [InlineData(131, "Entidade,EntidadeRazao,EntidadeNomeRazao,DataEmissao,DataEntrada,NumeroDocumento,IdDocumentoCompra")]
    [InlineData(469, "IdDistribuicao,IdDevolucao,DataDevolucao")]
    [InlineData(335, "Datamovimento,Numerodocumento,Tipomovimento")]
    [InlineData(583, "Folha,Competencia")]
    [InlineData(1491, "TomadorIdNome,TomadorIdRazao,TomadorIdNomeRazao,DataEmissao,NumeroDocumento,IdCTeDocumento")]
    [InlineData(1776, "IdCTeDocumento,IdCTeCancelamento,DataCancelamento")]
    [InlineData(1850, "TomadorNome,TomadorRazao,TomadorNomeRazao,DataEmissao,NumeroDocumento,IdNFSeDocumento")]
    [InlineData(878, "Entidade,EntidadeRazao,EntidadeNomeRazao,TipoDocumento,Numero,DataEmissao,ValorTotal")]
    [InlineData(1438, "Entidade,EntidadeRazao,EntidadeNomeRazao,TipoDocumento,Numero,DataEmissao,ValorTotal")]
    public void CadaProcesso_TemExatamenteOsCamposDaClasseDoLegado(int idProcesso, string campos)
    {
        Assert.Equal(campos.Split(','), HistoricoPadraoCatalogo.CamposDo(idProcesso));
    }

    [Fact]
    public void Catalogo_TemSoOs16ProcessosDoLegado()
    {
        Assert.Equal(new[] { 130, 131, 132, 133, 135, 196, 296, 335, 469, 500, 583, 878, 1438, 1491, 1776, 1850 },
            HistoricoPadraoCatalogo.Processos);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(294)] // Reversão herda HistoricoProcesso() = Liquidação (OperacaoDocumentoBase.cs:1092)
    [InlineData(723)]
    [InlineData(null)]
    public void ProcessoSemClasseDeHistorico_NaoTemCampos(int? idProcesso)
    {
        Assert.Empty(HistoricoPadraoCatalogo.CamposDo(idProcesso));
    }

    [Fact]
    public void PrimeiraMarcacaoInvalida_ChaveVaziaNaoEMarcacao()
    {
        // regraHistoricoPattern "{([^}]+)}" exige ao menos um caractere entre as chaves
        Assert.Null(HistoricoPadraoCatalogo.PrimeiraMarcacaoInvalida(0, "Texto com {} vazio"));
    }
}
