using FluentAssertions;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;
using static Versatus.GestaoFinanceira.Tests.E4.CenarioE4;

namespace Versatus.GestaoFinanceira.Tests.E4;

/// <summary>
/// E4-T05a — DocumentoValidador. 1 [Fact] (ou mais) por VAL-E4-03, 10, 11, 12, 15, 17..23, 27, 30, 31
/// (matriz-rtv.md#E4-documento / #E4-parcela), mais a ligação das VAL-E4-28/29 com a função de data de
/// bloqueio (a porta é do E4-T05b).
/// </summary>
public class DocumentoValidadorTests
{
    private static string Mensagem(ValidationResult r) => r.Errors.Should().ContainSingle().Subject.Mensagem;

    private static DocumentoComissionado Comissionado(int id, decimal? percentual) => new() { IdDocumento = 1, IdFilial = Filial, IdComissionado = id, Percentual = percentual };

    // ---- VAL-E4-03 -----------------------------------------------------------------------

    [Fact]
    public void VAL_E4_03_OrigemDocumento_ComissionadosAcimaDe100_Falha()
    {
        var doc = Documento(1);
        doc.AdicionarComissionado(Comissionado(1, 60m));
        doc.AdicionarComissionado(Comissionado(2, 40.01m));

        Mensagem(DocumentoValidador.ValidarPercentualComissionados(doc))
            .Should().Be("Valor inválido.\r\nVerifique os percentuais informado para os comissionados.");
    }

    [Fact]
    public void VAL_E4_03_Exatamente100_OuOutraOrigem_Passa()
    {
        var doc = Documento(1);
        doc.AdicionarComissionado(Comissionado(1, 60m));
        doc.AdicionarComissionado(Comissionado(2, 40m));
        DocumentoValidador.ValidarPercentualComissionados(doc).IsValid.Should().BeTrue();

        var venda = Documento(2);
        venda.IdProcessoOrigem = ProcessoOrigem.Venda;
        venda.AdicionarComissionado(Comissionado(1, 150m));
        DocumentoValidador.ValidarPercentualComissionados(venda).IsValid.Should().BeTrue("só a origem Documento é validada");
    }

    // ---- VAL-E4-10..12 -------------------------------------------------------------------

    [Fact]
    public void VAL_E4_10_OrigemDiferenteDeDocumento_Falha()
    {
        var doc = Documento(1);
        doc.IdProcessoOrigem = ProcessoOrigem.Venda;

        Mensagem(DocumentoValidador.ValidarExclusao(doc, possuiMovimento: false, descricaoSituacao: "Aberto"))
            .Should().Be("Erro ao gerar documento financeiro:\r\nEste documento não pode ser excluído pelo(s) seguinte(s) motivo(s):\r\n" +
                         "A origem do documento financeiro está diferente de 'Documento'.\r\n");
    }

    [Fact]
    public void VAL_E4_10_SemValidarProcessoOrigem_OrigemNaoImporta()
    {
        var doc = Documento(1);
        doc.IdProcessoOrigem = ProcessoOrigem.Venda;

        DocumentoValidador.ValidarExclusao(doc, false, "Aberto", validarProcessoOrigem: false).IsValid.Should().BeTrue();
    }

    [Fact]
    public void VAL_E4_11_SituacaoNaoAberta_FalhaComRotuloDaSituacao()
    {
        var doc = Documento(1, situacao: SituacaoDocumento.LiquidadoParcial);

        Mensagem(DocumentoValidador.ValidarExclusao(doc, false, "Liquidado parcial"))
            .Should().EndWith("Somente é permitido documento 'Aberto' e a situação deste documento está 'Liquidado parcial'.\r\n");
    }

    [Fact]
    public void VAL_E4_12_AbertoComMovimento_Falha()
    {
        Mensagem(DocumentoValidador.ValidarExclusao(Documento(1), possuiMovimento: true, descricaoSituacao: "Aberto"))
            .Should().EndWith("Existem movimentos financeiros para este documento.");
    }

    [Fact]
    public void VAL_E4_10a12_AcumulaMotivos_ESemPrefixoQuandoOutroProcesso()
    {
        var doc = Documento(1, situacao: SituacaoDocumento.Liquidado);
        doc.IdProcessoOrigem = ProcessoOrigem.Venda;

        Mensagem(DocumentoValidador.ValidarExclusao(doc, possuiMovimento: true, "Liquidado", mensagemOutroProcesso: true))
            .Should().Be("Este documento não pode ser excluído pelo(s) seguinte(s) motivo(s):\r\n" +
                         "A origem do documento financeiro está diferente de 'Documento'.\r\n" +
                         "Somente é permitido documento 'Aberto' e a situação deste documento está 'Liquidado'.\r\n",
                "não aberto não testa movimento (Documento.cs:477)");
    }

