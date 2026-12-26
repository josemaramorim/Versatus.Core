using FluentAssertions;
using Moq;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.Framework.Context;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.Bancos;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.GestaoFinanceira.Domain.Movimentos.Formas;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E5;

/// <summary>
/// E5-T04c2 — validação das formas de pagamento de movimento: linhas da liquidação (VAL-E5-32..46), cartão com regra,
/// vigência e taxa (VAL-E5-37..45), troco com as correções das DÚVIDA-E5-1/2 (VAL-E5-47..49) e parcelas da forma
/// (VAL-E4-42 / VAL-E5-50). Cadastros, período, caixa e parâmetros simulados.
/// </summary>
public sealed class FormaPagamentoMovListaTests
{
    private const int Empresa = 1;
    private const int Filial = 10;
    private const int Usuario = 5;
    private const int Caixa = 1, Banco = 2;
    private const int FCartao = 3, FDebito = 4;
    private const int Regra = 1, Instituicao = 4;
    private const int OpCartao = 300, Condicao = 400, Cobranca = 500;

    private static readonly LiquidacaoFormaInfo Receber = new(PagarReceberTipo.Receber, new DateTime(2026, 12, 20));
    private static readonly LiquidacaoFormaInfo Pagar = new(PagarReceberTipo.Pagar, new DateTime(2026, 12, 20));

    private readonly Mock<IFormaPagamentoCadastroConsulta> _cadastro = new();
    private readonly Mock<ICadastroDocumentoConsulta> _cadastroDocumento = new();
    private readonly Mock<IPeriodosAbertosService> _periodos = new();
    private readonly Mock<ICaixaBancoRepository> _caixas = new();
    private readonly Mock<ICaixaBancoService> _caixaService = new();
    private readonly Mock<IParametroRepository> _parametros = new();
    private readonly Mock<IContextoExecucao> _contexto = new();

