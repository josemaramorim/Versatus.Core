using FluentAssertions;
using Moq;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.Framework.Context;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.Bases;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E4;

// Cobre (E4-T05c): VAL-E1-12..26 — ParcelaBase.cs / ItemFinanceiroBase.cs.
public class DocumentoGeracaoParcelasTests
{
    private const string ValorInvalido = "Valor inválido.\r\n";
    private static readonly DateTime Emissao = new(2026, 12, 23);

    private readonly CadastroDocumentoFalso _cadastro = new();
    private readonly CalendarioFalso _calendario = new();
    private readonly Mock<IParametroRepository> _parametros = new();
    private readonly Mock<IContextoExecucao> _contexto = new();
    private DocumentoGeracaoParcelasService Servico() => new(_cadastro, _calendario, _parametros.Object, _contexto.Object);

    // ---- VAL-E1-12 --------------------------------------------------------------------------------

    [Theory]
    [InlineData(-0.01, 0, false)]
    [InlineData(0, -1, false)]
    [InlineData(0, null, true)]
    [InlineData(10, 30, true)]
    public void VAL_E1_12_ValorEDiasDoItemFinanceiro_NaoNegativos(double valor, int? dias, bool valido)
    {
        var r = DocumentoGeracaoParcelasService.ValidarFaixaItemFinanceiro((decimal)valor, dias);
        r.IsValid.Should().Be(valido);
        if (!valido)
            Erro(r).Should().Be(ValorInvalido + "Valor fora da faixa permitida.");
    }

    // ---- VAL-E1-13..16 (vencimento) --------------------------------------------------------------

    [Theory]
    [InlineData(CondicaoPagtoTipo.FaixaDias)]
    [InlineData(CondicaoPagtoTipo.Semanal)]
    public async Task VAL_E1_13_CondicaoFaixaOuSemanal_NaoPermiteAlterarVencimento(CondicaoPagtoTipo tipo)
    {
        var (ctx, parcela) = await Contexto(Condicao(tipo));

        Erro(Servico().AlterarVencimento(ctx, parcela, Emissao.AddDays(45)))
            .Should().Be("A definição da condição de pagamento não permite alteração da data de vencimento.");
        parcela.DataVencimento.Should().Be(Emissao.AddDays(30));
    }

