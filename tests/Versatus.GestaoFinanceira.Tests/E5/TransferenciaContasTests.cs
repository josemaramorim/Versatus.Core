using FluentAssertions;
using Moq;
using Versatus.Framework.Context;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.Bancos;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E5;

/// <summary>
/// E5-T04d1 — validações de servidor da transferência entre contas (FTransferenciaContas): execução (VAL-E5-63..66,
/// 68), contas por ação e lado (VAL-E5-71..77, com VAL-E3-10), operações (VAL-E5-78..83) e confirmação (VAL-E5-69,
/// 70). Contas, operações e período simulados.
/// </summary>
public sealed class TransferenciaContasTests
{
    private const int Filial = 10;

    // Contas: caixas Normal e Cofre, bancos conta corrente (com e sem investimento vinculado) e investimento.
    private const int CaixaNormal = 1, CaixaNormal2 = 2, Cofre = 3, BancoCc = 4, BancoCc2 = 5, BancoComInvest = 6, Investimento = 7;

    // Operações: caixa, banco sem e com "Conta investimento", e uma de outro tipo.
    private const int OpCaixa = 100, OpBanco = 200, OpBancoInvest = 201, OpReceber = 300;

    private readonly Mock<ICaixaBancoRepository> _caixas = new();
    private readonly Mock<IContaBancariaRepository> _contas = new();
    private readonly Mock<ICaixaBancoService> _caixaService = new();
    private readonly Mock<IMovimentoCadastroConsulta> _cadastro = new();
    private readonly Mock<IPeriodosAbertosService> _periodos = new();
    private readonly Mock<IContextoExecucao> _contexto = new();

