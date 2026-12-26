using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Moq;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.Framework.Context;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.Bancos;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.GestaoFinanceira.Infrastructure;
using Versatus.GestaoFinanceira.Infrastructure.Repositories;
using Versatus.SharedKernel.Enums;
using DominioEntidade = Versatus.GestaoFinanceira.Domain.Dominio.Dominio;

namespace Versatus.GestaoFinanceira.Tests.E5;

/// <summary>
/// E5-T04b1 — núcleo do movimento: 1 teste por VAL-E5-01..26 (matriz-rtv.md#E5) e os fluxos OP-E5-05, 06 e 08
/// (matriz-rot.md#E5). Caixa, conta bancária e movimento num banco InMemory; períodos, vínculo do caixa e cadastros
/// do MOD-02 simulados.
/// </summary>
public sealed class MovimentoFinanceiroServiceTests : IDisposable
{
    private const int Empresa = 1;
    private const int Filial = 10;
    private const int Usuario = 5;

    private const int Caixa = 1;
    private const int Banco = 2;
    private const int BancoInvestimento = 3;
    private const int Cofre = 4;

    private const int OpCaixa = 100;
    private const int OpBanco = 200;
    private const int OpCheque = 201;
    private const int OpInvestimento = 202;
    private const int OpConciliada = 203;
    private const int OpComRateio = 204;

    private const int Entidade = 7;
    private const int TipoFornecedor = 5;

    private static readonly DateTime Data = new(2026, 12, 20);

    private readonly string _banco = Guid.NewGuid().ToString();
    private readonly InMemoryDatabaseRoot _raiz = new();
    private readonly GestaoFinanceiraDbContext _context;
    private readonly GestaoFinanceiraReadDbContext _readContext;
    private readonly Mock<ICaixaBancoService> _caixaService = new();
    private readonly Mock<IPeriodosAbertosService> _periodos = new();
    private readonly Mock<IDominioRepository> _dominios = new();
    private readonly Mock<IDataBloqueioPorta> _bloqueio = new();
    private readonly Mock<IMovimentoCadastroConsulta> _cadastro = new();
    private readonly Mock<ICadastroDocumentoConsulta> _cadastroDocumento = new();
    private readonly Mock<IParametroRepository> _parametros = new();
    private readonly Mock<IContextoExecucao> _contexto = new();