    [Fact]
    public void VAL_E4_10a12_DocumentoAbertoSemMovimento_PodeExcluir()
        => DocumentoValidador.ValidarExclusao(Documento(1), false, "Aberto").IsValid.Should().BeTrue();

    // ---- VAL-E4-15 -----------------------------------------------------------------------

    [Fact]
    public void VAL_E4_15_TrocarTributoSalvo_Falha()
    {
        Mensagem(DocumentoValidador.ValidarTrocaTributo(3, 4, persistido: true))
            .Should().Be("Valor inválido.\r\nNÃO é permitido alterar tributo após ter sido salvo.");
        DocumentoValidador.ValidarTrocaTributo(3, 4, persistido: false).IsValid.Should().BeTrue("em inclusão pode trocar");
        DocumentoValidador.ValidarTrocaTributo(3, 3, persistido: true).IsValid.Should().BeTrue();
    }

    // ---- VAL-E4-17 / 20 / 23 -------------------------------------------------------------

    [Theory]
    [InlineData(-0.01)]
    [InlineData(100.01)]
    public void VAL_E4_17_PercentualTributoForaDaFaixa_Falha(double percentual)
        => Mensagem(DocumentoValidador.ValidarPercentualTributo((decimal)percentual))
            .Should().Be("Valor inválido.\r\nValor fora da faixa permitida.");

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void VAL_E4_20_TaxaCartaoForaDaFaixa_Falha(double taxa)
        => Mensagem(DocumentoValidador.ValidarTaxaCartao((decimal)taxa)).Should().Be(DocumentoValidador.MsgValorForaFaixa);

    [Theory]
    [InlineData(-1)]
    [InlineData(100.5)]
    public void VAL_E4_23_PercentualComissionadoForaDaFaixa_Falha(double percentual)
        => Mensagem(DocumentoValidador.ValidarPercentualComissionado((decimal)percentual)).Should().Be(DocumentoValidador.MsgValorForaFaixa);

    [Fact]
    public void VAL_E4_17_20_23_LimitesDaFaixa_Passam()
    {
        DocumentoValidador.ValidarPercentualTributo(0m).IsValid.Should().BeTrue();
        DocumentoValidador.ValidarTaxaCartao(100m).IsValid.Should().BeTrue();
        DocumentoValidador.ValidarPercentualComissionado(100m).IsValid.Should().BeTrue();
    }

    // ---- VAL-E4-18 / 19 / 22 -------------------------------------------------------------

    [Fact]
    public void VAL_E4_18_TributoRepetido_FalhaAntesDeGravar()
    {
        DocumentoTributo T(int id) => new() { IdDocumento = 1, IdFilial = Filial, IdTributo = id };

        Mensagem(DocumentoValidador.ValidarTributosUnicos([T(3), T(4), T(3)])).Should().Be("Este tributo já foi informado.");
        DocumentoValidador.ValidarTributosUnicos([T(3), T(4)]).IsValid.Should().BeTrue();
    }

    [Fact]
    public void VAL_E4_19_ItemFinanceiroRepetido_Falha()
    {
        DoctoItemFinanceiro I(int id, int item) => new() { IdDoctoItemFinanceiro = id, IdFilial = Filial, IdDocumento = 1, IdItemFinanceiro = item };

        Mensagem(DocumentoValidador.ValidarItensFinanceirosUnicos([I(1, 7), I(2, 7)])).Should().Be("Este item financeiro já foi informado.");
        DocumentoValidador.ValidarItensFinanceirosUnicos([I(1, 7), I(2, 8)]).IsValid.Should().BeTrue();
    }

    [Fact]
    public void VAL_E4_21_TrocarComissionadoSalvo_Falha()
    {
        Mensagem(DocumentoValidador.ValidarTrocaComissionado(8, 9, persistido: true))
            .Should().Be("Valor inválido.\r\nNÃO é permitido alterar comissionado após ter sido salvo.");
        DocumentoValidador.ValidarTrocaComissionado(0, 9, persistido: true).IsValid.Should().BeTrue("sem comissionado ainda");
    }

    [Fact]
    public void VAL_E4_22_ComissionadoRepetido_Falha()
    {
        Mensagem(DocumentoValidador.ValidarComissionadosUnicos([Comissionado(8, 10m), Comissionado(8, 5m)]))
            .Should().Be("Este comissionado já foi informado.");
        DocumentoValidador.ValidarComissionadosUnicos([Comissionado(8, 10m), Comissionado(9, 5m)]).IsValid.Should().BeTrue();
    }

    // ---- VAL-E4-27 -----------------------------------------------------------------------