    [Fact]
    public async Task VAL_E1_14_PrimeiraParcelaAVista_VencimentoIgualAEmissao()
    {
        var (ctx, parcela) = await Contexto(Condicao(CondicaoPagtoTipo.Parcelada, primeiraAVista: true));

        Erro(Servico().AlterarVencimento(ctx, parcela, Emissao.AddDays(1)))
            .Should().Be("A definição da condição de pagamento não permite alteração da data de vencimento.");
        Servico().AlterarVencimento(ctx, parcela, Emissao).IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task VAL_E1_15_AlteracaoAlemDosDiasLiberados_Recusa()
    {
        var (ctx, parcela) = await Contexto(Condicao(CondicaoPagtoTipo.Parcelada, regras: [Regra(diasLiberado: 5)]));
        parcela.DataVencimentoDefinida = Emissao.AddDays(30);

        Erro(Servico().AlterarVencimento(ctx, parcela, Emissao.AddDays(36)))
            .Should().Be("A definição da condição de pagamento não permite alteração da data de vencimento.");
        Servico().AlterarVencimento(ctx, parcela, Emissao.AddDays(25)).IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task VAL_E1_15_SemVencimentoDefinido_NaoLimita()
    {
        var (ctx, parcela) = await Contexto(Condicao(CondicaoPagtoTipo.Parcelada, regras: [Regra(diasLiberado: 0)]));

        Servico().AlterarVencimento(ctx, parcela, Emissao.AddDays(90)).IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task VAL_E1_16_AlteraParcelas_PrimeiraNaoAntesDaEmissao_DemaisDepoisDaAnterior()
    {
        var condicao = Condicao(CondicaoPagtoTipo.Parcelada, alteraParcelas: true);
        var (ctx, primeira) = await Contexto(condicao, parcelas: 2);

        Erro(Servico().AlterarVencimento(ctx, primeira, Emissao.AddDays(-1)))
            .Should().Be(ValorInvalido + "A data de vencimento não pode ser inferior '23/12/2026'.");
        Servico().AlterarVencimento(ctx, primeira, Emissao).IsValid.Should().BeTrue();

        var segunda = (DocumentoParcela)ctx.Parcelas[1];
        var ctx2 = ctx with { Indice = 1 };
        Erro(Servico().AlterarVencimento(ctx2, segunda, Emissao))
            .Should().Be(ValorInvalido + "A data de vencimento não pode ser igual ou inferior '23/12/2026'.");
        Servico().AlterarVencimento(ctx2, segunda, Emissao.AddDays(1)).IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task VAL_E1_13_a_16_SemCondicao_NaoValida()
    {
        var (ctx, parcela) = await Contexto(null);

        Servico().AlterarVencimento(ctx, parcela, Emissao.AddYears(-1)).IsValid.Should().BeTrue();
    }

    // ---- VAL-E1-17..21 (número) ------------------------------------------------------------------

    [Fact]
    public async Task VAL_E1_17_NumeroZero_Recusa_MesmoSemCondicao()
    {
        var (ctx, parcela) = await Contexto(null);

        Erro(Servico().AlterarNumero(ctx, parcela, 0)).Should().Be("O número da parcela deve ser maior que zero (0).");
    }

    [Fact]
    public async Task VAL_E1_18_CondicaoNaoPermiteAlterarNumero_Recusa()
    {
        var (ctx, parcela) = await Contexto(Condicao(CondicaoPagtoTipo.Parcelada, alteraNumero: false));

        Erro(Servico().AlterarNumero(ctx, parcela, 2))
            .Should().Be("A definição da condição de pagamento não permite alteração do número da parcela.");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1000)]
    public async Task VAL_E1_19_NumeroForaDe0a999_Recusa(int numero)
    {
        var (ctx, parcela) = await Contexto(Condicao(CondicaoPagtoTipo.Parcelada));

        Erro(Servico().AlterarNumero(ctx, parcela, numero))
            .Should().Be(ValorInvalido + "O número da parcela deve ser maior que 0 e menor que 1000. Verifique.");
    }

    [Fact]
    public async Task VAL_E1_20_NumeroMenorQueODaAnterior_Recusa()
    {
        var (ctx, _) = await Contexto(Condicao(CondicaoPagtoTipo.Parcelada), parcelas: 3);
        ctx.Parcelas[1].NumeroParcela = 5;

        Erro(Servico().AlterarNumero(ctx with { Indice = 2 }, ctx.Parcelas[2], 4))
            .Should().Be("O número da parcela '4' informada, deve ser maior que o da parcela anterior (5).");
    }

    [Fact]
    public async Task VAL_E1_21_NumeroRepetido_Recusa_NaPrimeiraNaoChecaRepeticao()
    {
        var (ctx, primeira) = await Contexto(Condicao(CondicaoPagtoTipo.Parcelada), parcelas: 3);

        Erro(Servico().AlterarNumero(ctx with { Indice = 1 }, ctx.Parcelas[1], 3)).Should().Be("Este número de parcela já foi informado.");

        // Legado: na 1ª parcela o laço sai antes da checagem de repetição; renumera as seguintes.
        Servico().AlterarNumero(ctx, primeira, 2).IsValid.Should().BeTrue();
        ctx.Parcelas.Select(p => p.NumeroParcela).Should().Equal(2, 3, 4);
    }

    [Fact]
    public async Task VAL_E1_17_a_21_NumeroValido_RenumeraAsSeguintes()
    {
        var (ctx, _) = await Contexto(Condicao(CondicaoPagtoTipo.Parcelada), parcelas: 3);

        Servico().AlterarNumero(ctx with { Indice = 1 }, ctx.Parcelas[1], 7).IsValid.Should().BeTrue();

        ctx.Parcelas.Select(p => p.NumeroParcela).Should().Equal(1, 7, 8);
    }

    // ---- VAL-E1-22..26 (valor) -------------------------------------------------------------------

    [Fact]
    public async Task VAL_E1_22_AbaixoDoValorMinimo_Recusa()
    {
        // 300 × 50% = 150; mínimo 80% = 120.
        var condicao = Condicao(CondicaoPagtoTipo.Parcelada, regras: [Regra(percentualDivisao: 50m, percentualMinimo: 80m), Regra()]);
        var (ctx, parcela) = await Contexto(condicao, parcelas: 2);

        Erro(Servico().AlterarValor(ctx, parcela, 119.99m))
            .Should().Be("A definição da condição de pagamento não permite alteração do valor mínimo da parcela (120).");
        Servico().AlterarValor(ctx, parcela, 120m).IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task VAL_E1_22_CondicaoAlteraParcelasOuSemMinimo_NaoValida()
    {
        var livre = Condicao(CondicaoPagtoTipo.Parcelada, alteraParcelas: true, regras: [Regra(percentualDivisao: 50m, percentualMinimo: 80m)]);
        var (ctx, parcela) = await Contexto(livre, parcelas: 2);
        Servico().AlterarValor(ctx, parcela, 1m).IsValid.Should().BeTrue();

        var semMinimo = Condicao(CondicaoPagtoTipo.Parcelada, regras: [Regra(percentualDivisao: 50m)]);
        (ctx, parcela) = await Contexto(semMinimo, parcelas: 2);
        Servico().AlterarValor(ctx, parcela, 1m).IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task VAL_E1_23_ValorNegativo_Recusa()
    {
        var (ctx, parcela) = await Contexto(null);

        Erro(Servico().AlterarValor(ctx, parcela, -1m)).Should().Be("O valor da parcela deve ser maior que zero (0).");
    }

    [Fact]
    public async Task VAL_E1_24_ParcelaMaiorQueOParcelado_Recusa()
    {
        var (ctx, parcela) = await Contexto(null);

        Erro(Servico().AlterarValor(ctx, parcela, 300.01m))
            .Should().Be(ValorInvalido + "O valor da parcela é maior ou igual ao valor parcelado");
    }

    [Fact]
    public async Task VAL_E1_25_SomaDasAnterioresMaiorQueOParcelado_Recusa()
    {
        var (ctx, _) = await Contexto(null, parcelas: 3);
        ctx.Parcelas[0].Valor = 200m;
        ctx.Parcelas[1].Valor = 150m;

        Erro(Servico().AlterarValor(ctx with { Indice = 2 }, ctx.Parcelas[2], 10m))
            .Should().Be(ValorInvalido + "A soma das parcelas é maior que o valor parcelado");
    }

    [Fact]
    public async Task VAL_E1_26_AnterioresJaAtingemOParcelado_Recusa()
    {
        var (ctx, _) = await Contexto(null, parcelas: 3);
        ctx.Parcelas[0].Valor = 200m;
        ctx.Parcelas[1].Valor = 100m;

        Erro(Servico().AlterarValor(ctx with { Indice = 2 }, ctx.Parcelas[2], 10m))
            .Should().Be(ValorInvalido + "A soma das parcelas devem ser menores que o valor parcelado");
    }

    [Fact]
    public async Task VAL_E1_22_a_26_ValorValido_AplicaERecalculaOPercentual()
    {
        var (ctx, _) = await Contexto(null, parcelas: 3);
        var segunda = ctx.Parcelas[1];

        Servico().AlterarValor(ctx with { Indice = 1 }, segunda, 120m).IsValid.Should().BeTrue();

        segunda.Valor.Should().Be(120m);
        segunda.PercentualDivisaoNovo.Should().Be(40m);
    }

    // ---- Contexto --------------------------------------------------------------------------------

    [Fact]
    public async Task MontarContexto_LeACondicaoEAPosicaoDaParcela()
    {
        _cadastro.CondicoesParcelamento[5] = Condicao(CondicaoPagtoTipo.Parcelada);
        var documento = Documento(2);

        var ctx = await Servico().MontarContextoAsync(documento, documento.Parcelas[1]);

        ctx.Indice.Should().Be(1);
        ctx.Condicao!.IdCondicaoPagamento.Should().Be(5);
        ctx.DataEmissao.Should().Be(Emissao);
        ctx.ValorParcelamento.Should().Be(300m);
    }

    // ---- Apoio -----------------------------------------------------------------------------------

    private async Task<(ContextoParcelamento Contexto, DocumentoParcela Primeira)> Contexto(CondicaoParcelamento? condicao, int parcelas = 1)
    {
        var documento = Documento(parcelas);
        if (condicao is not null)
            _cadastro.CondicoesParcelamento[5] = condicao;
        else
            documento.IdCondicaoPagamento = 0;

        var primeira = documento.Parcelas[0];
        return (await Servico().MontarContextoAsync(documento, primeira), primeira);
    }

    /// <summary>Documento de 300 com N parcelas de 100, vencendo a cada 30 dias.</summary>
    private static Documento Documento(int parcelas)
    {
        var documento = CenarioE4.Documento(0, emissao: Emissao);
        for (var i = 1; i <= parcelas; i++)
            documento.AdicionarParcela(CenarioE4.Parcela(0, 0, i, 100m, Emissao.AddDays(30 * i)));
        return documento;
    }

    private static CondicaoParcelamento Condicao(CondicaoPagtoTipo tipo, bool alteraParcelas = false, bool alteraNumero = true,
        bool primeiraAVista = false, IReadOnlyList<RegraParcelada>? regras = null)
        => new(5, tipo, alteraParcelas, alteraNumero, primeiraAVista, ParcelamentoArredondamento.Ultima, regras ?? []);

    private static RegraParcelada Regra(int diasLiberado = 0, decimal percentualDivisao = 0m, decimal percentualMinimo = 0m)
        => new(1, diasLiberado, percentualDivisao, percentualMinimo);

    private static string Erro(ValidationResult resultado)
    {
        resultado.IsValid.Should().BeFalse();
        return resultado.Errors.Single().Mensagem;
    }
}
