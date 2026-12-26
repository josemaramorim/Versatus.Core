using FluentAssertions;
using Moq;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.Framework.Context;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.Bancos;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.GestaoFinanceira.Domain.Movimentos.Formas;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;
using DominioEntidade = Versatus.GestaoFinanceira.Domain.Dominio.Dominio;

namespace Versatus.GestaoFinanceira.Tests.E5;

/// <summary>
/// E5-T04c1 — montagem da forma de pagamento de movimento: troca da forma (VAL-E5-27..29), troco em dinheiro
/// (VAL-E5-30), texto da coluna Info (VAL-E5-31), dados por tipo (OP-E5-19..24) e o cálculo do valor
/// (comportamento de CALC-E5-09..11; golden na E5-T05). Cadastros do MOD-02, período, domínio, caixa e documento simulados.
/// </summary>
public sealed class FormaPagamentoMovTests
{
    private const int Empresa = 1;
    private const int Filial = 10;
    private const int Usuario = 5;

    // Formas do banco de dev (GLOFORMAPAGAMENTO).
    private const int FDinheiro = 1, FChequeCliente = 2, FCartaoCredito = 3, FCartaoDebito = 4, FChequeEmpresa = 5, FDeposito = 6,
        FDeposito2 = 7, FCredito = 8, FCreditoPortador = 9, FOutros = 10, FAbatimento = 11, FPix = 12, FParcelamento = 13, FFinanceira = 14;

    private const int CaixaPeriodo = 1, CaixaDominio = 3, CaixaPadrao = 30, BancoPadrao = 40, ContaForma = 41, ContaInstituicao = 42, CaixaDefault = 50;
    private const int Instituicao = 900;

    private readonly Mock<IFormaPagamentoCadastroConsulta> _cadastro = new();
    private readonly Mock<ICadastroDocumentoConsulta> _cadastroDocumento = new();
    private readonly Mock<IPeriodosAbertosService> _periodos = new();
    private readonly Mock<IDominioRepository> _dominios = new();
    private readonly Mock<ICaixaBancoRepository> _caixas = new();
    private readonly Mock<IDocumentoRepository> _documentos = new();
    private readonly Mock<IParametroRepository> _parametros = new();
    private readonly Mock<IContextoExecucao> _contexto = new();