    public TransferenciaContasTests()
    {
        _contexto.SetupGet(x => x.IdFilial).Returns(Filial);
        _periodos.Setup(x => x.ValidarPeriodoAbertoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(PeriodoStatus.NaoAplicavel);
        _caixaService.Setup(x => x.ValidarCaixaPeriodoAsync(It.IsAny<CaixaBanco>(), It.IsAny<CancellationToken>())).ReturnsAsync(ValidationResult.Ok());

        Caixa(CaixaNormal, TipoContaCaixa.Normal);
        Caixa(CaixaNormal2, TipoContaCaixa.Normal);
        Caixa(Cofre, TipoContaCaixa.Cofre);
        Banco(BancoCc, TipoContaBancaria.ContaCorrente);
        Banco(BancoCc2, TipoContaBancaria.ContaCorrente);
        Banco(BancoComInvest, TipoContaBancaria.ContaCorrente);
        Banco(Investimento, TipoContaBancaria.Investimento);
        _contas.Setup(x => x.PossuiContaVinculadaAsync(BancoComInvest, Filial, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        Operacao(OpCaixa, OperacaoTipo.Caixa, false);
        Operacao(OpBanco, OperacaoTipo.Banco, false);
        Operacao(OpBancoInvest, OperacaoTipo.Banco, true);
        Operacao(OpReceber, OperacaoTipo.Receber, false);
    }

    private TransferenciaContasService Servico() => new(_caixas.Object, _contas.Object, _caixaService.Object, _cadastro.Object,
        _periodos.Object, _contexto.Object);

    private void Caixa(int id, TipoContaCaixa tipo)
        => _caixas.Setup(x => x.ObterAsync(id, Filial, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CaixaBanco { IdCaixaBanco = id, IdFilial = Filial, TipoConta = ContaTipo.Caixa, TipoContaCaixa = tipo });

    private void Banco(int id, TipoContaBancaria tipo)
    {
        _caixas.Setup(x => x.ObterAsync(id, Filial, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CaixaBanco { IdCaixaBanco = id, IdFilial = Filial, TipoConta = ContaTipo.Banco });
        _contas.Setup(x => x.ObterAsync(id, Filial, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ContaBancaria { IdCaixaBanco = id, IdFilial = Filial, ContaBancariaTipo = tipo });
    }

    private void Operacao(int id, OperacaoTipo tipo, bool contaInvestimento)
        => _cadastro.Setup(x => x.ObterOperacaoAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OperacaoMovimentoInfo(id, (int)tipo, true, null, null, false, null, null, false, false, contaInvestimento, false, false));

    private static string? Mensagem(ValidationResult r) => r.IsValid ? null : r.Errors.Single().Mensagem;

    private static readonly DateTime Hoje = DateTime.Today;

    private static PedidoTransferencia Pedido(AcaoTransferencia acao, int origem, int opOrigem, int destino, int opDestino, string? historico = "Transf.")
        => new(acao, Hoje, 100m, origem, opOrigem, destino, opDestino, historico);

    // ---- Pedido completo válido para cada ação (§2.1) ---------------------------------------------------------

    public static TheoryData<AcaoTransferencia, int, int, int, int> AcoesValidas => new()
    {
        { AcaoTransferencia.Caixas, CaixaNormal, OpCaixa, CaixaNormal2, OpCaixa },
        { AcaoTransferencia.Contas, BancoCc, OpBanco, BancoCc2, OpBanco },
        { AcaoTransferencia.Deposito, CaixaNormal, OpCaixa, BancoCc, OpBanco },
        { AcaoTransferencia.Saque, BancoCc, OpBanco, CaixaNormal, OpCaixa },
        { AcaoTransferencia.CaixaCofre, CaixaNormal, OpCaixa, Cofre, OpCaixa },
        { AcaoTransferencia.CofreCaixa, Cofre, OpCaixa, CaixaNormal, OpCaixa },
        { AcaoTransferencia.AplicacaoContaInvestimento, BancoComInvest, OpBanco, Investimento, OpBancoInvest },
        { AcaoTransferencia.ResgateContaInvestimento, Investimento, OpBancoInvest, BancoCc, OpBanco },
    };

    [Theory]
    [MemberData(nameof(AcoesValidas))]
    public async Task Pedido_valido_por_acao(AcaoTransferencia acao, int origem, int opOrigem, int destino, int opDestino)
        => (await Servico().ValidarAsync(Pedido(acao, origem, opOrigem, destino, opDestino))).IsValid.Should().BeTrue();

    // ---- Execução (VAL-E5-63..66, 68) -------------------------------------------------------------------------

    [Fact]
    public async Task VAL_E5_63_acao_obrigatoria()
    {
        var r = await Servico().ValidarExecucaoAsync(null, Hoje, 10m);

        Mensagem(r).Should().Be("Deve ser selecionado a ação da transferência.");
        r.Errors.Single().Campo.Should().Be("Acao");
        Mensagem(await Servico().ValidarExecucaoAsync((AcaoTransferencia)0, Hoje, 10m)).Should().Be("Deve ser selecionado a ação da transferência.");
    }

    [Fact]
    public async Task VAL_E5_64_entre_caixas_recusada_com_dominio_aberto()
    {
        _periodos.Setup(x => x.ValidarPeriodoAbertoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(PeriodoStatus.Aberto);

        Mensagem(await Servico().ValidarExecucaoAsync(AcaoTransferencia.Caixas, Hoje, 10m))
            .Should().Be("Para a 'transferência entre caixas' que trabalha com domínio financeiro, este processo não é permitido.");
        (await Servico().ValidarExecucaoAsync(AcaoTransferencia.Deposito, Hoje, 10m)).IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task VAL_E5_65_data_obrigatoria()
    {
        Mensagem(await Servico().ValidarExecucaoAsync(AcaoTransferencia.Contas, null, 10m)).Should().Be("Deve ser informado a data para transferência.");
        Mensagem(await Servico().ValidarExecucaoAsync(AcaoTransferencia.Contas, DateTime.MinValue, 10m)).Should().Be("Deve ser informado a data para transferência.");
    }

    [Theory]
    [InlineData(AcaoTransferencia.Caixas)]
    [InlineData(AcaoTransferencia.Saque)]
    [InlineData(AcaoTransferencia.Deposito)]
    [InlineData(AcaoTransferencia.CaixaCofre)]
    [InlineData(AcaoTransferencia.CofreCaixa)]
    public async Task VAL_E5_66_data_futura_recusada_nas_acoes_de_caixa(AcaoTransferencia acao)
    {
        var amanha = Hoje.AddDays(1);

        Mensagem(await Servico().ValidarExecucaoAsync(acao, amanha, 10m))
            .Should().Be($"A data movimento '{amanha:dd/MM/yyyy}' deve ser menor ou igual a data atual ({Hoje:dd/MM/yyyy}).");
    }

    [Theory]
    [InlineData(AcaoTransferencia.Contas)]
    [InlineData(AcaoTransferencia.AplicacaoContaInvestimento)]
    [InlineData(AcaoTransferencia.ResgateContaInvestimento)]
    public async Task Q21_data_futura_nas_acoes_de_banco_e_so_aviso_de_tela(AcaoTransferencia acao)
        => (await Servico().ValidarExecucaoAsync(acao, Hoje.AddDays(1), 10m)).IsValid.Should().BeTrue();

    [Fact]
    public async Task VAL_E5_68_valor_obrigatorio()
        => Mensagem(await Servico().ValidarExecucaoAsync(AcaoTransferencia.Contas, Hoje, 0m)).Should().Be("Deve ser informado o valor para transferência.");

    // ---- Contas (VAL-E5-71..77, VAL-E3-10) --------------------------------------------------------------------

    [Theory]
    [InlineData(AcaoTransferencia.Deposito, TransferenciaTipo.Origem)]
    [InlineData(AcaoTransferencia.Caixas, TransferenciaTipo.Origem)]
    [InlineData(AcaoTransferencia.CaixaCofre, TransferenciaTipo.Origem)]
    [InlineData(AcaoTransferencia.CofreCaixa, TransferenciaTipo.Origem)]
    [InlineData(AcaoTransferencia.Saque, TransferenciaTipo.Destino)]
    [InlineData(AcaoTransferencia.Caixas, TransferenciaTipo.Destino)]
    [InlineData(AcaoTransferencia.CaixaCofre, TransferenciaTipo.Destino)]
    [InlineData(AcaoTransferencia.CofreCaixa, TransferenciaTipo.Destino)]
    public async Task VAL_E5_71_lado_de_caixa_exige_conta_caixa(AcaoTransferencia acao, TransferenciaTipo lado)
    {
        var r = await Servico().ValidarContaAsync(acao, lado, BancoCc);

        Mensagem(r).Should().Be("Deve ser informada uma conta do tipo 'Caixa'.");
        r.Errors.Single().Campo.Should().Be(lado == TransferenciaTipo.Origem ? "IdCaixaBancoOrigem" : "IdCaixaBancoDestino");
    }

    [Fact]
    public async Task VAL_E3_10_conta_de_caixa_fora_do_periodo()
    {
        _caixaService.Setup(x => x.ValidarCaixaPeriodoAsync(It.Is<CaixaBanco>(c => c.IdCaixaBanco == CaixaNormal), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ValidationResult.Fail(new ValidationError("IdCaixaBanco", "O caixa informado pertence a outro domínio.")));

        Mensagem(await Servico().ValidarContaAsync(AcaoTransferencia.Deposito, TransferenciaTipo.Origem, CaixaNormal))
            .Should().Be("O caixa informado pertence a outro domínio.");
        Mensagem(await Servico().ValidarContaAsync(AcaoTransferencia.Saque, TransferenciaTipo.Destino, CaixaNormal))
            .Should().Be("O caixa informado pertence a outro domínio.");
    }

    [Theory]
    [InlineData(AcaoTransferencia.CofreCaixa, TransferenciaTipo.Origem)]
    [InlineData(AcaoTransferencia.CaixaCofre, TransferenciaTipo.Destino)]
    public async Task VAL_E5_72_lado_do_cofre_exige_caixa_cofre(AcaoTransferencia acao, TransferenciaTipo lado)
    {
        Mensagem(await Servico().ValidarContaAsync(acao, lado, CaixaNormal)).Should().Be("Deve ser informada uma conta caixa do tipo 'Cofre'.");
        (await Servico().ValidarContaAsync(acao, lado, Cofre)).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(AcaoTransferencia.CaixaCofre, TransferenciaTipo.Origem)]
    [InlineData(AcaoTransferencia.Caixas, TransferenciaTipo.Origem)]
    [InlineData(AcaoTransferencia.Deposito, TransferenciaTipo.Origem)]
    [InlineData(AcaoTransferencia.CofreCaixa, TransferenciaTipo.Destino)]
    [InlineData(AcaoTransferencia.Caixas, TransferenciaTipo.Destino)]
    [InlineData(AcaoTransferencia.Saque, TransferenciaTipo.Destino)]
    public async Task VAL_E5_73_demais_lados_de_caixa_exigem_caixa_normal(AcaoTransferencia acao, TransferenciaTipo lado)
        => Mensagem(await Servico().ValidarContaAsync(acao, lado, Cofre)).Should().Be("Deve ser informada uma conta caixa do tipo 'Normal'.");

    [Theory]
    [InlineData(AcaoTransferencia.Contas, TransferenciaTipo.Origem)]
    [InlineData(AcaoTransferencia.Saque, TransferenciaTipo.Origem)]
    [InlineData(AcaoTransferencia.AplicacaoContaInvestimento, TransferenciaTipo.Origem)]
    [InlineData(AcaoTransferencia.ResgateContaInvestimento, TransferenciaTipo.Origem)]
    [InlineData(AcaoTransferencia.Contas, TransferenciaTipo.Destino)]
    [InlineData(AcaoTransferencia.Deposito, TransferenciaTipo.Destino)]
    [InlineData(AcaoTransferencia.AplicacaoContaInvestimento, TransferenciaTipo.Destino)]
    [InlineData(AcaoTransferencia.ResgateContaInvestimento, TransferenciaTipo.Destino)]
    public async Task VAL_E5_74_lado_de_banco_exige_conta_banco(AcaoTransferencia acao, TransferenciaTipo lado)
        => Mensagem(await Servico().ValidarContaAsync(acao, lado, CaixaNormal)).Should().Be("Deve ser informada uma conta do tipo 'Banco'.");

    [Theory]
    [InlineData(AcaoTransferencia.ResgateContaInvestimento, TransferenciaTipo.Origem)]
    [InlineData(AcaoTransferencia.AplicacaoContaInvestimento, TransferenciaTipo.Destino)]
    public async Task VAL_E5_75_lado_de_investimento_exige_conta_investimento(AcaoTransferencia acao, TransferenciaTipo lado)
    {
        Mensagem(await Servico().ValidarContaAsync(acao, lado, BancoCc)).Should().Be("Deve ser informada uma conta bancária do tipo 'Investimento'.");
        (await Servico().ValidarContaAsync(acao, lado, Investimento)).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(AcaoTransferencia.Contas, TransferenciaTipo.Origem)]
    [InlineData(AcaoTransferencia.Saque, TransferenciaTipo.Origem)]
    [InlineData(AcaoTransferencia.AplicacaoContaInvestimento, TransferenciaTipo.Origem)]
    [InlineData(AcaoTransferencia.Contas, TransferenciaTipo.Destino)]
    [InlineData(AcaoTransferencia.Deposito, TransferenciaTipo.Destino)]
    [InlineData(AcaoTransferencia.ResgateContaInvestimento, TransferenciaTipo.Destino)]
    public async Task VAL_E5_76_demais_lados_de_banco_exigem_conta_corrente(AcaoTransferencia acao, TransferenciaTipo lado)
        => Mensagem(await Servico().ValidarContaAsync(acao, lado, Investimento)).Should().Be("Deve ser informada uma conta bancária do tipo 'Conta corrente'.");

    [Fact]
    public async Task VAL_E5_76_banco_sem_linha_na_conta_bancaria()
    {
        _caixas.Setup(x => x.ObterAsync(50, Filial, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CaixaBanco { IdCaixaBanco = 50, IdFilial = Filial, TipoConta = ContaTipo.Banco });

        Mensagem(await Servico().ValidarContaAsync(AcaoTransferencia.Contas, TransferenciaTipo.Origem, 50))
            .Should().Be("Deve ser informada uma conta bancária do tipo 'Conta corrente'.");
    }

    [Fact]
    public async Task VAL_E5_77_origem_da_aplicacao_exige_investimento_vinculado()
    {
        Mensagem(await Servico().ValidarContaAsync(AcaoTransferencia.AplicacaoContaInvestimento, TransferenciaTipo.Origem, BancoCc))
            .Should().Be("Deve ser informada uma conta bancária com conta investimento vinculada.");
        (await Servico().ValidarContaAsync(AcaoTransferencia.AplicacaoContaInvestimento, TransferenciaTipo.Origem, BancoComInvest)).IsValid.Should().BeTrue();

        // Só a origem da aplicação exige: nas outras ações a conta sem vínculo serve.
        (await Servico().ValidarContaAsync(AcaoTransferencia.Contas, TransferenciaTipo.Origem, BancoCc)).IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task Conta_nao_informada_ou_inexistente()
    {
        Mensagem(await Servico().ValidarContaAsync(AcaoTransferencia.Contas, TransferenciaTipo.Origem, 0)).Should().Be("Caixa ou Banco não informados.");
        Mensagem(await Servico().ValidarContaAsync(AcaoTransferencia.Contas, TransferenciaTipo.Destino, 999)).Should().Be("Caixa ou Banco não informados.");
    }

    // ---- Operações (VAL-E5-78..83) ----------------------------------------------------------------------------

    [Theory]
    [InlineData(AcaoTransferencia.Contas)]
    [InlineData(AcaoTransferencia.Saque)]
    [InlineData(AcaoTransferencia.AplicacaoContaInvestimento)]
    [InlineData(AcaoTransferencia.ResgateContaInvestimento)]
    public async Task VAL_E5_78_origem_de_banco_exige_operacao_banco(AcaoTransferencia acao)
        => Mensagem(await Servico().ValidarOperacaoAsync(acao, TransferenciaTipo.Origem, OpCaixa))
            .Should().Be("Para a operação origem '100', deve ser do tipo 'Banco'.");

    [Theory]
    [InlineData(AcaoTransferencia.Contas)]
    [InlineData(AcaoTransferencia.Saque)]
    [InlineData(AcaoTransferencia.AplicacaoContaInvestimento)]
    public async Task VAL_E5_79_origem_sem_conta_investimento(AcaoTransferencia acao)
        => Mensagem(await Servico().ValidarOperacaoAsync(acao, TransferenciaTipo.Origem, OpBancoInvest))
            .Should().Be("Para a operação bancária da origem, deve ser informado operação com a opção 'Conta investimento' DESMARCADA.");

    [Fact]
    public async Task VAL_E5_80_origem_do_resgate_com_conta_investimento()
    {
        Mensagem(await Servico().ValidarOperacaoAsync(AcaoTransferencia.ResgateContaInvestimento, TransferenciaTipo.Origem, OpBanco))
            .Should().Be("Para a operação bancária da origem, deve ser informado operação com a opção 'Conta investimento' MARCADA.");
    }

    [Theory]
    [InlineData(AcaoTransferencia.Contas)]
    [InlineData(AcaoTransferencia.Deposito)]
    [InlineData(AcaoTransferencia.AplicacaoContaInvestimento)]
    [InlineData(AcaoTransferencia.ResgateContaInvestimento)]
    public async Task VAL_E5_81_destino_de_banco_exige_operacao_banco(AcaoTransferencia acao)
    {
        var r = await Servico().ValidarOperacaoAsync(acao, TransferenciaTipo.Destino, OpReceber);

        Mensagem(r).Should().Be("Para a operação destino '300', deve ser do tipo 'Banco'.");
        r.Errors.Single().Campo.Should().Be("IdOperacaoDestino");
    }

    [Theory]
    [InlineData(AcaoTransferencia.Contas)]
    [InlineData(AcaoTransferencia.Deposito)]
    [InlineData(AcaoTransferencia.ResgateContaInvestimento)]
    public async Task VAL_E5_82_destino_sem_conta_investimento(AcaoTransferencia acao)
        => Mensagem(await Servico().ValidarOperacaoAsync(acao, TransferenciaTipo.Destino, OpBancoInvest))
            .Should().Be("Para a operação bancária do destino, deve ser informado operação com a opção 'Conta investimento' DESMARCADA.");

    [Fact]
    public async Task VAL_E5_83_destino_da_aplicacao_com_conta_investimento()
        => Mensagem(await Servico().ValidarOperacaoAsync(AcaoTransferencia.AplicacaoContaInvestimento, TransferenciaTipo.Destino, OpBanco))
            .Should().Be("Para a operação bancária do destino, deve ser informado operação com a opção 'Conta investimento' MARCADA.");

    [Theory]
    [InlineData(AcaoTransferencia.Caixas, TransferenciaTipo.Origem)]
    [InlineData(AcaoTransferencia.Deposito, TransferenciaTipo.Origem)]
    [InlineData(AcaoTransferencia.CaixaCofre, TransferenciaTipo.Origem)]
    [InlineData(AcaoTransferencia.CofreCaixa, TransferenciaTipo.Origem)]
    [InlineData(AcaoTransferencia.Caixas, TransferenciaTipo.Destino)]
    [InlineData(AcaoTransferencia.Saque, TransferenciaTipo.Destino)]
    [InlineData(AcaoTransferencia.CaixaCofre, TransferenciaTipo.Destino)]
    [InlineData(AcaoTransferencia.CofreCaixa, TransferenciaTipo.Destino)]
    public async Task Lado_de_caixa_nao_confere_a_operacao(AcaoTransferencia acao, TransferenciaTipo lado)
        => (await Servico().ValidarOperacaoAsync(acao, lado, OpReceber)).IsValid.Should().BeTrue();

    [Fact]
    public async Task Operacao_nao_informada_ou_inexistente()
    {
        Mensagem(await Servico().ValidarOperacaoAsync(AcaoTransferencia.Contas, TransferenciaTipo.Origem, 0)).Should().Be("Operação não informada.");
        Mensagem(await Servico().ValidarOperacaoAsync(AcaoTransferencia.Caixas, TransferenciaTipo.Destino, 999)).Should().Be("Operação não encontrada.");
    }

    // ---- Confirmação (VAL-E5-69, 70) --------------------------------------------------------------------------

    [Fact]
    public void VAL_E5_69_origem_e_destino_iguais()
    {
        Mensagem(TransferenciaContasService.ValidarConfirmacao(AcaoTransferencia.Caixas, CaixaNormal, CaixaNormal, "H"))
            .Should().Be("Para a ação 'Transferência entre caixas', o caixa da origem e destino devem ser diferentes.");
        Mensagem(TransferenciaContasService.ValidarConfirmacao(AcaoTransferencia.Contas, BancoCc, BancoCc, "H"))
            .Should().Be("Para a ação 'Transferência entre contas', o banco da origem e destino devem ser diferentes.");

        // Nas outras ações a tela não compara (os tipos das contas já diferem).
        TransferenciaContasService.ValidarConfirmacao(AcaoTransferencia.ResgateContaInvestimento, 1, 1, "H").IsValid.Should().BeTrue();
    }

    [Fact]
    public void VAL_E5_70_historico_obrigatorio()
    {
        var r = TransferenciaContasService.ValidarConfirmacao(AcaoTransferencia.Deposito, CaixaNormal, BancoCc, "");

        Mensagem(r).Should().Be("Para o processo de transferência, deve ser informado o histórico.");
        r.Errors.Single().Campo.Should().Be("Historico");
        Mensagem(TransferenciaContasService.ValidarConfirmacao(AcaoTransferencia.Deposito, CaixaNormal, BancoCc, null))
            .Should().Be("Para o processo de transferência, deve ser informado o histórico.");
    }

    // ---- Ordem do pedido completo -----------------------------------------------------------------------------

    [Fact]
    public async Task Pedido_para_na_primeira_falha_na_ordem_da_tela()
    {
        var s = Servico();

        // Execução antes das contas.
        Mensagem(await s.ValidarAsync(Pedido(AcaoTransferencia.Contas, CaixaNormal, OpCaixa, CaixaNormal, OpCaixa) with { Valor = 0m }))
            .Should().Be("Deve ser informado o valor para transferência.");

        // Conta da origem antes da operação da origem.
        Mensagem(await s.ValidarAsync(Pedido(AcaoTransferencia.Contas, CaixaNormal, OpCaixa, BancoCc2, OpBanco)))
            .Should().Be("Deve ser informada uma conta do tipo 'Banco'.");

        // Operação da origem antes da conta do destino.
        Mensagem(await s.ValidarAsync(Pedido(AcaoTransferencia.Contas, BancoCc, OpCaixa, CaixaNormal, OpBanco)))
            .Should().Be("Para a operação origem '100', deve ser do tipo 'Banco'.");

        // Operação do destino antes da confirmação.
        Mensagem(await s.ValidarAsync(Pedido(AcaoTransferencia.Contas, BancoCc, OpBanco, BancoCc, OpCaixa, historico: null)))
            .Should().Be("Para a operação destino '100', deve ser do tipo 'Banco'.");

        // Confirmação por último.
        Mensagem(await s.ValidarAsync(Pedido(AcaoTransferencia.Contas, BancoCc, OpBanco, BancoCc, OpBanco)))
            .Should().Be("Para a ação 'Transferência entre contas', o banco da origem e destino devem ser diferentes.");
    }
}