    public MovimentoFinanceiroServiceTests()
    {
        _context = new GestaoFinanceiraDbContext(new DbContextOptionsBuilder<GestaoFinanceiraDbContext>()
            .UseInMemoryDatabase(_banco, _raiz)
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options);
        _readContext = new GestaoFinanceiraReadDbContext(new DbContextOptionsBuilder<GestaoFinanceiraReadDbContext>()
            .UseInMemoryDatabase(_banco, _raiz)
            .Options);

        _context.CaixasBanco.AddRange(
            new CaixaBanco { IdCaixaBanco = Caixa, IdFilial = Filial, Descricao = "CAIXA LOJA", TipoConta = ContaTipo.Caixa, Ativo = true, TipoContaCaixa = TipoContaCaixa.Normal },
            new CaixaBanco { IdCaixaBanco = Banco, IdFilial = Filial, Descricao = "BANCO CC", TipoConta = ContaTipo.Banco, Ativo = true },
            new CaixaBanco { IdCaixaBanco = BancoInvestimento, IdFilial = Filial, Descricao = "BANCO APLIC", TipoConta = ContaTipo.Banco, Ativo = true },
            new CaixaBanco { IdCaixaBanco = Cofre, IdFilial = Filial, Descricao = "COFRE", TipoConta = ContaTipo.Caixa, Ativo = true, TipoContaCaixa = TipoContaCaixa.Cofre });
        _context.ContasBancarias.AddRange(
            new ContaBancaria { IdCaixaBanco = Banco, IdFilial = Filial, IdAgencia = 1, NumeroConta = "111", ContaBancariaTipo = TipoContaBancaria.ContaCorrente },
            new ContaBancaria { IdCaixaBanco = BancoInvestimento, IdFilial = Filial, IdAgencia = 1, NumeroConta = "222", ContaBancariaTipo = TipoContaBancaria.Investimento });
        _context.SaveChanges();

        _contexto.SetupGet(x => x.IdEmpresa).Returns(Empresa);
        _contexto.SetupGet(x => x.IdFilial).Returns(Filial);
        _contexto.SetupGet(x => x.IdUsuario).Returns(Usuario);

        Status(PeriodoStatus.NaoAplicavel);
        _caixaService.Setup(x => x.ValidarControleCaixaBancoAsync(It.IsAny<PeriodoStatus>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ValidationResult.Ok());
        _caixaService.Setup(x => x.ValidarCaixaPeriodoAsync(It.IsAny<CaixaBanco>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ValidationResult.Ok());
        _cadastro.Setup(x => x.ExisteFormaPagamentoDoTipoAsync(FormaPagtoTipo.Dinheiro, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _cadastro.Setup(x => x.ListarTiposDaEntidadeAsync(Entidade, It.IsAny<CancellationToken>())).ReturnsAsync([TipoFornecedor]);
        _periodos.Setup(x => x.RetornarIdCaixaBancoDoPeriodoAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(Caixa);

        Operacao(OpCaixa, OperacaoTipo.Caixa);
        Operacao(OpBanco, OperacaoTipo.Banco);
        Operacao(OpCheque, OperacaoTipo.Banco, cheque: true);
        Operacao(OpInvestimento, OperacaoTipo.Banco, investimento: true);
        Operacao(OpConciliada, OperacaoTipo.Banco, conciliado: true, historico: "TARIFA {Documento}", natureza: NaturezaTipo.Devedora,
            movtoEntidade: true, tipoEntidade: TipoFornecedor, naturezaEntidade: NaturezaTipo.Credora);
        Operacao(OpComRateio, OperacaoTipo.Caixa, rateio: true);

        Rotulo(1479, "Conta Corrente");
        Rotulo(1480, "Investimento");
        Rotulo(TipoFornecedor, "Fornecedor");
    }

    public void Dispose()
    {
        _context.Dispose();
        _readContext.Dispose();
    }

    private MovimentoFinanceiroService Servico()
        => new(new MovimentoFinanceiroRepository(_context, _readContext), new CaixaBancoRepository(_context, _readContext),
            new ContaBancariaRepository(_context, _readContext), _caixaService.Object, _periodos.Object, _dominios.Object,
            _bloqueio.Object, _cadastro.Object, _cadastroDocumento.Object, new RateioMovimentoPendente(), _parametros.Object,
            _contexto.Object);

    private void Status(PeriodoStatus status)
        => _periodos.Setup(x => x.ValidarPeriodoAbertoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(status);

    private void Parametro(string nome, bool ligado)
        => _parametros.Setup(x => x.GetParametroValorAsync(nome, Empresa, Filial, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ligado ? "True" : "False");

    private void Rotulo(int id, string rotulo)
        => _cadastroDocumento.Setup(x => x.ObterRotuloEnumeradoAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync(rotulo);

    private void Operacao(int id, OperacaoTipo tipo, bool cheque = false, bool investimento = false, bool conciliado = false,
        string? historico = null, NaturezaTipo? natureza = null, bool movtoEntidade = false, int? tipoEntidade = null,
        NaturezaTipo? naturezaEntidade = null, bool rateio = false)
        => _cadastro.Setup(x => x.ObterOperacaoAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync(new OperacaoMovimentoInfo(
            id, (int)tipo, true, natureza, historico, movtoEntidade, tipoEntidade, naturezaEntidade, false, cheque, investimento,
            conciliado, rateio));

    private static MovimentoFinanceiro Movimento(int caixa = Caixa, int operacao = OpCaixa, decimal valor = 10m,
        ProcessoOrigem? origem = ProcessoOrigem.CaixaBanco) => new()
        {
            IdMovimentoFinanceiro = 50,
            IdFilial = Filial,
            IdCaixaBanco = caixa,
            IdOperacao = operacao,
            DataMovimento = Data,
            IdNatureza = NaturezaTipo.Credora,
            Valor = valor,
            IdProcessoOrigem = origem,
        };

    private static MovimentoFinanceiro ComEntidade(MovimentoFinanceiro m, int? tipo = TipoFornecedor, NaturezaTipo? natureza = NaturezaTipo.Devedora,
        int? entidade = Entidade)
    {
        m.LancaMovtoEntidade = true;
        m.TipoEntidade = tipo;
        m.IdNaturezaEntidade = natureza;
        m.IdEntidade = entidade;
        return m;
    }

    private async Task<string> Mensagem(MovimentoFinanceiro movimento, OpcoesValidacaoMovimento? opcoes = null)
    {
        var r = await Servico().ValidarAsync(movimento, opcoes);
        r.IsValid.Should().BeFalse();
        return r.Errors.Single().Mensagem;
    }

    private async Task Valido(MovimentoFinanceiro movimento, OpcoesValidacaoMovimento? opcoes = null)
    {
        var r = await Servico().ValidarAsync(movimento, opcoes);
        r.Errors.Should().BeEmpty();
    }

    private void PeriodoAbertoNoCaixa()
    {
        Status(PeriodoStatus.Aberto);
    }

    // ---- ValidarAsync ---------------------------------------------------------------------------

    [Fact]
    public Task Movimento_valido_passa() => Valido(Movimento());

    [Fact]
    public async Task VAL_E5_17_valor_negativo_recusa()
        => (await Mensagem(Movimento(valor: -1m))).Should().Be(DocumentoValidador.MsgValorForaFaixa);

    [Fact]
    public async Task VAL_E5_18_naturezas_iguais_com_parametro_recusa()
    {
        Parametro(MovimentoFinanceiroService.ParametroValidarNaturezaMovtoEntidade, true);
        var m = ComEntidade(Movimento(), natureza: NaturezaTipo.Credora);

        (await Mensagem(m)).Should().Be(MovimentoFinanceiroService.MsgNaturezasIguais);
    }

    [Fact]
    public async Task VAL_E5_18_naturezas_iguais_sem_parametro_passa()
    {
        Parametro(MovimentoFinanceiroService.ParametroValidarNaturezaMovtoEntidade, false);
        await Valido(ComEntidade(Movimento(), natureza: NaturezaTipo.Credora));
    }

    [Fact]
    public async Task VAL_E5_01_vinculo_do_caixa_recusa()
    {
        _caixaService.Setup(x => x.ValidarControleCaixaBancoAsync(It.IsAny<PeriodoStatus>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ValidationResult.Fail(new ValidationError("IdCaixaBanco", "sem vínculo")));

        (await Mensagem(Movimento())).Should().Be("sem vínculo");
    }

    [Fact]
    public async Task VAL_E5_01_caixa_do_periodo_recusa()
    {
        PeriodoAbertoNoCaixa();
        _caixaService.Setup(x => x.ValidarCaixaPeriodoAsync(It.IsAny<CaixaBanco>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ValidationResult.Fail(new ValidationError("IdCaixaBanco", "caixa sem período")));

        (await Mensagem(Movimento())).Should().Be("caixa sem período");
    }

    [Fact]
    public async Task VAL_E5_01_periodo_so_vale_para_origem_caixa_banco()
    {
        PeriodoAbertoNoCaixa();
        _caixaService.Setup(x => x.ValidarCaixaPeriodoAsync(It.IsAny<CaixaBanco>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ValidationResult.Fail(new ValidationError("IdCaixaBanco", "caixa sem período")));

        await Valido(Movimento(origem: ProcessoOrigem.MovimentoChequeEmitido));
    }

    [Fact]
    public async Task VAL_E5_02_caixa_sem_forma_dinheiro_recusa()
    {
        PeriodoAbertoNoCaixa();
        _cadastro.Setup(x => x.ExisteFormaPagamentoDoTipoAsync(FormaPagtoTipo.Dinheiro, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        (await Mensagem(Movimento())).Should().Be(string.Format(MovimentoFinanceiroService.MsgSemFormaDinheiro, Caixa));
    }

    [Fact]
    public async Task VAL_E5_02_banco_nao_exige_forma_dinheiro()
    {
        PeriodoAbertoNoCaixa();
        _cadastro.Setup(x => x.ExisteFormaPagamentoDoTipoAsync(FormaPagtoTipo.Dinheiro, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        await Valido(Movimento(Banco, OpBanco));
    }

    [Fact]
    public async Task VAL_E5_03_caixa_diferente_do_periodo_recusa()
    {
        PeriodoAbertoNoCaixa();
        _periodos.Setup(x => x.RetornarIdCaixaBancoDoPeriodoAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(9);

        (await Mensagem(Movimento())).Should().Be(string.Format(MovimentoFinanceiroService.MsgCaixaDoPeriodo, 9, $"{Usuario}."));
    }

    [Fact]
    public async Task VAL_E5_03_na_transferencia_cita_a_ponta()
    {
        PeriodoAbertoNoCaixa();
        _periodos.Setup(x => x.RetornarIdCaixaBancoDoPeriodoAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(9);

        (await Mensagem(Movimento(), new OpcoesValidacaoMovimento(TipoTransferencia: TransferenciaTipo.Destino)))
            .Should().Be(string.Format(MovimentoFinanceiroService.MsgCaixaDoPeriodo, 9, "na transferência de 'Destino'."));
    }

    [Fact]
    public async Task VAL_E5_03_cofre_na_transferencia_nao_valida_o_caixa_do_periodo()
    {
        PeriodoAbertoNoCaixa();
        _periodos.Setup(x => x.RetornarIdCaixaBancoDoPeriodoAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(9);

        await Valido(Movimento(Cofre), new OpcoesValidacaoMovimento(TipoTransferencia: TransferenciaTipo.Origem));
    }

    [Fact]
    public async Task VAL_E5_20_rateio_informado_recusa()
        => (await Mensagem(Movimento(), new OpcoesValidacaoMovimento(RateioInformado: true)))
            .Should().Be(RateioMovimentoPendente.MensagemRateioInformado);

    [Fact]
    public async Task VAL_E5_20_operacao_com_regra_de_rateio_recusa()
        => (await Mensagem(Movimento(operacao: OpComRateio)))
            .Should().Be(string.Format(RateioMovimentoPendente.MensagemRegra, OpComRateio));

    [Fact]
    public Task VAL_E5_20_rateio_so_vale_para_origem_caixa_banco()
        => Valido(Movimento(operacao: OpComRateio, origem: ProcessoOrigem.MovimentoChequeEmitido));

    [Fact]
    public async Task VAL_E5_04_caixa_nao_informado_recusa()
        => (await Mensagem(Movimento(caixa: 0))).Should().Be(MovimentoFinanceiroService.MsgCaixaBancoNaoInformado);

    [Fact]
    public async Task VAL_E5_05_operacao_nao_informada_recusa()
        => (await Mensagem(Movimento(operacao: 0))).Should().Be(MovimentoFinanceiroService.MsgOperacaoNaoInformada);

    [Fact]
    public async Task Operacao_inexistente_recusa()
        => (await Mensagem(Movimento(operacao: 999))).Should().Be(MovimentoFinanceiroService.MsgOperacaoNaoEncontrada);

    [Fact]
    public async Task VAL_E5_06_data_bloqueada_recusa_no_novo()
    {
        _bloqueio.Setup(x => x.ValidarAsync(MovimentoFinanceiroService.RotuloDataBloqueio, Data, It.IsAny<CancellationToken>()))
            .ReturnsAsync("data bloqueada");

        (await Mensagem(Movimento())).Should().Be("data bloqueada");
    }

    [Fact]
    public async Task VAL_E5_06_data_bloqueada_nao_vale_na_alteracao()
    {
        _bloqueio.Setup(x => x.ValidarAsync(MovimentoFinanceiroService.RotuloDataBloqueio, Data, It.IsAny<CancellationToken>()))
            .ReturnsAsync("data bloqueada");

        await Valido(Movimento(), new OpcoesValidacaoMovimento(Persistido: true));
    }

    [Fact]
    public async Task VAL_E5_07_caixa_conferido_recusa()
    {
        await ConferirAsync(Caixa, Data);

        (await Mensagem(Movimento())).Should().Be("O saldo do caixa para a data '20/12/2026' já foi conferido.");
    }

    [Fact]
    public async Task VAL_E5_07_parametro_permite_alterar_conferido()
    {
        await ConferirAsync(Caixa, Data);
        Parametro(MovimentoFinanceiroService.ParametroPermiteAlterarCaixaConferido, true);

        await Valido(Movimento());
    }

    [Fact]
    public async Task VAL_E5_07_data_posterior_a_conferencia_passa()
    {
        await ConferirAsync(Caixa, Data.AddDays(-1));
        await Valido(Movimento());
    }

    [Fact]
    public async Task VAL_E5_08_operacao_de_outro_tipo_recusa()
        => (await Mensagem(Movimento(Caixa, OpBanco)))
            .Should().Be(string.Format(MovimentoFinanceiroService.MsgTipoOperacao, "Caixa", $"{Usuario}."));

    [Fact]
    public async Task VAL_E5_08_banco_com_operacao_de_caixa_recusa()
        => (await Mensagem(Movimento(Banco, OpCaixa), new OpcoesValidacaoMovimento(TipoTransferencia: TransferenciaTipo.Origem)))
            .Should().Be(string.Format(MovimentoFinanceiroService.MsgTipoOperacao, "Banco", "na transferência de 'Origem'."));

    [Fact]
    public async Task VAL_E5_09_cheque_fora_do_movimento_de_cheque_recusa()
        => (await Mensagem(Movimento(Banco, OpCheque))).Should().Be(MovimentoFinanceiroService.MsgChequeSoPelaOrigem);

    [Fact]
    public Task VAL_E5_09_cheque_pelo_movimento_de_cheque_passa()
        => Valido(Movimento(Banco, OpCheque, origem: ProcessoOrigem.MovimentoChequeEmitido));

    [Fact]
    public async Task VAL_E5_10_operacao_de_investimento_em_conta_corrente_recusa()
        => (await Mensagem(Movimento(Banco, OpInvestimento)))
            .Should().Be(string.Format(MovimentoFinanceiroService.MsgOperacaoDeInvestimento, "Conta Corrente", OpInvestimento));

    [Fact]
    public async Task VAL_E5_11_conta_investimento_sem_operacao_de_investimento_recusa()
        => (await Mensagem(Movimento(BancoInvestimento, OpBanco)))
            .Should().Be(string.Format(MovimentoFinanceiroService.MsgContaInvestimentoSemOperacao, "Investimento"));

    [Fact]
    public async Task VAL_E5_12_conta_investimento_com_movimento_de_entidade_recusa()
        => (await Mensagem(ComEntidade(Movimento(BancoInvestimento, OpInvestimento))))
            .Should().Be(string.Format(MovimentoFinanceiroService.MsgInvestimentoSemMovtoEntidade, "Investimento"));

    [Fact]
    public Task VAL_E5_12_conta_investimento_sem_movimento_de_entidade_passa()
        => Valido(Movimento(BancoInvestimento, OpInvestimento));

    [Fact]
    public async Task VAL_E5_13_tipo_da_entidade_obrigatorio()
        => (await Mensagem(ComEntidade(Movimento(), tipo: null))).Should().Be(MovimentoFinanceiroService.MsgTipoEntidadeObrigatorio);

    [Fact]
    public async Task VAL_E5_14_natureza_da_entidade_obrigatoria()
        => (await Mensagem(ComEntidade(Movimento(), natureza: null))).Should().Be(MovimentoFinanceiroService.MsgNaturezaEntidadeObrigatoria);

    [Fact]
    public async Task VAL_E5_15_entidade_obrigatoria()
        => (await Mensagem(ComEntidade(Movimento(), entidade: null))).Should().Be(MovimentoFinanceiroService.MsgEntidadeObrigatoria);

    [Fact]
    public async Task VAL_E5_16_tipo_nao_configurado_na_entidade_recusa()
    {
        _cadastro.Setup(x => x.ListarTiposDaEntidadeAsync(Entidade, It.IsAny<CancellationToken>())).ReturnsAsync([6]);

        (await Mensagem(ComEntidade(Movimento())))
            .Should().Be(string.Format(MovimentoFinanceiroService.MsgTipoEntidadeNaoConfigurado, "Fornecedor", Entidade));
    }

    [Fact]
    public Task VAL_E5_16_tipo_configurado_passa() => Valido(ComEntidade(Movimento()));

    // ---- Exclusão (VAL-E5-21..25) ---------------------------------------------------------------

    private async Task<string> MensagemExclusao(MovimentoFinanceiro movimento, bool permiteSempre = false)
    {
        var r = await Servico().ValidarExclusaoAsync(movimento, permiteSempre);
        r.IsValid.Should().BeFalse();
        return r.Errors.Single().Mensagem;
    }

    private async Task ExclusaoValida(MovimentoFinanceiro movimento, bool permiteSempre = false)
        => (await Servico().ValidarExclusaoAsync(movimento, permiteSempre)).Errors.Should().BeEmpty();

    [Fact]
    public Task Exclusao_valida_passa() => ExclusaoValida(Movimento());

    [Fact]
    public async Task VAL_E5_21_excluir_conferido_recusa()
    {
        await ConferirAsync(Caixa, Data);

        (await MensagemExclusao(Movimento())).Should().Be(string.Format(MovimentoFinanceiroService.MsgNaoExcluiConferido,
            "O saldo do caixa para a data '20/12/2026' já foi conferido."));
    }

    [Fact]
    public async Task VAL_E5_22_excluir_de_outro_processo_recusa()
        => (await MensagemExclusao(Movimento(origem: ProcessoOrigem.MovimentoChequeEmitido)))
            .Should().Be(MovimentoFinanceiroService.MsgNaoExcluiOrigem);

    [Fact]
    public Task VAL_E5_22_permite_sempre_exclui_de_outro_processo()
        => ExclusaoValida(Movimento(origem: ProcessoOrigem.MovimentoChequeEmitido), permiteSempre: true);

    [Fact]
    public async Task VAL_E5_23_excluir_transacao_entre_filiais_recusa()
    {
        var m = Movimento();
        m.IdProcessoOrigemTransacao = ProcessoOrigem.TransacaoFilial;
        m.IdOrigemTransacao = 77;

        (await MensagemExclusao(m)).Should().Be(string.Format(MovimentoFinanceiroService.MsgNaoExcluiTransacaoFilial, 77));
    }

    [Fact]
    public async Task VAL_E5_24_excluir_com_periodo_fechado_recusa()
    {
        Status(PeriodoStatus.Fechado);
        var m = Movimento();
        m.IdDominioPeriodo = 3;

        (await MensagemExclusao(m)).Should().Be(string.Format(MovimentoFinanceiroService.MsgNaoExcluiPeriodoFechado, 3));
    }

    [Fact]
    public async Task VAL_E5_25_sem_permissao_e_movimento_de_periodo_recusa()
    {
        Status(PeriodoStatus.UsuarioSemPermissao);
        var m = Movimento();
        m.IdDominioPeriodo = 3;

        (await MensagemExclusao(m)).Should().Be(string.Format(MovimentoFinanceiroService.MsgNaoExcluiOutroPeriodo, 3));
    }

    [Fact]
    public async Task VAL_E5_25_sem_permissao_e_movimento_sem_periodo_passa()
    {
        Status(PeriodoStatus.PerfilSemPermissao);
        await ExclusaoValida(Movimento());
    }

    [Fact]
    public async Task VAL_E5_25_movimento_de_outro_periodo_recusa()
    {
        Status(PeriodoStatus.Aberto);
        _periodos.Setup(x => x.RetornarIdPeriodoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Result<int?>.Ok(4));
        var m = Movimento();
        m.IdDominioPeriodo = 3;

        (await MensagemExclusao(m)).Should().Be(string.Format(MovimentoFinanceiroService.MsgNaoExcluiOutroPeriodo, 3));
    }

    [Fact]
    public async Task VAL_E5_25_movimento_do_periodo_logado_passa()
    {
        Status(PeriodoStatus.Aberto);
        _periodos.Setup(x => x.RetornarIdPeriodoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Result<int?>.Ok(3));
        var m = Movimento();
        m.IdDominioPeriodo = 3;

        await ExclusaoValida(m);
    }

    [Fact]
    public async Task VAL_E5_25_falha_ao_obter_o_periodo_vira_a_recusa()
    {
        Status(PeriodoStatus.Aberto);
        _periodos.Setup(x => x.RetornarIdPeriodoAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<int?>.Fail(new ValidationError("Periodo", "período não encontrado")));
        var m = Movimento();
        m.IdDominioPeriodo = 3;

        (await MensagemExclusao(m)).Should().Be("período não encontrado");
    }

    // ---- VAL-E5-26 ------------------------------------------------------------------------------

    private void SaldoDinheiro(decimal? saldo)
        => _dominios.Setup(x => x.ObterDominioDoUsuarioAsync(Usuario, Filial, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DominioEntidade { IdDominio = 1, IdFilial = Filial, IdCaixaBanco = Caixa, SaldoDinheiro = saldo });

    private static MovimentoFinanceiro Saida(int caixa = Caixa, decimal valor = 10m)
    {
        var m = Movimento(caixa, caixa == Caixa ? OpCaixa : OpBanco, valor);
        m.IdNatureza = NaturezaTipo.Devedora;
        return m;
    }

    [Fact]
    public async Task VAL_E5_26_saida_maior_que_o_saldo_em_dinheiro_pede_confirmacao()
    {
        Status(PeriodoStatus.Aberto);
        SaldoDinheiro(5m);

        (await Servico().VerificarSaldoDinheiroAsync(Saida(valor: 10m))).Should().Be(new VerificacaoSaldoDinheiro(false, 5m));
    }

    [Fact]
    public async Task VAL_E5_26_saida_dentro_do_saldo_passa()
    {
        Status(PeriodoStatus.Aberto);
        SaldoDinheiro(10m);

        (await Servico().VerificarSaldoDinheiroAsync(Saida(valor: 10m))).Permite.Should().BeTrue();
    }

    [Fact]
    public async Task VAL_E5_26_banco_nao_verifica_o_saldo()
    {
        Status(PeriodoStatus.Aberto);
        SaldoDinheiro(0m);

        (await Servico().VerificarSaldoDinheiroAsync(Saida(Banco))).Permite.Should().BeTrue();
    }

    [Fact]
    public async Task VAL_E5_26_sem_periodo_aberto_nao_verifica_o_saldo()
    {
        SaldoDinheiro(0m);
        (await Servico().VerificarSaldoDinheiroAsync(Saida())).Permite.Should().BeTrue();
    }

    // ---- OP-E5-05 (valores padrão da edição) ----------------------------------------------------

    [Fact]
    public async Task OP_E5_05_novo_sugere_a_data_atual_com_o_parametro()
    {
        Parametro(MovimentoFinanceiroService.ParametroSugerirDataAtual, true);

        var m = await Servico().NovoAsync(ProcessoOrigem.CaixaBanco);

        m.DataMovimento.Should().Be(DateTime.Today);
        m.IdFilial.Should().Be(Filial);
        m.IdProcessoOrigem.Should().Be(ProcessoOrigem.CaixaBanco);
    }

    [Fact]
    public async Task OP_E5_05_novo_sem_o_parametro_nao_sugere_data()
        => (await Servico().NovoAsync(ProcessoOrigem.CaixaBanco)).DataMovimento.Should().Be(default);

    [Fact]
    public async Task OP_E5_05_trocar_para_banco_limpa_operacao_de_caixa()
    {
        var r = await Servico().AlterarCaixaBancoAsync(Movimento(), Banco);

        r.IsSuccess.Should().BeTrue();
        r.Value!.IdCaixaBanco.Should().Be(Banco);
        r.Value.IdOperacao.Should().Be(0);
    }

    [Fact]
    public async Task OP_E5_05_trocar_entre_caixas_mantem_a_operacao()
        => (await Servico().AlterarCaixaBancoAsync(Movimento(), Cofre)).Value!.IdOperacao.Should().Be(OpCaixa);

    [Fact]
    public async Task OP_E5_05_limpar_a_conta_limpa_a_operacao()
        => (await Servico().AlterarCaixaBancoAsync(Movimento(), 0)).Value!.IdOperacao.Should().Be(0);

    [Fact]
    public async Task OP_E5_05_operacao_carrega_o_complemento()
    {
        var m = Movimento(Banco, 0);

        var r = await Servico().AlterarOperacaoAsync(m, OpConciliada);

        r.IsSuccess.Should().BeTrue();
        m.IdOperacao.Should().Be(OpConciliada);
        m.Conciliado.Should().BeTrue();
        m.Historico.Should().Be("TARIFA {Documento}");
        m.IdNatureza.Should().Be(NaturezaTipo.Devedora);
        m.LancaMovtoEntidade.Should().BeTrue();
        m.TipoEntidade.Should().Be(TipoFornecedor);
        m.IdNaturezaEntidade.Should().Be(NaturezaTipo.Credora);
    }

    [Fact]
    public async Task OP_E5_05_historico_da_operacao_so_na_origem_caixa_banco()
    {
        var m = Movimento(Banco, 0, origem: ProcessoOrigem.MovimentoChequeEmitido);
        m.Historico = "MEU HISTÓRICO";

        await Servico().AlterarOperacaoAsync(m, OpConciliada);

        m.Historico.Should().Be("MEU HISTÓRICO");
    }

    [Fact]
    public async Task OP_E5_05_operacao_conciliada_em_caixa_nao_concilia()
    {
        Operacao(OpConciliada, OperacaoTipo.Caixa, conciliado: true);
        var m = Movimento(Caixa, 0);

        await Servico().AlterarOperacaoAsync(m, OpConciliada);

        m.Conciliado.Should().BeFalse();
    }

    [Fact]
    public async Task VAL_E5_19_operacao_de_outro_tipo_na_troca_recusa()
    {
        var m = Movimento(Caixa, 0);

        var r = await Servico().AlterarOperacaoAsync(m, OpBanco);

        r.IsSuccess.Should().BeFalse();
        r.Errors.Single().Mensagem.Should().Be(string.Format(MovimentoFinanceiroService.MsgOperacaoInvalida, OpBanco, "Caixa"));
        m.IdOperacao.Should().Be(0);
    }

    [Fact]
    public async Task VAL_E5_19_operacao_sem_conta_na_troca_recusa()
        => (await Servico().AlterarOperacaoAsync(Movimento(0, 0), OpCaixa)).Errors.Single().Mensagem
            .Should().Be(MovimentoFinanceiroService.MsgCaixaBancoNaoInformado);

    [Fact]
    public async Task VAL_E5_18_troca_de_natureza_igual_a_da_entidade_recusa()
    {
        Parametro(MovimentoFinanceiroService.ParametroValidarNaturezaMovtoEntidade, true);
        var m = ComEntidade(Movimento(), natureza: NaturezaTipo.Devedora);

        var r = await Servico().AlterarNaturezaAsync(m, NaturezaTipo.Devedora);

        r.Errors.Single().Mensagem.Should().Be(MovimentoFinanceiroService.MsgNaturezasIguais);
        m.IdNatureza.Should().Be(NaturezaTipo.Credora);
    }

    [Fact]
    public async Task VAL_E5_18_troca_de_natureza_da_entidade_igual_recusa()
    {
        Parametro(MovimentoFinanceiroService.ParametroValidarNaturezaMovtoEntidade, true);
        var m = ComEntidade(Movimento());

        var r = await Servico().AlterarNaturezaEntidadeAsync(m, NaturezaTipo.Credora);

        r.Errors.Single().Mensagem.Should().Be(MovimentoFinanceiroService.MsgNaturezasIguais);
    }

    [Fact]
    public void OP_E5_05_ligar_movimento_de_entidade_limpa_a_entidade()
    {
        var m = Movimento();
        m.IdEntidade = Entidade;

        MovimentoFinanceiroService.AlterarLancaMovtoEntidade(m, true);

        m.LancaMovtoEntidade.Should().BeTrue();
        m.IdEntidade.Should().BeNull();
    }

    [Fact]
    public void OP_E5_05_desligar_movimento_de_entidade_mantem_a_entidade()
    {
        var m = ComEntidade(Movimento());

        MovimentoFinanceiroService.AlterarLancaMovtoEntidade(m, false);

        m.IdEntidade.Should().Be(Entidade);
    }

    // ---- OP-E5-06 (preparo da gravação) ---------------------------------------------------------

    [Fact]
    public async Task OP_E5_06_gera_o_historico_padrao()
    {
        _cadastroDocumento.Setup(x => x.ObterEntidadeHistoricoAsync(Entidade, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EntidadeHistoricoInfo("FULANO", false, false, null));
        var m = Movimento();
        m.Documento = "NF 12";
        m.IdEntidade = Entidade;
        m.Historico = "PAGTO {Documento} {Entidade} {CaixaBanco} {DataMovimento}";

        await Servico().PrepararGravacaoAsync(m, persistido: false);

        m.Historico.Should().Be("PAGTO NF 12 7 - FULANO CAIXA LOJA 20/12/2026");
    }

    [Fact]
    public async Task OP_E5_06_novo_grava_a_auditoria_de_inclusao()
    {
        var m = Movimento();

        await Servico().PrepararGravacaoAsync(m, persistido: false);

        m.IdUsuarioInclusao.Should().Be(Usuario);
        m.DataInclusao.Should().Be(DateTime.Today);
        m.HoraInclusao.Should().NotBeNull();
        m.DataEfetivacaoConciliacao.Should().BeNull();
    }

    [Fact]
    public async Task OP_E5_06_novo_conciliado_grava_a_efetivacao()
    {
        var m = Movimento(Banco, OpConciliada);
        m.Conciliado = true;

        await Servico().PrepararGravacaoAsync(m, persistido: false);

        m.IdUsuarioEfetivacaoConciliacao.Should().Be(Usuario);
        m.DataEfetivacaoConciliacao.Should().Be(DateTime.Today);
        m.DataConciliacao.Should().Be(Data);
    }

    [Fact]
    public async Task OP_E5_06_alteracao_nao_mexe_na_auditoria()
    {
        var m = Movimento();
        m.Conciliado = true;

        await Servico().PrepararGravacaoAsync(m, persistido: true);

        m.IdUsuarioInclusao.Should().BeNull();
        m.DataEfetivacaoConciliacao.Should().BeNull();
    }

    // ---- OP-E5-08 -------------------------------------------------------------------------------

    [Fact]
    public async Task OP_E5_08_atualiza_so_o_documento()
    {
        var gravado = Movimento();
        gravado.Documento = "ANTIGO";
        gravado.Historico = "H";
        _context.MovimentosFinanceiros.Add(gravado);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var r = await Servico().AtualizarDocumentoAsync(gravado.IdMovimentoFinanceiro, Filial, "NOVO");

        r.IsValid.Should().BeTrue();
        var lido = await _readContext.MovimentosFinanceiros.AsNoTracking().SingleAsync();
        lido.Documento.Should().Be("NOVO");
        lido.Historico.Should().Be("H");
        lido.Valor.Should().Be(10m);
    }

    [Fact]
    public async Task OP_E5_08_movimento_inexistente_recusa()
        => (await Servico().AtualizarDocumentoAsync(999, Filial, "X")).Errors.Single().Mensagem
            .Should().Be(MovimentoFinanceiroService.MsgNaoEncontrado);

    // ---- Apoio ----------------------------------------------------------------------------------

    private async Task ConferirAsync(int idCaixa, DateTime data)
    {
        var caixa = await _context.CaixasBanco.SingleAsync(x => x.IdCaixaBanco == idCaixa);
        caixa.UltimaDataConferida = data;
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
    }
}