    public FormaPagamentoMovTests()
    {
        _contexto.SetupGet(x => x.IdEmpresa).Returns(Empresa);
        _contexto.SetupGet(x => x.IdFilial).Returns(Filial);
        _contexto.SetupGet(x => x.IdUsuario).Returns(Usuario);

        Forma(FDinheiro, "Dinheiro", FormaPagtoTipo.Dinheiro);
        Forma(FChequeCliente, "Cheque Recebido", FormaPagtoTipo.ChequeCliente);
        Forma(FCartaoCredito, "Cartao crédito", FormaPagtoTipo.CartaoCredito, receberDadosFilial: true);
        Forma(FCartaoDebito, "Cartao débito", FormaPagtoTipo.CartaoDebito, receberDadosFilial: true);
        Forma(FChequeEmpresa, "Cheque emitido", FormaPagtoTipo.ChequeEmpresa);
        Forma(FDeposito, "Depósito em conta", FormaPagtoTipo.Deposito);
        Forma(FDeposito2, "Pagamento/Débito em conta", FormaPagtoTipo.Deposito);
        Forma(FCredito, "Crédito a entidade", FormaPagtoTipo.Credito);
        Forma(FCreditoPortador, "Crédido ao portador (Vale)", FormaPagtoTipo.CreditoPortador);
        Forma(FOutros, "Permuta", FormaPagtoTipo.Outros);
        Forma(FAbatimento, "Abatimento devolucao", FormaPagtoTipo.Abatimento);
        Forma(FPix, "Pix", FormaPagtoTipo.PixDinamico, receberDadosFilial: true);
        Forma(FParcelamento, "Crediário", FormaPagtoTipo.ParcelamentoProprio);
        Forma(FFinanceira, "Financeira", FormaPagtoTipo.ParcelamentoFinanceira);

        _cadastro.Setup(x => x.ListarCaixasBancoVinculadosUsuarioAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _periodos.Setup(x => x.ValidarPeriodoAbertoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(PeriodoStatus.NaoAplicavel);
        _periodos.Setup(x => x.RetornarIdCaixaBancoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(CaixaPeriodo);
        _cadastroDocumento.Setup(x => x.ObterRotuloEnumeradoAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync("Dinheiro");
        Parametro(FormaPagamentoMovService.ParametroContaCaixaPadrao, CaixaPadrao.ToString());
        Parametro(FormaPagamentoMovService.ParametroContaBancoPadrao, BancoPadrao.ToString());
    }

    private FormaPagamentoMovService Servico() => new(_cadastro.Object, _cadastroDocumento.Object, _periodos.Object, _dominios.Object,
        _caixas.Object, _documentos.Object, _parametros.Object, _contexto.Object);

    private void Forma(int id, string descricao, FormaPagtoTipo tipo, bool receberDadosFilial = false, bool integracao = false,
        IndicadorParcelaCartaoCredito? indicador = null)
        => _cadastro.Setup(x => x.ObterFormaPagamentoAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FormaPagamentoInfo(id, descricao, tipo, true, integracao, receberDadosFilial, indicador));

    private void FormaFilial(int idForma, int? idInstituicao = null, int? idConta = null)
        => _cadastro.Setup(x => x.ObterFormaPagamentoFilialAsync(idForma, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FormaPagamentoFilialInfo(null, idInstituicao, idConta, false));

    private void InstituicaoFilial(int? idConta, bool contaExiste = true)
        => _cadastro.Setup(x => x.ObterInstituicaoFinanceiraFilialAsync(Instituicao, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InstituicaoFinanceiraFilialInfo(idConta, contaExiste));

    private void Parametro(string nome, string? valor)
        => _parametros.Setup(x => x.GetParametroValorAsync(nome, Empresa, Filial, It.IsAny<CancellationToken>())).ReturnsAsync(valor);

    private void Vinculados(ContaTipo tipo, params int[] caixas)
    {
        Parametro(FormaPagamentoMovService.ParametroVinculaCaixaBancoUsuario, "True");
        _cadastro.Setup(x => x.ListarCaixasBancoVinculadosUsuarioAsync((int)tipo, It.IsAny<CancellationToken>())).ReturnsAsync(caixas);
    }

    private async Task<FormaPagamentoMov> Montar(int idForma, CaixaBancoPadraoForma? padrao = null)
    {
        var forma = new FormaPagamentoMov { CaixaBancoDefault = padrao };
        (await Servico().DefinirFormaPagamentoAsync(forma, idForma)).IsValid.Should().BeTrue();
        return forma;
    }

    // ---- VAL-E5-27 · forma repetida ----------------------------------------------------------------------------

    [Fact]
    public async Task VAL_E5_27_forma_repetida_na_lista_e_recusada()
    {
        var existente = await Montar(FDinheiro);
        var nova = new FormaPagamentoMov();

        var r = await Servico().DefinirFormaPagamentoAsync(nova, FDinheiro, [existente, nova]);

        r.IsValid.Should().BeFalse();
        r.Errors.Single().Mensagem.Should().Be("Esta forma de pagamento já foi informada.");
        nova.IdFormaPagamento.Should().Be(0);
    }

    [Theory]
    [InlineData(FCartaoCredito)]
    [InlineData(FCartaoDebito)]
    [InlineData(FDeposito)]
    public async Task VAL_E5_27_cartao_e_deposito_podem_repetir(int idForma)
    {
        FormaFilial(idForma);
        var existente = await Montar(idForma);
        var nova = new FormaPagamentoMov();

        var r = await Servico().DefinirFormaPagamentoAsync(nova, idForma, [existente, nova]);

        r.IsValid.Should().BeTrue();
        nova.IdFormaPagamento.Should().Be(idForma);
    }

    [Fact]
    public void VAL_E5_27_a_propria_forma_na_lista_nao_conta_como_repetida()
    {
        var forma = new FormaPagamentoMov { IdFormaPagamento = FDinheiro, TipoFormaCadastro = FormaPagtoTipo.Dinheiro };

        FormaPagamentoMovService.ValidarFormaUnica(forma, FDinheiro, [forma]).IsValid.Should().BeTrue();
        FormaPagamentoMovService.ValidarFormaUnica(forma, FDinheiro, null).IsValid.Should().BeTrue();
    }

    // ---- VAL-E5-28 · forma já gravada --------------------------------------------------------------------------

    [Fact]
    public async Task VAL_E5_28_forma_gravada_nao_pode_ser_trocada()
    {
        var forma = await Montar(FDinheiro);
        forma.Persistido = true;

        var r = await Servico().DefinirFormaPagamentoAsync(forma, FOutros);

        r.IsValid.Should().BeFalse();
        r.Errors.Single().Mensagem.Should().Be("NÃO é permitido alterar forma de pagamento após ter sido salvo.");
        forma.IdFormaPagamento.Should().Be(FDinheiro);
    }

    [Fact]
    public async Task VAL_E5_28_forma_gravada_sem_forma_pode_receber_uma()
    {
        var forma = new FormaPagamentoMov { Persistido = true };

        (await Servico().DefinirFormaPagamentoAsync(forma, FOutros)).IsValid.Should().BeTrue();
        forma.IdFormaPagamento.Should().Be(FOutros);
    }

    [Fact]
    public async Task VAL_E5_28_mesma_forma_ou_zero_nao_alteram_nada()
    {
        var forma = await Montar(FOutros);
        var info = forma.FormaInfo;
        forma.Persistido = true;

        (await Servico().DefinirFormaPagamentoAsync(forma, FOutros)).IsValid.Should().BeTrue();
        forma.FormaInfo.Should().BeSameAs(info);

        forma.Persistido = false;
        (await Servico().DefinirFormaPagamentoAsync(forma, 0)).IsValid.Should().BeTrue();
        forma.IdFormaPagamento.Should().Be(FOutros);
    }

    // ---- VAL-E5-29 · tipo recusado pelo processo dono ----------------------------------------------------------

    [Fact]
    public async Task VAL_E5_29_processo_dono_recusa_o_tipo()
    {
        var forma = new FormaPagamentoMov();

        var r = await Servico().DefinirFormaPagamentoAsync(forma, FDinheiro, validarTipoForma: (_, _) => new ValidacaoTipoForma(false));

        r.IsValid.Should().BeFalse();
        r.Errors.Single().Mensagem.Should().Be("A forma pagamento (1 - Dinheiro) do tipo 'Dinheiro' NÃO é válida para esta operação.");
        forma.IdFormaPagamento.Should().Be(0);
    }

    [Fact]
    public async Task VAL_E5_29_mensagem_com_integracao_eletronica_e_info_adicional()
    {
        Forma(FPix, "Pix", FormaPagtoTipo.PixDinamico, integracao: true);
        _cadastroDocumento.Setup(x => x.ObterRotuloEnumeradoAsync((int)FormaPagtoTipo.PixDinamico, It.IsAny<CancellationToken>())).ReturnsAsync("Pix dinâmico");

        var r = await Servico().DefinirFormaPagamentoAsync(new FormaPagamentoMov(), FPix,
            validarTipoForma: (_, _) => new ValidacaoTipoForma(false, "x", "Use outra forma."));

        r.Errors.Single().Mensagem.Should().Be(
            "A forma pagamento (12 - Pix) do tipo 'Pix dinâmico'  com integração eletrônica\r\nNÃO é válida para esta operação.\r\nUse outra forma.");
    }

    [Fact]
    public async Task VAL_E5_29_info_adicional_so_entra_com_InfoValidate()
    {
        var r = await Servico().DefinirFormaPagamentoAsync(new FormaPagamentoMov(), FDinheiro,
            validarTipoForma: (_, _) => new ValidacaoTipoForma(false, null, "não aparece"));

        r.Errors.Single().Mensagem.Should().NotContain("não aparece");
    }

    [Fact]
    public async Task VAL_E5_29_processo_dono_aceita_o_tipo()
    {
        FormaPagamentoMov? recebida = null;
        var forma = new FormaPagamentoMov();

        var r = await Servico().DefinirFormaPagamentoAsync(forma, FOutros, validarTipoForma: (f, fp) =>
        {
            recebida = f;
            fp.Tipo.Should().Be(FormaPagtoTipo.Outros);
            return new ValidacaoTipoForma(true);
        });

        r.IsValid.Should().BeTrue();
        recebida.Should().BeSameAs(forma);
    }

    // ---- VAL-E5-30 · troco em dinheiro -------------------------------------------------------------------------

    [Fact]
    public async Task VAL_E5_30_troco_exige_forma_dinheiro_cadastrada()
    {
        var r = await Servico().CriarTrocoDinheiroAsync();

        r.IsSuccess.Should().BeFalse();
        r.Errors.Single().Mensagem.Should().Be("A forma de pagamento 'Dinheiro' deve estar cadastrada. Verifique.");
    }

    [Fact]
    public async Task VAL_E5_30_troco_usa_a_forma_dinheiro_e_o_caixa_do_dinheiro()
    {
        _cadastro.Setup(x => x.ObterFormaPagamentoDoTipoAsync(FormaPagtoTipo.Dinheiro, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FormaPagamentoInfo(FDinheiro, "Dinheiro", FormaPagtoTipo.Dinheiro, true, false, false, null));
        _periodos.Setup(x => x.ValidarPeriodoAbertoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(PeriodoStatus.Aberto);

        var r = await Servico().CriarTrocoDinheiroAsync();

        r.IsSuccess.Should().BeTrue();
        r.Value!.IdFormaPagamento.Should().Be(FDinheiro);
        r.Value.FormaTipo.Should().Be(FormaPagtoTipo.Dinheiro);
        r.Value.FormaInfo.Should().BeOfType<FormaMovInfoDinheiro>().Which.IdCaixaBanco.Should().Be(CaixaPeriodo);
    }

    // ---- CALC-E5-09 · valor do troco (comportamento; golden na E5-T05) ------------------------------------------

    [Theory]
    [InlineData(null, 100.0, 0.0, 0.0)]       // controlador não é liquidação
    [InlineData(100.0, 100.0, 0.0, 0.0)]      // v = 0
    [InlineData(90.0, 100.0, 0.0, 0.0)]       // v < 0
    [InlineData(150.0, 100.0, 0.0, 50.0)]
    [InlineData(150.0, 100.0, 20.0, 30.0)]    // menos o que já está nas outras formas do troco
    public void CALC_E5_09_valor_do_troco(double? formas, double liquidacao, double troco, double esperado)
        => FormaPagamentoMovCalculo.CalcularValorTroco(formas is null ? null : (decimal)formas.Value, (decimal)liquidacao, (decimal)troco)
            .Should().Be((decimal)esperado);

    // ---- CALC-E5-11 · DefinirValor (limite ao disponível) -------------------------------------------------------

    [Theory]
    [InlineData(false, 0.0, 80.0, 80.0)]     // sem limite
    [InlineData(true, 0.0, 80.0, 0.0)]       // disponível <= 0
    [InlineData(true, -5.0, 80.0, 0.0)]
    [InlineData(true, 50.0, 80.0, 50.0)]     // acima do disponível
    [InlineData(true, 50.0, 30.0, 30.0)]
    public void CALC_E5_11_define_valor_limitado_ao_disponivel(bool limitar, double disponivel, double valor, double esperado)
    {
        var info = new FormaMovInfoOutros { LimitarValorDisponivel = limitar, ValorDisponivel = (decimal)disponivel };

        FormaPagamentoMovCalculo.DefinirValor(info, (decimal)valor).Should().Be((decimal)esperado);
    }

    [Fact]
    public void CALC_E5_11_credito_em_troco_nao_limita()
    {
        var info = new FormaMovInfoCredito { TipoEntrada = ModoEntrada.Troco, LimitarValorDisponivel = true, ValorDisponivel = 10m };

        FormaPagamentoMovCalculo.DefinirValor(info, 80m).Should().Be(80m);
        info.LimitarValorDisponivel.Should().BeFalse();
    }

    [Fact]
    public void Valor_sem_dados_da_forma_e_zero_e_o_setter_nao_altera()
    {
        var forma = new FormaPagamentoMov { ValorInformado = 7m };

        FormaPagamentoMovCalculo.Valor(forma).Should().Be(0m);
        FormaPagamentoMovCalculo.DefinirValor(forma, 50m);
        forma.ValorInformado.Should().Be(7m);
    }

    [Fact]
    public async Task OP_E5_19_trocar_a_forma_zera_o_valor()
    {
        var forma = await Montar(FOutros);
        FormaPagamentoMovCalculo.DefinirValor(forma, 120m);
        FormaPagamentoMovCalculo.Valor(forma).Should().Be(120m);

        (await Servico().DefinirFormaPagamentoAsync(forma, FFinanceira)).IsValid.Should().BeTrue();

        FormaPagamentoMovCalculo.Valor(forma).Should().Be(0m);
        forma.FormaInfo.Should().BeOfType<FormaMovInfoFinanceira>();
    }

    // ---- OP-E5-19 · dados por tipo -----------------------------------------------------------------------------

    [Theory]
    [InlineData(FDinheiro, typeof(FormaMovInfoDinheiro))]
    [InlineData(FDeposito, typeof(FormaMovInfoDeposito))]
    [InlineData(FChequeEmpresa, typeof(FormaMovInfoChequeEmpresa))]
    [InlineData(FChequeCliente, typeof(FormaMovInfoChequeCliente))]
    [InlineData(FCartaoCredito, typeof(FormaMovInfoCartao))]
    [InlineData(FCartaoDebito, typeof(FormaMovInfoCartao))]
    [InlineData(FPix, typeof(FormaMovInfoPix))]
    [InlineData(FCredito, typeof(FormaMovInfoCredito))]
    [InlineData(FAbatimento, typeof(FormaMovInfoAbatimento))]
    [InlineData(FCreditoPortador, typeof(FormaMovInfoOutros))]
    [InlineData(FOutros, typeof(FormaMovInfoOutros))]
    [InlineData(FParcelamento, typeof(FormaMovInfoCrediario))]
    [InlineData(FFinanceira, typeof(FormaMovInfoFinanceira))]
    public async Task OP_E5_19_cria_os_dados_do_tipo_da_forma(int idForma, Type esperado)
    {
        var forma = await Montar(idForma);

        forma.FormaInfo.Should().BeOfType(esperado);
        forma.IdFormaPagamento.Should().Be(idForma);
        forma.FormaAtiva.Should().BeTrue();
    }

    [Fact]
    public async Task OP_E5_19_forma_sem_cadastro_e_parcelamento_proprio()
    {
        var forma = await Montar(999);

        forma.FormaTipo.Should().Be(FormaPagtoTipo.ParcelamentoProprio);     // Q8
        forma.FormaDescricao.Should().BeEmpty();
        forma.FormaInfo.Should().BeOfType<FormaMovInfoCrediario>();
    }

    [Fact]
    public async Task OP_E5_19_SetFormaPagamento_zera_o_valor_dos_cheques()
    {
        var cheque = new FormaPagamentoMov();
        await Servico().SetFormaPagamentoAsync(cheque, FChequeCliente, 70m, zerarValorFormaPagto: true);
        cheque.ValorInformado.Should().Be(0m);

        var outros = new FormaPagamentoMov();
        await Servico().SetFormaPagamentoAsync(outros, FOutros, 70m, zerarValorFormaPagto: true);
        outros.ValorInformado.Should().Be(70m);
        outros.FormaInfo.Should().BeOfType<FormaMovInfoOutros>();

        var semZerar = new FormaPagamentoMov();
        await Servico().SetFormaPagamentoAsync(semZerar, FChequeEmpresa, 70m, zerarValorFormaPagto: false);
        semZerar.ValorInformado.Should().Be(70m);
    }

    [Fact]
    public async Task OP_E5_19_SetFormaPagamentoDinheiroCaixa_usa_o_caixa_informado()
    {
        var forma = new FormaPagamentoMov();

        await Servico().SetFormaPagamentoDinheiroCaixaAsync(forma, FDinheiro, 77, 15m);

        forma.FormaInfo.Should().BeOfType<FormaMovInfoDinheiro>().Which.IdCaixaBanco.Should().Be(77);
        forma.ValorInformado.Should().Be(15m);
        _periodos.Verify(x => x.ValidarPeriodoAbertoAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task OP_E5_19_Assimilar_copia_forma_valor_e_os_mesmos_dados()
    {
        var origem = await Montar(FChequeCliente);
        ((FormaMovInfoCheque)origem.FormaInfo!).Cheques.Add(new ChequeForma { Valor = 40m });
        var destino = new FormaPagamentoMov();

        FormaPagamentoMovService.Assimilar(destino, origem);

        destino.IdFormaPagamento.Should().Be(FChequeCliente);
        destino.ValorInformado.Should().Be(40m);
        destino.FormaInfo.Should().BeSameAs(origem.FormaInfo);
    }

    // ---- OP-E5-20 · caixa do dinheiro --------------------------------------------------------------------------

    [Fact]
    public async Task OP_E5_20_periodo_aberto_usa_o_caixa_do_periodo()
    {
        _periodos.Setup(x => x.ValidarPeriodoAbertoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(PeriodoStatus.Aberto);

        var forma = await Montar(FDinheiro, new CaixaBancoPadraoForma(CaixaDefault, ContaTipo.Caixa));

        ((FormaMovInfoDinheiro)forma.FormaInfo!).IdCaixaBanco.Should().Be(CaixaPeriodo);
    }

    [Fact]
    public async Task OP_E5_20_periodo_fechado_usa_o_caixa_do_dominio_do_usuario()
    {
        _periodos.Setup(x => x.ValidarPeriodoAbertoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(PeriodoStatus.Fechado);
        _dominios.Setup(x => x.ObterDominioDoUsuarioAsync(Usuario, Filial, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DominioEntidade { IdCaixaBanco = CaixaDominio });

        var forma = await Montar(FDinheiro, new CaixaBancoPadraoForma(CaixaDefault, ContaTipo.Caixa));

        ((FormaMovInfoDinheiro)forma.FormaInfo!).IdCaixaBanco.Should().Be(CaixaDominio);
    }

    [Fact]
    public async Task OP_E5_20_periodo_fechado_sem_dominio_usa_o_caixa_padrao_da_forma()
    {
        _periodos.Setup(x => x.ValidarPeriodoAbertoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(PeriodoStatus.Fechado);

        var forma = await Montar(FDinheiro, new CaixaBancoPadraoForma(CaixaDefault, ContaTipo.Caixa));

        ((FormaMovInfoDinheiro)forma.FormaInfo!).IdCaixaBanco.Should().Be(CaixaDefault);
    }

    [Fact]
    public async Task OP_E5_20_sem_periodo_nem_padrao_usa_o_parametro_ContaCaixaPadrao()
    {
        var forma = await Montar(FDinheiro);

        ((FormaMovInfoDinheiro)forma.FormaInfo!).IdCaixaBanco.Should().Be(CaixaPadrao);
    }

    [Theory]
    [InlineData(new int[0], CaixaPadrao)]                  // nenhum vinculado → o padrão
    [InlineData(new[] { 8 }, 8)]                           // um → ele
    [InlineData(new[] { 8, CaixaPadrao }, CaixaPadrao)]    // vários com o padrão → o padrão
    [InlineData(new[] { 8, 9 }, 0)]                        // vários sem o padrão → 0
    public async Task OP_E5_20_caixa_vinculado_ao_usuario(int[] vinculados, int esperado)
    {
        Vinculados(ContaTipo.Caixa, vinculados);

        var forma = await Montar(FDinheiro);

        ((FormaMovInfoDinheiro)forma.FormaInfo!).IdCaixaBanco.Should().Be(esperado);
    }

    // ---- OP-E5-21 · conta do depósito --------------------------------------------------------------------------

    [Fact]
    public async Task OP_E5_21_deposito_usa_o_caixa_banco_padrao_da_forma()
    {
        var forma = await Montar(FDeposito, new CaixaBancoPadraoForma(CaixaDefault, ContaTipo.Caixa));

        ((FormaMovInfoDeposito)forma.FormaInfo!).IdCaixaBanco.Should().Be(CaixaDefault);
    }

    [Fact]
    public async Task OP_E5_21_deposito_sem_dados_da_filial_usa_o_parametro_ContaBancoPadrao()
    {
        FormaFilial(FDeposito, idConta: ContaForma);

        var forma = await Montar(FDeposito);

        ((FormaMovInfoDeposito)forma.FormaInfo!).IdCaixaBanco.Should().Be(BancoPadrao);
    }

    [Fact]
    public async Task OP_E5_21_deposito_com_dados_da_filial_usa_a_conta_da_forma()
    {
        Forma(FDeposito, "Depósito em conta", FormaPagtoTipo.Deposito, receberDadosFilial: true);
        FormaFilial(FDeposito, idInstituicao: Instituicao, idConta: ContaForma);

        var forma = await Montar(FDeposito);

        ((FormaMovInfoDeposito)forma.FormaInfo!).IdCaixaBanco.Should().Be(ContaForma);
    }

    [Fact]
    public async Task OP_E5_21_deposito_sem_conta_na_forma_usa_a_conta_da_instituicao_na_filial()
    {
        Forma(FDeposito, "Depósito em conta", FormaPagtoTipo.Deposito, receberDadosFilial: true);
        FormaFilial(FDeposito, idInstituicao: Instituicao);
        InstituicaoFilial(ContaInstituicao);

        var forma = await Montar(FDeposito);

        ((FormaMovInfoDeposito)forma.FormaInfo!).IdCaixaBanco.Should().Be(ContaInstituicao);
    }

    [Fact]
    public async Task OP_E5_21_deposito_com_instituicao_sem_conta_usa_o_parametro()
    {
        Forma(FDeposito, "Depósito em conta", FormaPagtoTipo.Deposito, receberDadosFilial: true);
        FormaFilial(FDeposito, idInstituicao: Instituicao);

        var forma = await Montar(FDeposito);

        ((FormaMovInfoDeposito)forma.FormaInfo!).IdCaixaBanco.Should().Be(BancoPadrao);
    }

    [Fact]
    public async Task OP_E5_21_deposito_aplica_o_vinculo_do_usuario_com_conta_banco()
    {
        Vinculados(ContaTipo.Banco, 61);

        var forma = await Montar(FDeposito);

        ((FormaMovInfoDeposito)forma.FormaInfo!).IdCaixaBanco.Should().Be(61);
        _cadastro.Verify(x => x.ListarCaixasBancoVinculadosUsuarioAsync((int)ContaTipo.Banco, It.IsAny<CancellationToken>()), Times.Once);
    }

    // ---- OP-E5-22 · conta do PIX -------------------------------------------------------------------------------

    [Fact]
    public async Task OP_E5_22_pix_usa_o_padrao_da_forma_quando_e_banco()
    {
        FormaFilial(FPix, idInstituicao: Instituicao);

        var forma = await Montar(FPix, new CaixaBancoPadraoForma(CaixaDefault, ContaTipo.Banco));

        var info = (FormaMovInfoPix)forma.FormaInfo!;
        info.IdCaixaBanco.Should().Be(CaixaDefault);
        info.IdInstituicaoFinanceira.Should().Be(Instituicao);
        info.FormaTipo.Should().Be(FormaPagtoTipo.PixDinamico);
        info.Tipo.Should().Be(TipoPix.Dinamico);
    }

    [Fact]
    public async Task OP_E5_22_pix_ignora_o_padrao_caixa_e_usa_a_conta_da_instituicao()
    {
        FormaFilial(FPix, idInstituicao: Instituicao);
        InstituicaoFilial(ContaInstituicao);

        var forma = await Montar(FPix, new CaixaBancoPadraoForma(CaixaDefault, ContaTipo.Caixa));

        ((FormaMovInfoPix)forma.FormaInfo!).IdCaixaBanco.Should().Be(ContaInstituicao);
    }

    [Fact]
    public async Task OP_E5_22_pix_sem_conta_bancaria_existente_usa_o_parametro_com_vinculo()
    {
        FormaFilial(FPix, idInstituicao: Instituicao);
        InstituicaoFilial(ContaInstituicao, contaExiste: false);
        Vinculados(ContaTipo.Banco, 8, BancoPadrao);

        var forma = await Montar(FPix);

        ((FormaMovInfoPix)forma.FormaInfo!).IdCaixaBanco.Should().Be(BancoPadrao);
    }

    [Fact]
    public async Task OP_E5_22_pix_sem_a_forma_na_filial_fica_sem_instituicao()
    {
        var forma = await Montar(FPix);

        var info = (FormaMovInfoPix)forma.FormaInfo!;
        info.IdInstituicaoFinanceira.Should().Be(0);
        info.IdCaixaBanco.Should().Be(BancoPadrao);
    }

    [Fact]
    public void OP_E5_22_pix_estatico()
        => new FormaMovInfoPix { FormaTipo = FormaPagtoTipo.PixEstatico }.Tipo.Should().Be(TipoPix.Estatico);

    // ---- OP-E5-23 · dados do cartão ----------------------------------------------------------------------------

    [Fact]
    public async Task OP_E5_23_cartao_monta_parcela_tipo_indicador_e_instituicao()
    {
        Forma(FCartaoCredito, "Cartao crédito", FormaPagtoTipo.CartaoCredito, receberDadosFilial: true, integracao: true,
            indicador: IndicadorParcelaCartaoCredito.TEF);
        FormaFilial(FCartaoCredito, idInstituicao: Instituicao);

        var forma = await Montar(FCartaoCredito);

        var info = (FormaMovInfoCartao)forma.FormaInfo!;
        info.NumeroParcelas.Should().Be(1);
        info.FormaTipo.Should().Be(FormaPagtoTipo.CartaoCredito);
        info.Tipo.Should().Be(TipoCartao.Credito);
        info.UsaIntegracaoEletronica.Should().BeTrue();
        info.IdIndicadorParcelaCartaoCredito.Should().Be(IndicadorParcelaCartaoCredito.TEF);
        info.IdInstituicaoFinanceiraFiscal.Should().Be(Instituicao);
    }

    [Fact]
    public void OP_E5_23_Q9_cartao_de_debito_forca_uma_parcela_no_setter()
    {
        var info = new FormaMovInfoCartao { NumeroParcelas = 3 };

        info.FormaTipo = FormaPagtoTipo.CartaoCredito;
        info.NumeroParcelas.Should().Be(3);

        info.FormaTipo = FormaPagtoTipo.CartaoDebito;
        info.NumeroParcelas.Should().Be(1);
        info.Tipo.Should().Be(TipoCartao.Debito);
    }

    [Fact]
    public void OP_E5_23_a_montagem_atribui_o_tipo_sem_a_regra_do_debito()
    {
        var info = new FormaMovInfoCartao { NumeroParcelas = 3 };

        info.AtribuirFormaTipo(FormaPagtoTipo.CartaoDebito);

        info.NumeroParcelas.Should().Be(3);
    }

    // ---- OP-E5-24 · crédito, abatimento e cheques --------------------------------------------------------------

    [Theory]
    [InlineData(PagarReceberTipo.Receber, 6)]
    [InlineData(PagarReceberTipo.Pagar, 5)]
    public async Task OP_E5_24_credito_disponivel_e_o_saldo_atual_da_entidade(PagarReceberTipo pagarReceber, int tipoEntidade)
    {
        _cadastro.Setup(x => x.ObterSaldoAtualEntidadeAsync(70, tipoEntidade, DateTime.Today, It.IsAny<CancellationToken>())).ReturnsAsync(35m);
        var info = new FormaMovInfoCredito { PagarReceber = pagarReceber };

        await Servico().DefinirEntidadeCreditoAsync(info, 70);

        info.IdEntidade.Should().Be(70);
        info.ValorDisponivel.Should().Be(35m);
        info.LimitarValorDisponivel.Should().BeTrue();
        FormaPagamentoMovCalculo.DefinirValor(info, 100m).Should().Be(35m);
    }

    [Fact]
    public async Task OP_E5_24_credito_sem_entidade_tem_disponivel_zero_com_limite()
    {
        var info = new FormaMovInfoCredito();

        await Servico().DefinirEntidadeCreditoAsync(info, 0);

        info.ValorDisponivel.Should().Be(0m);
        info.LimitarValorDisponivel.Should().BeTrue();
        FormaPagamentoMovCalculo.DefinirValor(info, 10m).Should().Be(0m);
    }

    [Theory]
    [InlineData(100.0, 30.0, 20.0, 50.0)]
    [InlineData(100.0, null, null, 100.0)]
    [InlineData(10.555, 0.0, 0.0, 10.56)]
    public async Task OP_E5_24_CALC_E5_10_abatimento_disponivel_e_o_pendente_do_documento(double valor, double? liquidado, double? cancelado, double esperado)
    {
        _documentos.Setup(x => x.ObterAsync(80, Filial, It.IsAny<CancellationToken>())).ReturnsAsync(new Documento
        {
            Valor = (decimal)valor,
            ValorLiquidado = liquidado is null ? null : (decimal)liquidado.Value,
            ValorCancelado = cancelado is null ? null : (decimal)cancelado.Value,
        });
        var info = new FormaMovInfoAbatimento();

        await Servico().DefinirDocumentoAbatimentoAsync(info, 80);

        info.ValorDisponivel.Should().Be((decimal)esperado);
        info.LimitarValorDisponivel.Should().BeTrue();
    }

    [Fact]
    public async Task OP_E5_24_abatimento_sem_documento_tem_disponivel_zero()
    {
        var info = new FormaMovInfoAbatimento();

        await Servico().DefinirDocumentoAbatimentoAsync(info, 81);

        info.ValorDisponivel.Should().Be(0m);
        info.LimitarValorDisponivel.Should().BeTrue();
    }

    [Fact]
    public async Task OP_E5_24_cheques_valor_e_o_total_dos_cheques_e_o_setter_zera()
    {
        var forma = await Montar(FChequeEmpresa);
        FormaPagamentoMovCalculo.DefinirValor(forma, 90m);
        forma.ValorInformado.Should().Be(0m);

        var info = (FormaMovInfoCheque)forma.FormaInfo!;
        info.Cheques.Add(new ChequeForma { Valor = 30m });
        info.Cheques.Add(new ChequeForma { Valor = 12.5m });

        FormaPagamentoMovCalculo.Valor(forma).Should().Be(42.5m);
    }

    [Fact]
    public async Task SetValorDefaultFormaPagto_regras_por_tipo()
    {
        var cheque = await Montar(FChequeCliente);
        FormaPagamentoMovCalculo.SetValorDefaultFormaPagto(cheque, 50m);
        cheque.ValorInformado.Should().Be(0m);

        var credito = await Montar(FCredito);
        FormaPagamentoMovCalculo.SetValorDefaultFormaPagto(credito, 50m);
        credito.ValorInformado.Should().Be(0m);                 // sem disponível, não recebe

        FormaPagamentoMovService.DefinirDisponivel(credito.FormaInfo!, 20m);
        FormaPagamentoMovCalculo.SetValorDefaultFormaPagto(credito, 50m);
        credito.ValorInformado.Should().Be(20m);

        var outros = await Montar(FOutros);
        FormaPagamentoMovCalculo.SetValorDefaultFormaPagto(outros, 50m);
        outros.ValorInformado.Should().Be(50m);
    }

    [Fact]
    public async Task Total_e_ChequesRecebido_da_lista()
    {
        var outros = await Montar(FOutros);
        FormaPagamentoMovCalculo.DefinirValor(outros, 10m);
        var recebido = await Montar(FChequeCliente);
        ((FormaMovInfoCheque)recebido.FormaInfo!).Cheques.Add(new ChequeForma { Numero = 1, Valor = 5m });
        var emitido = await Montar(FChequeEmpresa);
        ((FormaMovInfoCheque)emitido.FormaInfo!).Cheques.Add(new ChequeForma { Numero = 2, Valor = 7m });

        FormaPagamentoMovCalculo.Total([outros, recebido, emitido]).Should().Be(22m);
        FormaPagamentoMovCalculo.ChequesRecebido([outros, recebido, emitido]).Select(c => c.Numero).Should().Equal(1);
    }

    // ---- VAL-E5-31 · texto da coluna Info ----------------------------------------------------------------------

    [Fact]
    public async Task VAL_E5_31_dinheiro_mostra_o_caixa_e_o_disponivel()
    {
        _caixas.Setup(x => x.ObterAsync(CaixaPadrao, Filial, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CaixaBanco { IdCaixaBanco = CaixaPadrao, IdFilial = Filial, Descricao = "Caixa geral" });
        var forma = await Montar(FDinheiro);

        (await Servico().RetornarInfoAsync(forma)).Should().Be("30 - Caixa geral");

        FormaPagamentoMovService.DefinirDisponivel(forma.FormaInfo!, 1234.5m);
        (await Servico().RetornarInfoAsync(forma)).Should().Be("30 - Caixa geral (Disponível R$ 1.234,50)");

        FormaPagamentoMovService.DefinirDisponivel(forma.FormaInfo!, 0m);
        (await Servico().RetornarInfoAsync(forma)).Should().Be("30 - Caixa geral (Não há valor disponível para esta forma)");
    }

    [Fact]
    public async Task VAL_E5_31_pix_sem_caixa_cadastrado_mostra_so_o_disponivel()
    {
        var forma = await Montar(FPix);

        (await Servico().RetornarInfoAsync(forma)).Should().BeEmpty();

        FormaPagamentoMovService.DefinirDisponivel(forma.FormaInfo!, 5m);
        (await Servico().RetornarInfoAsync(forma)).Should().Be(" (Disponível R$ 5,00)");
    }

    [Fact]
    public async Task VAL_E5_31_credito_e_abatimento()
    {
        var credito = await Montar(FCredito);
        (await Servico().RetornarInfoAsync(credito)).Should().BeEmpty();
        FormaPagamentoMovService.DefinirDisponivel(credito.FormaInfo!, 0m);
        (await Servico().RetornarInfoAsync(credito)).Should().BeEmpty();
        FormaPagamentoMovService.DefinirDisponivel(credito.FormaInfo!, 8m);
        (await Servico().RetornarInfoAsync(credito)).Should().Be("Disponível R$ 8,00");

        var abatimento = await Montar(FAbatimento);
        (await Servico().RetornarInfoAsync(abatimento)).Should().Be("Não há saldo para abatimento");
        FormaPagamentoMovService.DefinirDisponivel(abatimento.FormaInfo!, 3m);
        (await Servico().RetornarInfoAsync(abatimento)).Should().Be("Disponível R$ 3,00");
    }

    [Fact]
    public async Task VAL_E5_31_cartao_mostra_autorizacao_parcelas_e_bandeira()
    {
        _cadastro.Setup(x => x.ObterDescricaoBandeiraCartaoAsync(2, It.IsAny<CancellationToken>())).ReturnsAsync("VISA");
        var forma = await Montar(FCartaoCredito);
        var info = (FormaMovInfoCartao)forma.FormaInfo!;

        (await Servico().RetornarInfoAsync(forma)).Should().Be("1X");

        info.NumeroParcelas = 3;
        info.NumeroAutorizacaoCartao = "A1";
        info.IdBandeiraCartao = 2;
        (await Servico().RetornarInfoAsync(forma)).Should().Be("A1 3X VISA");
    }

    [Fact]
    public async Task VAL_E5_31_cheques_nenhum_um_e_varios()
    {
        _cadastro.Setup(x => x.ObterDescricaoBancoAsync(341, It.IsAny<CancellationToken>())).ReturnsAsync("Itaú");
        var vencimento = new DateTime(2026, 12, 30);

        var recebido = await Montar(FChequeCliente);
        var cheques = ((FormaMovInfoCheque)recebido.FormaInfo!).Cheques;
        (await Servico().RetornarInfoAsync(recebido)).Should().Be("Nenhum cheque digitado");
        cheques.Add(new ChequeForma { Numero = 123, IdBanco = 341, Agencia = "0001", DataVencimento = vencimento });
        (await Servico().RetornarInfoAsync(recebido)).Should().Be("Cheque 123 do banco Itaú, agência 0001, vencimento 30/12/2026");
        cheques.Add(new ChequeForma { Numero = 124 });
        (await Servico().RetornarInfoAsync(recebido)).Should().Be("2 cheques informados");

        var emitido = await Montar(FChequeEmpresa);
        ((FormaMovInfoCheque)emitido.FormaInfo!).Cheques.Add(new ChequeForma { Numero = 9, IdBanco = 341, Agencia = "0002", DataVencimento = vencimento });
        (await Servico().RetornarInfoAsync(emitido)).Should().Be("Cheque 9 do banco Itaú, agência 0002, vencimento 30/12/2026 00:00:00");
    }

    [Fact]
    public async Task VAL_E5_31_formas_sem_dados_proprios()
    {
        (await Servico().RetornarInfoAsync(new FormaPagamentoMov())).Should().BeEmpty();
        (await Servico().RetornarInfoAsync(await Montar(FOutros))).Should().BeNull();
        (await Servico().RetornarInfoAsync(await Montar(FParcelamento))).Should().BeNull();
        (await Servico().RetornarInfoAsync(await Montar(FFinanceira))).Should().BeNull();
    }
}