    public FormaPagamentoMovListaTests()
    {
        _contexto.SetupGet(x => x.IdEmpresa).Returns(Empresa);
        _contexto.SetupGet(x => x.IdFilial).Returns(Filial);
        _contexto.SetupGet(x => x.IdUsuario).Returns(Usuario);

        _periodos.Setup(x => x.ValidarPeriodoAbertoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(PeriodoStatus.NaoAplicavel);
        _caixas.Setup(x => x.ObterAsync(Caixa, Filial, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CaixaBanco { IdCaixaBanco = Caixa, IdFilial = Filial, TipoConta = ContaTipo.Caixa, Descricao = "Caixa" });
        _caixas.Setup(x => x.ObterAsync(Banco, Filial, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CaixaBanco { IdCaixaBanco = Banco, IdFilial = Filial, TipoConta = ContaTipo.Banco, Descricao = "Banco" });
        _caixaService.Setup(x => x.ValidarCaixaPeriodoAsync(It.IsAny<CaixaBanco>(), It.IsAny<CancellationToken>())).ReturnsAsync(ValidationResult.Ok());
        _cadastroDocumento.Setup(x => x.ObterRotuloEnumeradoAsync((int)TipoControleCartao.Total, It.IsAny<CancellationToken>())).ReturnsAsync("Total");

        // Cartão completo: forma na filial com instituição, controle e regra com taxa vigente; parâmetros do movimento de cartão.
        _cadastro.Setup(x => x.ObterFormaPagamentoFilialAsync(FCartao, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FormaPagamentoFilialInfo(Regra, Instituicao, null, true));
        _cadastro.Setup(x => x.ObterRegraCartaoAsync(Regra, It.IsAny<CancellationToken>())).ReturnsAsync(new RegraCartaoInfo(Regra, "Cartao Crédito", true));
        Taxas(new RegraCartaoTaxaInfo(1, 1, 271, 3m, false), new RegraCartaoTaxaInfo(2, 2, 274, 3.5m, false));
        Parametro(FormaPagamentoMovListaService.ParametroControleCartaoTipo, "Total");
        Parametro(FormaPagamentoMovListaService.ParametroOperacaoMovimentoCartao, OpCartao.ToString());
        Parametro(FormaPagamentoMovListaService.ParametroCondicaoPagamentoMovCartao, Condicao.ToString());
        Parametro(FormaPagamentoMovListaService.ParametroFormaCobrancaMovCartao, Cobranca.ToString());
        _cadastroDocumento.Setup(x => x.ObterOperacaoAsync(OpCartao, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OperacaoDocumentoInfo(OpCartao, (int)OperacaoTipo.MovimentoCartao, "Mov. cartão"));
        _cadastro.Setup(x => x.ObterCondicaoPagamentoAsync(Condicao, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CondicaoMovimentoCartaoInfo(Condicao, "Cartão", CondicaoPagtoTipo.Parcelada, Disponibilidade.Ambas, true));
    }

    private FormaPagamentoMovListaService Servico() => new(_cadastro.Object, _cadastroDocumento.Object, _periodos.Object, _caixas.Object,
        _caixaService.Object, _parametros.Object, _contexto.Object);

    private void Parametro(string nome, string? valor)
        => _parametros.Setup(x => x.GetParametroValorAsync(nome, Empresa, Filial, It.IsAny<CancellationToken>())).ReturnsAsync(valor);

    private void Taxas(params RegraCartaoTaxaInfo[] taxas)
        => _cadastro.Setup(x => x.ListarTaxasVigentesRegraCartaoAsync(Regra, It.IsAny<DateTime>(), It.IsAny<CancellationToken>())).ReturnsAsync(taxas);

    private void PeriodoAberto() => _periodos.Setup(x => x.ValidarPeriodoAbertoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(PeriodoStatus.Aberto);

    private static FormaPagamentoMov Forma(int id, string descricao, FormaPagtoTipo tipo, FormaMovInfo? info, decimal valor = 10m)
        => new() { IdFormaPagamento = id, FormaDescricao = descricao, TipoFormaCadastro = tipo, FormaInfo = info, ValorInformado = valor };

    private static FormaPagamentoMov Dinheiro(int idCaixa, decimal valor = 10m)
        => Forma(1, "Dinheiro", FormaPagtoTipo.Dinheiro, new FormaMovInfoDinheiro { IdCaixaBanco = idCaixa }, valor);

    private static FormaPagamentoMov Deposito(int idBanco, decimal valor = 10m)
        => Forma(6, "Depósito em conta", FormaPagtoTipo.Deposito, new FormaMovInfoDeposito { IdCaixaBanco = idBanco }, valor);

    private static FormaPagamentoMov ChequeCliente(params ChequeForma[] cheques)
    {
        var info = new FormaMovInfoChequeCliente();
        info.Cheques.AddRange(cheques);
        return Forma(2, "Cheque Recebido", FormaPagtoTipo.ChequeCliente, info, 0m);
    }

    private static FormaPagamentoMov Cartao(int idForma = FCartao, int parcelas = 1, int? bandeira = 1, string? autorizacao = "A1")
        => Forma(idForma, "Cartao crédito", FormaPagtoTipo.CartaoCredito,
            new FormaMovInfoCartao { NumeroParcelas = parcelas, IdBandeiraCartao = bandeira, NumeroAutorizacaoCartao = autorizacao });

    private static string Linha(int n, FormaPagamentoMov f, string erros)
        => $"**** Lin {n}:  Forma pagamento: {f.IdFormaPagamento} - {f.FormaDescricao}       Erro(s):\r\n{erros}\r\n\r\n";

    private static string? Mensagem(ValidationResult r) => r.IsValid ? null : r.Errors.Single().Mensagem;

    // ---- VAL-E5-32..36, 46 · linhas ---------------------------------------------------------------------------

    [Fact]
    public async Task VAL_E5_46_formas_validas_passam()
    {
        var r = await Servico().ValidarFormaPagamentoAsync([Dinheiro(Caixa), Cartao()], Receber);

        r.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task VAL_E5_32_valor_zero_com_o_texto_da_linha()
    {
        var f = Forma(10, "Permuta", FormaPagtoTipo.Outros, new FormaMovInfoOutros(), 0m);

        var r = await Servico().ValidarFormaPagamentoAsync([Dinheiro(Caixa), f], Receber);

        Mensagem(r).Should().Be(Linha(2, f, "Deve ser informado valor.\r\n"));
        r.Errors.Single().Campo.Should().Be("FormasPagamento");
    }

    [Fact]
    public async Task VAL_E5_33_sem_dominio_o_caixa_nao_e_exigido()
        => (await Servico().ValidarFormaPagamentoAsync([Dinheiro(0)], Receber)).IsValid.Should().BeTrue();

    [Fact]
    public async Task VAL_E5_33_com_dominio_dinheiro_sem_caixa()
    {
        PeriodoAberto();
        var f = Dinheiro(0);

        Mensagem(await Servico().ValidarFormaPagamentoAsync([f], Receber)).Should().Be(Linha(1, f, "Deve ser informado o caixa.\r\n"));
    }

    [Fact]
    public async Task VAL_E5_34_com_dominio_caixa_fora_do_periodo()
    {
        PeriodoAberto();
        _caixaService.Setup(x => x.ValidarCaixaPeriodoAsync(It.Is<CaixaBanco>(c => c.IdCaixaBanco == Caixa), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ValidationResult.Fail(new ValidationError("IdCaixaBanco", "Caixa vinculado a outro domínio.")));
        var f = Dinheiro(Caixa);

        Mensagem(await Servico().ValidarFormaPagamentoAsync([f], Receber)).Should().Be(Linha(1, f, "Caixa vinculado a outro domínio.\r\n"));
    }

    [Fact]
    public async Task VAL_E5_35_com_dominio_deposito_sem_banco_e_banco_fora_do_periodo()
    {
        PeriodoAberto();
        var semBanco = Deposito(0);
        Mensagem(await Servico().ValidarFormaPagamentoAsync([semBanco], Receber))
            .Should().Be(Linha(1, semBanco, "Deve ser informado o banco para depósito.\r\n"));

        _caixaService.Setup(x => x.ValidarCaixaPeriodoAsync(It.Is<CaixaBanco>(c => c.IdCaixaBanco == Banco), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ValidationResult.Fail(new ValidationError("IdCaixaBanco", "Sem movimento de banco.")));
        var comBanco = Deposito(Banco);
        Mensagem(await Servico().ValidarFormaPagamentoAsync([comBanco], Receber)).Should().Be(Linha(1, comBanco, "Sem movimento de banco.\r\n"));
    }

    [Fact]
    public async Task VAL_E5_36_cheque_sem_cheques()
    {
        var semCheque = Forma(5, "Cheque emitido", FormaPagtoTipo.ChequeEmpresa, new FormaMovInfoChequeEmpresa(), 10m);

        Mensagem(await Servico().ValidarFormaPagamentoAsync([semCheque], Pagar)).Should().Be(Linha(1, semCheque, "Deve ser informado dados do cheque.\r\n"));

        var comCheque = ChequeCliente(new ChequeForma { Valor = 5m });
        (await Servico().ValidarFormaPagamentoAsync([comCheque], Receber)).IsValid.Should().BeTrue();
    }

    // ---- VAL-E5-37..45 · cartão -------------------------------------------------------------------------------

    [Fact]
    public async Task VAL_E5_37_cartao_sem_instituicao_na_forma_da_filial()
    {
        _cadastro.Setup(x => x.ObterFormaPagamentoFilialAsync(FCartao, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FormaPagamentoFilialInfo(Regra, null, null, true));
        var f = Cartao();

        Mensagem(await Servico().ValidarFormaPagamentoAsync([f], Pagar)).Should().Be(Linha(1, f,
            "Deve ser informado a instituição financeira no cadastro da forma de pagamento, na opção 'Recebe dados filial'.\r\n"));
    }

    [Fact]
    public async Task VAL_E5_38_dados_do_cartao_obrigatorios_pelo_parametro()
    {
        var f = Cartao(bandeira: null, autorizacao: null);
        (await Servico().ValidarFormaPagamentoAsync([f], Pagar)).IsValid.Should().BeTrue();

        Parametro(FormaPagamentoMovListaService.ParametroObrigatorioDadosCartao, "True");
        Mensagem(await Servico().ValidarFormaPagamentoAsync([f], Pagar))
            .Should().Be(Linha(1, f, "Deve ser informado a bandeira e o número de autorização do cartão.\r\n"));

        (await Servico().ValidarFormaPagamentoAsync([Cartao(bandeira: 1, autorizacao: "")], Pagar)).IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task VAL_E5_39_controle_total_sem_a_forma_na_filial()
    {
        var f = Cartao(idForma: 99);

        Mensagem(await Servico().ValidarFormaPagamentoAsync([f], Receber)).Should().Be(Linha(1, f,
            "Deve ser informado a instituição financeira no cadastro da forma de pagamento, na opção 'Recebe dados filial'.\r\n" +
            "Deve ser informado os dados da forma na filial logada (10).\r\n"));
    }

    [Theory]
    [InlineData("Parcial")]
    [InlineData("Nenhum")]
    public async Task VAL_E5_39_outros_controles_sem_a_forma_na_filial_so_cobram_a_instituicao(string controle)
    {
        Parametro(FormaPagamentoMovListaService.ParametroControleCartaoTipo, controle);
        var f = Cartao(idForma: 99);

        Mensagem(await Servico().ValidarFormaPagamentoAsync([f], Receber)).Should().Be(Linha(1, f,
            "Deve ser informado a instituição financeira no cadastro da forma de pagamento, na opção 'Recebe dados filial'.\r\n"));
    }

    [Fact]
    public async Task VAL_E5_39_regras_de_controle_so_no_receber()
    {
        var f = Cartao(idForma: 99);

        Mensagem(await Servico().ValidarFormaPagamentoAsync([f], Pagar)).Should().NotContain("filial logada");
    }

    [Fact]
    public async Task VAL_E5_40_controle_total_exige_gerar_controle_de_cartao()
    {
        _cadastro.Setup(x => x.ObterFormaPagamentoFilialAsync(FCartao, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FormaPagamentoFilialInfo(Regra, Instituicao, null, false));
        var f = Cartao();

        Mensagem(await Servico().ValidarFormaPagamentoAsync([f], Receber))
            .Should().Be(Linha(1, f, "Para controle de cartão do tipo 'Total', deve estar MARCADO para gerar controle de cartão.\r\n"));

        Parametro(FormaPagamentoMovListaService.ParametroControleCartaoTipo, "Parcial");
        (await Servico().ValidarFormaPagamentoAsync([f], Receber)).IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task VAL_E5_41_controle_com_geracao_exige_regra_de_cartao()
    {
        _cadastro.Setup(x => x.ObterFormaPagamentoFilialAsync(FCartao, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FormaPagamentoFilialInfo(null, Instituicao, null, true));
        var f = Cartao();

        Mensagem(await Servico().ValidarFormaPagamentoAsync([f], Receber))
            .Should().Be(Linha(1, f, "Para controle de cartão do tipo 'Total', deve ser informado a regra de cartão.\r\n"));
    }

    [Fact]
    public async Task VAL_E5_42_regra_com_taxa_sem_taxa_para_as_parcelas()
    {
        var f = Cartao(parcelas: 0);

        Mensagem(await Servico().ValidarFormaPagamentoAsync([f], Receber)).Should().Be(Linha(1, f,
            "Para controle de cartão do tipo 'Total', deve ser informado para a regra de cartão (1 - Cartao Crédito)\r\nvigência e percentual da taxa.\r\n"));
    }

    [Fact]
    public async Task VAL_E5_42_regra_sem_vigencia_na_data()
    {
        _cadastro.Setup(x => x.ListarTaxasVigentesRegraCartaoAsync(Regra, It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<RegraCartaoTaxaInfo>?)null);

        (await Servico().ValidarFormaPagamentoAsync([Cartao()], Receber)).IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task VAL_E5_42_regra_sem_uso_de_taxa_nao_e_conferida()
    {
        _cadastro.Setup(x => x.ObterRegraCartaoAsync(Regra, It.IsAny<CancellationToken>())).ReturnsAsync(new RegraCartaoInfo(Regra, "R", false));

        (await Servico().ValidarFormaPagamentoAsync([Cartao(parcelas: 0)], Receber)).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(1, 0.03)]       // Igual 1
    [InlineData(2, 0.035)]      // MaiorIgualQue 2
    [InlineData(6, 0.035)]
    [InlineData(0, 0.0)]        // nenhuma taxa atende
    public async Task GetPercentualTaxa_primeira_taxa_valida_dividida_por_100(int parcelas, double esperado)
        => (await Servico().GetPercentualTaxaAsync(Regra, parcelas, null, Receber.Data)).Should().Be((decimal)esperado);

    [Fact]
    public async Task GetPercentualTaxa_usa_a_taxa_da_bandeira_quando_ha()
    {
        Taxas(new RegraCartaoTaxaInfo(7, 1, 271, 3m, true));
        _cadastro.Setup(x => x.ObterTaxaBandeiraAsync(7, 2, It.IsAny<CancellationToken>())).ReturnsAsync(4m);

        (await Servico().GetPercentualTaxaAsync(Regra, 1, 2, Receber.Data)).Should().Be(0.04m);
        (await Servico().GetPercentualTaxaAsync(Regra, 1, 3, Receber.Data)).Should().Be(0.03m);     // sem linha da bandeira
        (await Servico().GetPercentualTaxaAsync(Regra, 1, null, Receber.Data)).Should().Be(0.03m);  // sem bandeira
    }

    [Theory]
    [InlineData(271, 2, 2, true)]
    [InlineData(271, 2, 3, false)]
    [InlineData(272, 2, 3, true)]
    [InlineData(272, 2, 2, false)]
    [InlineData(273, 2, 3, true)]
    [InlineData(273, 2, 2, false)]
    [InlineData(274, 2, 2, true)]
    [InlineData(275, 2, 1, true)]
    [InlineData(275, 2, 2, false)]
    [InlineData(276, 2, 2, true)]
    [InlineData(276, 2, 3, false)]
    [InlineData(999, 2, 2, false)]
    public void ValidarTaxa_por_operador(int operador, int parcelasTaxa, int parcelas, bool esperado)
        => FormaPagamentoMovListaService.ValidarTaxa(operador, parcelasTaxa, parcelas).Should().Be(esperado);

    [Fact]
    public async Task VAL_E5_43_44_45_parametros_do_movimento_de_cartao_ausentes()
    {
        Parametro(FormaPagamentoMovListaService.ParametroOperacaoMovimentoCartao, null);
        Parametro(FormaPagamentoMovListaService.ParametroCondicaoPagamentoMovCartao, "0");
        Parametro(FormaPagamentoMovListaService.ParametroFormaCobrancaMovCartao, null);
        var f = Cartao();

        Mensagem(await Servico().ValidarFormaPagamentoAsync([f], Receber)).Should().Be(Linha(1, f,
            "Deve ser configurado o parâmetro de operação para o movimento de cartão.\r\n" +
            "Deve ser configurado o parâmetro de condição de pagamento para o movimento de cartão.\r\n" +
            "Deve ser configurado o parâmetro da forma de cobrança para movimento de cartão.\r\n"));
    }

    [Fact]
    public async Task VAL_E5_43_44_operacao_e_condicao_configuradas_erradas()
    {
        _cadastroDocumento.Setup(x => x.ObterOperacaoAsync(OpCartao, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OperacaoDocumentoInfo(OpCartao, (int)OperacaoTipo.Receber, "Receber"));
        _cadastro.Setup(x => x.ObterCondicaoPagamentoAsync(Condicao, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CondicaoMovimentoCartaoInfo(Condicao, "30 dias", CondicaoPagtoTipo.FaixaDias, Disponibilidade.Recebimento, false));
        var f = Cartao();

        Mensagem(await Servico().ValidarFormaPagamentoAsync([f], Receber)).Should().Be(Linha(1, f,
            "A operação padrão do movimento de cartão '300 - Receber' configurada, deve ser do tipo 'Movimento cartão'.\r\n" +
            "A condição de pagamento para o movimento de cartão '400 - 30 dias' configurada, deve ser do tipo 'Parcelada'.\r\n" +
            "A condição de pagamento para o movimento de cartão '400 - 30 dias' configurada, deve ter disponibilidade 'Ambas'.\r\n" +
            "A condição de pagamento para o movimento de cartão '400 - 30 dias' configurada, deve permitir alterar parcela(s).\r\n"));
    }

    [Fact]
    public async Task VAL_E5_43_parametros_so_no_primeiro_cartao_da_lista()
    {
        Parametro(FormaPagamentoMovListaService.ParametroOperacaoMovimentoCartao, null);
        var primeiro = Cartao();
        var segundo = Cartao(idForma: FCartao);
        var zerado = Forma(FCartao, "Cartao crédito", FormaPagtoTipo.CartaoCredito, new FormaMovInfoCartao(), 0m);

        var msg = Mensagem(await Servico().ValidarFormaPagamentoAsync([zerado, primeiro, segundo], Receber));

        // A linha de valor zero não conta como cartão: o 1º cartão é a linha 2.
        msg.Should().Be(Linha(1, zerado, "Deve ser informado valor.\r\n") +
                        Linha(2, primeiro, "Deve ser configurado o parâmetro de operação para o movimento de cartão.\r\n"));
    }

    // ---- VAL-E5-47..49 · troco --------------------------------------------------------------------------------

    private static string LinhaTroco(int n, FormaPagamentoMov f, string erros)
        => $"**** Lin {n}:  Forma pagamento troco: {f.IdFormaPagamento} - {f.FormaDescricao}       Erro(s):\r\n{erros}\r\n\r\n";

    [Fact]
    public async Task VAL_E5_49_troco_com_total_zero()
    {
        Mensagem(await Servico().ValidarTrocoAsync([Dinheiro(Caixa, 0m)]))
            .Should().Be("Para a(s) forma(s) de pagamento informada no troco NÃO deve conter valor igual a zero (0).");

        (await Servico().ValidarTrocoAsync([Dinheiro(Caixa, 5m)])).IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task VAL_E5_49_total_zero_leva_os_erros_por_linha()
    {
        PeriodoAberto();
        var f = Dinheiro(0, 0m);

        Mensagem(await Servico().ValidarTrocoAsync([f])).Should().Be(
            "Para a(s) forma(s) de pagamento informada no troco NÃO deve conter valor igual a zero (0).\r\n" +
            LinhaTroco(1, f, "Deve ser informado o caixa.\r\n"));
    }

    [Fact]
    public async Task DUVIDA_E5_2_corrigida_erros_por_linha_recusam_com_qualquer_total()
    {
        PeriodoAberto();
        var f = Dinheiro(0, 15m);

        // No legado, com total > 0, ValidarTroco devolvia null mesmo com a linha inválida.
        Mensagem(await Servico().ValidarTrocoAsync([f])).Should().Be(LinhaTroco(1, f, "Deve ser informado o caixa.\r\n"));
    }

    [Fact]
    public async Task VAL_E5_47_troco_dinheiro_fora_do_periodo()
    {
        PeriodoAberto();
        _caixaService.Setup(x => x.ValidarCaixaPeriodoAsync(It.Is<CaixaBanco>(c => c.IdCaixaBanco == Caixa), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ValidationResult.Fail(new ValidationError("IdCaixaBanco", "Fora do período.")));
        var f = Dinheiro(Caixa, 5m);

        Mensagem(await Servico().ValidarTrocoAsync([f])).Should().Be(LinhaTroco(1, f, "Fora do período.\r\n"));
    }

    [Fact]
    public async Task DUVIDA_E5_1_corrigida_deposito_valido_no_troco_passa()
    {
        PeriodoAberto();

        // No legado, o banco válido devolvia "\r\n" e recusava o troco.
        (await Servico().ValidarTrocoAsync([Deposito(Banco, 5m)])).IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task DUVIDA_E5_1_corrigida_deposito_invalido_no_troco_tem_a_mensagem_do_periodo()
    {
        PeriodoAberto();
        _caixaService.Setup(x => x.ValidarCaixaPeriodoAsync(It.Is<CaixaBanco>(c => c.IdCaixaBanco == Banco), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ValidationResult.Fail(new ValidationError("IdCaixaBanco", "Sem movimento de banco.")));
        var f = Deposito(Banco, 5m);

        // No legado, a mensagem do período se perdia.
        Mensagem(await Servico().ValidarTrocoAsync([f])).Should().Be(LinhaTroco(1, f, "Sem movimento de banco.\r\n"));

        var semBanco = Deposito(0, 5m);
        Mensagem(await Servico().ValidarTrocoAsync([semBanco])).Should().Be(LinhaTroco(1, semBanco, "Deve ser informado o banco para depósito.\r\n"));
    }

    [Fact]
    public async Task VAL_E5_48_troco_em_cheque_sem_cheques()
    {
        var f = ChequeCliente();

        Mensagem(await Servico().ValidarTrocoAsync([Dinheiro(Caixa, 5m), f])).Should().Be(LinhaTroco(2, f, "Deve ser informado dados do cheque.\r\n"));
    }

    [Fact]
    public async Task VAL_E5_48_troco_em_cheque_de_entidade_que_nao_e_cliente()
    {
        _cadastroDocumento.Setup(x => x.ObterEntidadeAsync(70, It.IsAny<CancellationToken>())).ReturnsAsync(new EntidadePapeis(true, false, false));
        _cadastroDocumento.Setup(x => x.ObterEntidadeAsync(71, It.IsAny<CancellationToken>())).ReturnsAsync(new EntidadePapeis(false, true, false));
        _cadastro.Setup(x => x.ObterDescricaoBancoAsync(341, It.IsAny<CancellationToken>())).ReturnsAsync("Itaú");
        var f = ChequeCliente(
            new ChequeForma { Numero = 1, IdEntidade = 0, Valor = 5m },
            new ChequeForma { Numero = 2, IdEntidade = 70, Valor = 5m },
            new ChequeForma { Numero = 3, IdEntidade = 71, NumeroConta = "123", IdBanco = 341, Valor = 5m },
            new ChequeForma { Numero = 4, IdEntidade = 72, NumeroConta = "9", Valor = 5m });

        Mensagem(await Servico().ValidarTrocoAsync([f])).Should().Be(LinhaTroco(1, f,
            "Para o(s) seguinte(s) cheque(s) recebido(s) informado(s) no troco, a entidade deve ser do tipo 'Cliente':\r\n" +
            "Cheque: 3 Conta: 123 Banco: Itaú Entidade: 71\r\n" +
            "Cheque: 4 Conta: 9 Banco:  Entidade: 72\r\n"));
    }

    // ---- VAL-E4-42 / VAL-E5-50 · parcelas da forma ------------------------------------------------------------

    private static readonly DateTime Emissao = new(2026, 12, 10);

    private static DocumentoParcela Parcela(int n, DateTime vencimento, decimal valor, int idCobranca = 0, int? idCaixa = null, bool liquidada = false)
        => new() { NumeroParcela = n, DataVencimento = vencimento, Valor = valor, IdFormaCobrancaParcela = idCobranca, IdCaixaBancoParcela = idCaixa, ParcelaLiquidada = liquidada };

    [Fact]
    public async Task VAL_E4_42_parcelas_validas()
    {
        var r = await Servico().ValidarParcelasFormaPagamentoAsync(
            [Parcela(1, Emissao, 50m), Parcela(2, Emissao.AddDays(30), 50m)], Emissao, false, 100m, ProcessoOrigem.Documento);

        r.Resultado.IsValid.Should().BeTrue();
        r.AvisoVencimento.Should().BeNull();
        r.ParcelasFormaCobrancaPrazo.Should().BeEmpty();
    }

    [Fact]
    public async Task VAL_E4_42_avisos_de_vencimento()
    {
        var r = await Servico().ValidarParcelasFormaPagamentoAsync(
            [Parcela(1, Emissao.AddDays(-1), 50m), Parcela(2, Emissao.AddDays(-1), 25m), Parcela(3, Emissao.AddDays(-5), 25m)],
            Emissao, false, 100m, ProcessoOrigem.Documento);

        r.Resultado.IsValid.Should().BeTrue();
        r.AvisoVencimento.Should().Be(
            "A data de vencimento para 1º parcela deve ser MAIOR ou IGUAL a data '10/12/2026'.\r\n" +
            "Parc.: 2   Data de vencimento deve ser MAIOR que a data '09/12/2026'.\r\n" +
            "Parc.: 3   Data de vencimento deve ser MAIOR que a data '09/12/2026'.\r\n");
    }

    [Fact]
    public async Task VAL_E4_42_boleto_sem_conta_e_total_diferente()
    {
        _cadastroDocumento.Setup(x => x.ObterTipoFormaCobrancaAsync(Cobranca, It.IsAny<CancellationToken>())).ReturnsAsync(FormaCobrancaTipo.Boleto);
        var parcelas = new[] { Parcela(1, Emissao, 50m, Cobranca), Parcela(2, Emissao.AddDays(30), 1000.5m, Cobranca, idCaixa: 2) };

        var r = await Servico().ValidarParcelasFormaPagamentoAsync(parcelas, Emissao, true, 1000m, ProcessoOrigem.Documento);

        r.Resultado.Errors.Single().Mensagem.Should().Be(
            "Para a(s) parcela(s) abaixo, verificar o(s) seguinte(s) erro(s):\r\n\r\n" +
            "Parc:1  Deve ser informada conta bancária.\r\n" +
            "O total do parcelamento (1.050,50) está DIFERENTE do valor parcelado '1.000,00'.");

        // Sem permissão de conta bancária para boleto, só o total.
        var sem = await Servico().ValidarParcelasFormaPagamentoAsync(parcelas, Emissao, false, 1050.5m, ProcessoOrigem.Documento);
        sem.Resultado.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task VAL_E4_42_parcelas_pagas_com_cobranca_a_prazo()
    {
        _cadastroDocumento.Setup(x => x.ObterTipoFormaCobrancaAsync(Cobranca, It.IsAny<CancellationToken>())).ReturnsAsync(FormaCobrancaTipo.Duplicata);
        _cadastroDocumento.Setup(x => x.ObterTipoFormaCobrancaAsync(Cobranca + 1, It.IsAny<CancellationToken>())).ReturnsAsync(FormaCobrancaTipo.Deposito);
        var hoje = DateTime.Today;
        var parcelas = new[]
        {
            Parcela(1, hoje, 10m, Cobranca, liquidada: true),               // vencida/hoje: fora (exceto venda/OS/transporte/NFS)
            Parcela(2, hoje.AddDays(10), 10m, Cobranca, liquidada: true),    // a prazo
            Parcela(3, hoje.AddDays(20), 10m, Cobranca + 1, liquidada: true),// depósito não é a prazo
            Parcela(4, hoje.AddDays(30), 10m, Cobranca),                     // não paga
        };

        (await Servico().ValidarParcelasFormaPagamentoAsync(parcelas, hoje, false, 40m, ProcessoOrigem.Documento))
            .ParcelasFormaCobrancaPrazo.Should().Equal(1);
        (await Servico().ValidarParcelasFormaPagamentoAsync(parcelas, hoje, false, 40m, ProcessoOrigem.Venda))
            .ParcelasFormaCobrancaPrazo.Should().Equal(0, 1);
    }
}