    [Fact]
    public void VAL_E4_27_TotalDasParcelasDiferenteDoValorParcelado_Falha()
    {
        var doc = Documento(1, valor: 1300m);
        DocumentoParcela[] parcelas = [Parcela(1, 1, 1, 650m, Emissao.AddMonths(1)), Parcela(2, 1, 2, 649.99m, Emissao.AddMonths(2))];

        Mensagem(DocumentoValidador.ValidarParcelas(doc, parcelas))
            .Should().Be("Erro ao gerar documento financeiro:\r\nO total de parcela(s) (1.299,99) está diferente do total do documento '1.300,00'.");
    }

    [Fact]
    public void VAL_E4_27_DiferencaAbaixoDeMeioCentavo_ArredondaEPassa()
    {
        var doc = Documento(1, valor: 100m);
        DocumentoParcela[] parcelas =
        [
            Parcela(1, 1, 1, 33.33333333m, Emissao.AddMonths(1)),
            Parcela(2, 1, 2, 33.33333333m, Emissao.AddMonths(2)),
            Parcela(3, 1, 3, 33.33333334m, Emissao.AddMonths(3)),
        ];

        DocumentoValidador.ValidarParcelas(doc, parcelas).IsValid.Should().BeTrue();
    }

    // ---- VAL-E4-30 / 31 ------------------------------------------------------------------

    [Fact]
    public void VAL_E4_30_PrimeiraParcelaAntesDaEmissao_FalhaEDesligaASequencia()
    {
        var doc = Documento(1, valor: 200m);
        DocumentoParcela[] parcelas = [Parcela(1, 1, 1, 100m, Emissao.AddDays(-1)), Parcela(2, 1, 2, 100m, Emissao.AddDays(-5))];

        Mensagem(DocumentoValidador.ValidarParcelas(doc, parcelas))
            .Should().Be("Erro ao gerar documento financeiro:\r\nPara a(s) parcela(s) abaixo, verificar o(s) seguinte(s) erro(s):\r\n\r\n" +
                         "A data de vencimento para 1º parcela deve ser maior ou igual a data '23/12/2026'.\r\n",
                "com a 1ª inválida a sequência não é checada (DocumentoParcelaLista.cs:103/110)");
    }

    [Fact]
    public void VAL_E4_30_PrimeiraParcelaNaEmissao_Passa()
    {
        var doc = Documento(1, valor: 100m);

        DocumentoValidador.ValidarParcelas(doc, [Parcela(1, 1, 1, 100m, Emissao)]).IsValid.Should().BeTrue();
    }

    [Fact]
    public void VAL_E4_31_VencimentoForaDeOrdem_AcumulaUmaLinhaPorParcela()
    {
        var doc = Documento(1, valor: 300m);
        DocumentoParcela[] parcelas =
        [
            Parcela(1, 1, 1, 100m, new DateTime(2027, 1, 10)),
            Parcela(2, 1, 2, 100m, new DateTime(2027, 1, 10)),
            Parcela(3, 1, 3, 100m, new DateTime(2027, 1, 5)),
        ];

        Mensagem(DocumentoValidador.ValidarParcelas(doc, parcelas))
            .Should().Be("Erro ao gerar documento financeiro:\r\nPara a(s) parcela(s) abaixo, verificar o(s) seguinte(s) erro(s):\r\n\r\n" +
                         "Parc.: 2   Data de vencimento deve ser maior que a data '10/01/2027'.\r\n" +
                         "Parc.: 3   Data de vencimento deve ser maior que a data '10/01/2027'.\r\n");
    }

    // ---- VAL-E4-28 / 29 (ligação — porta no E4-T05b) -------------------------------------

    [Fact]
    public void VAL_E4_28_29_DataBloqueio_EntraNaMesmaMensagemNaOrdemDoLegado()
    {
        var doc = Documento(1, valor: 100m);
        var parcela = Parcela(1, 1, 1, 100m, Emissao);
        parcela.DataCobranca = Emissao;
        var chamadas = new List<string>();

        var r = DocumentoValidador.ValidarParcelas(doc, [parcela], (rotulo, _) =>
        {
            chamadas.Add(rotulo);
            return $"bloqueio {rotulo}";
        });

        chamadas.Should().Equal("vencimento", "cobrança");
        Mensagem(r).Should().EndWith("Parc.: 1   Erro data vencimento: bloqueio vencimento\r\nParc.: 1   Erro data cobrança: bloqueio cobrança\r\n");
    }

    [Fact]
    public void VAL_E4_29_SemDataDeCobranca_NaoValidaCobranca()
    {
        var chamadas = new List<string>();

        DocumentoValidador.ValidarParcelas(Documento(1, valor: 100m), [Parcela(1, 1, 1, 100m, Emissao)], (rotulo, _) =>
        {
            chamadas.Add(rotulo);
            return null;
        }).IsValid.Should().BeTrue();

        chamadas.Should().Equal("vencimento");
    }
}
