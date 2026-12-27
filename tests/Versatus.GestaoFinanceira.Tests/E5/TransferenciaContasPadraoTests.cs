using FluentAssertions;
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
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E5;

/// <summary>
/// E5-T04d2 — valores padrão da transferência entre contas (OP-E5-40, VAL-E5-84/85): contas e operações ao executar
/// cada ação, travas com domínio, usuário vinculado ao caixa/banco, sugestões recusadas e as trocas de campo. Um
/// cadastro em memória coerente alimenta a porta e o validador real da E5-T04d1.
/// </summary>
public sealed partial class TransferenciaContasPadraoTests
{
    private const int Empresa = 1, Filial = 10, Usuario = 5;

    // Contas: caixas 1 e 2 Normal, 3 Cofre; bancos 4 e 5 conta corrente; 7 investimento vinculado à 4.
    private const int Caixa1 = 1, Caixa2 = 2, Cofre = 3, Banco4 = 4, Banco5 = 5, Invest7 = 7;

    // Operações: 100 caixa (→ banco 200); 200 banco (→ caixa 100, → investimento 201); 201 banco de investimento (→ banco 200).
    private const int OpCaixa = 100, OpBanco = 200, OpInvest = 201, OpReceber = 300;

    private sealed record Conta(int Id, ContaTipo Tipo, TipoContaCaixa? CaixaTipo = null, TipoContaBancaria? BancoTipo = null,
        bool Ativo = true, string? Usuarios = null, int? Vinculada = null);

    private readonly List<Conta> _contas =
    [
        new(Caixa1, ContaTipo.Caixa, TipoContaCaixa.Normal),
        new(Caixa2, ContaTipo.Caixa, TipoContaCaixa.Normal),
        new(Cofre, ContaTipo.Caixa, TipoContaCaixa.Cofre),
        new(Banco4, ContaTipo.Banco, BancoTipo: TipoContaBancaria.ContaCorrente),
        new(Banco5, ContaTipo.Banco, BancoTipo: TipoContaBancaria.ContaCorrente),
        new(Invest7, ContaTipo.Banco, BancoTipo: TipoContaBancaria.Investimento, Vinculada: Banco4),
    ];

    private readonly Dictionary<int, (OperacaoTransferenciaInfo Info, bool ContaInvestimento)> _operacoes = new()
    {
        [OpCaixa] = (new OperacaoTransferenciaInfo(OpCaixa, (int)OperacaoTipo.Caixa, null, null, null, OpBanco), false),
        [OpBanco] = (new OperacaoTransferenciaInfo(OpBanco, (int)OperacaoTipo.Banco, OpInvest, null, OpCaixa, null), false),
        [OpInvest] = (new OperacaoTransferenciaInfo(OpInvest, (int)OperacaoTipo.Banco, null, OpBanco, null, null), true),
        [OpReceber] = (new OperacaoTransferenciaInfo(OpReceber, (int)OperacaoTipo.Receber, null, null, null, null), false),
    };

    private readonly Dictionary<string, string?> _parametros = new()
    {
        [TransferenciaContasPadraoService.ParametroContaCaixaPadrao] = "1",
        [TransferenciaContasPadraoService.ParametroContaBancoPadrao] = "4",
        [TransferenciaContasPadraoService.ParametroContaCaixaCofrePadrao] = "3",
        [TransferenciaContasPadraoService.ParametroOperacaoEntreCaixas] = "100",
        [TransferenciaContasPadraoService.ParametroOperacaoEntreBancos] = "200",
        [TransferenciaContasPadraoService.ParametroOperacaoCaixaBanco] = "100",
        [TransferenciaContasPadraoService.ParametroOperacaoBancoCaixa] = "200",
        [TransferenciaContasPadraoService.ParametroOperacaoCaixaCofreCaixa] = "100",
        [TransferenciaContasPadraoService.ParametroOperacaoContaInvestimento] = "200",
        [TransferenciaContasPadraoService.ParametroOperacaoInvestimentoConta] = "201",
    };

    private readonly Mock<IPeriodosAbertosService> _periodos = new();
    private readonly Mock<ICaixaBancoService> _caixaService = new();
    private readonly Mock<IContextoExecucao> _contexto = new();

    public TransferenciaContasPadraoTests()
    {
        _contexto.SetupGet(x => x.IdEmpresa).Returns(Empresa);
        _contexto.SetupGet(x => x.IdFilial).Returns(Filial);
        _contexto.SetupGet(x => x.IdUsuario).Returns(Usuario);
        _periodos.Setup(x => x.ValidarPeriodoAbertoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(PeriodoStatus.NaoAplicavel);
        _caixaService.Setup(x => x.ValidarCaixaPeriodoAsync(It.IsAny<CaixaBanco>(), It.IsAny<CancellationToken>())).ReturnsAsync(ValidationResult.Ok());
    }

    private static readonly DateTime Hoje = DateTime.Today;

    private bool PossuiVinculada(int id) => _contas.Any(c => c.Vinculada == id);

    private TransferenciaContasPadraoService Servico()
    {
        var cadastro = new Mock<ITransferenciaCadastroConsulta>();
        cadastro.Setup(x => x.ObterContaAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) => _contas.Where(c => c.Id == id)
                .Select(c => new CaixaBancoTransferenciaInfo(c.Id, c.Tipo, c.CaixaTipo, c.BancoTipo, PossuiVinculada(c.Id), c.Vinculada))
                .FirstOrDefault());
        cadastro.Setup(x => x.ObterPrimeiraContaAsync(It.IsAny<FiltroContaTransferencia>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((FiltroContaTransferencia f, CancellationToken _) => _contas
                .Where(c => c.Ativo && c.Tipo == f.TipoConta)
                .Where(c => f.IdCaixaBanco is null || c.Id == f.IdCaixaBanco)
                .Where(c => f.ContaCaixaTipo is null || c.CaixaTipo == f.ContaCaixaTipo)
                .Where(c => f.ContaBancariaTipo is null || c.BancoTipo == f.ContaBancariaTipo)
                .Where(c => !f.UsaCaixaVinculado || c.Usuarios is null || c.Usuarios.Contains($"|{Usuario}|"))
                .Where(c => f.PossuiContaVinculada is null || PossuiVinculada(c.Id) == f.PossuiContaVinculada)
                .Where(c => f.IdContaBancariaVinculada is null || c.Vinculada == f.IdContaBancariaVinculada)
                .OrderBy(c => c.Id).Select(c => (int?)c.Id).FirstOrDefault());
        cadastro.Setup(x => x.ObterOperacaoAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) => _operacoes.TryGetValue(id, out var o) ? o.Info : null);

        var caixas = new Mock<ICaixaBancoRepository>();
        caixas.Setup(x => x.ObterAsync(It.IsAny<int>(), Filial, It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, int _, CancellationToken _) => _contas.Where(c => c.Id == id)
                .Select(c => new CaixaBanco { IdCaixaBanco = c.Id, IdFilial = Filial, TipoConta = c.Tipo, TipoContaCaixa = c.CaixaTipo }).FirstOrDefault());
        var contasBancarias = new Mock<IContaBancariaRepository>();
        contasBancarias.Setup(x => x.ObterAsync(It.IsAny<int>(), Filial, It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, int _, CancellationToken _) => _contas.Where(c => c.Id == id && c.BancoTipo is not null)
                .Select(c => new ContaBancaria { IdCaixaBanco = c.Id, IdFilial = Filial, ContaBancariaTipo = c.BancoTipo!.Value }).FirstOrDefault());
        contasBancarias.Setup(x => x.PossuiContaVinculadaAsync(It.IsAny<int>(), Filial, It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, int _, CancellationToken _) => PossuiVinculada(id));
        var operacoesMovimento = new Mock<IMovimentoCadastroConsulta>();
        operacoesMovimento.Setup(x => x.ObterOperacaoAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) => _operacoes.TryGetValue(id, out var o)
                ? new OperacaoMovimentoInfo(id, o.Info.IdTipoOperacao, true, null, null, false, null, null, false, false, o.ContaInvestimento, false, false)
                : null);

        var parametros = new Mock<IParametroRepository>();
        parametros.Setup(x => x.GetParametroValorAsync(It.IsAny<string>(), Empresa, Filial, It.IsAny<CancellationToken>()))
            .ReturnsAsync((string nome, int _, int _, CancellationToken _) => _parametros.GetValueOrDefault(nome));

        var validador = new TransferenciaContasService(caixas.Object, contasBancarias.Object, _caixaService.Object, operacoesMovimento.Object,
            _periodos.Object, _contexto.Object);
        return new TransferenciaContasPadraoService(cadastro.Object, validador, _periodos.Object, parametros.Object, _contexto.Object);
    }

    private Task<Result<EstadoTransferencia>> Executar(AcaoTransferencia acao) => Servico().ExecutarAsync(acao, Hoje, 100m);

    private void PeriodoAberto(int idCaixa)
    {
        _periodos.Setup(x => x.ValidarPeriodoAbertoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(PeriodoStatus.Aberto);
        _periodos.Setup(x => x.RetornarIdCaixaBancoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(idCaixa);
    }

    private static string Erro<T>(Result<T> r) => r.Errors.Single().Mensagem;

    // ---- Executar por ação (OP-E5-40) -------------------------------------------------------------------------

    public static TheoryData<AcaoTransferencia, int?, int?, int?, int?> Padroes => new()
    {
        // ação, conta origem, operação origem, conta destino, operação destino
        { AcaoTransferencia.Caixas, Caixa1, OpCaixa, null, null },
        { AcaoTransferencia.Contas, Banco4, OpBanco, null, null },        // DÚVIDA-E5-10: destino fica para o usuário
        { AcaoTransferencia.Deposito, Caixa1, OpCaixa, Banco4, OpBanco },
        { AcaoTransferencia.Saque, Banco4, OpBanco, Caixa1, OpCaixa },
        { AcaoTransferencia.CaixaCofre, Caixa1, OpCaixa, Cofre, OpCaixa },
        { AcaoTransferencia.CofreCaixa, Cofre, OpCaixa, Caixa1, OpCaixa },
        { AcaoTransferencia.AplicacaoContaInvestimento, Banco4, OpBanco, Invest7, OpInvest },
        { AcaoTransferencia.ResgateContaInvestimento, Invest7, OpInvest, Banco4, OpBanco },
    };

    [Theory]
    [MemberData(nameof(Padroes))]
    public async Task OP_E5_40_contas_e_operacoes_padrao_por_acao(AcaoTransferencia acao, int? origem, int? opOrigem, int? destino, int? opDestino)
    {
        var r = await Executar(acao);

        r.IsSuccess.Should().BeTrue();
        r.Value.Should().BeEquivalentTo(new EstadoTransferencia(acao, origem, opOrigem, destino, opDestino));
        r.Value!.Avisos.Should().BeEmpty();
    }

    [Fact]
    public async Task OP_E5_40_executar_valida_antes_a_execucao()
    {
        var r = await Servico().ExecutarAsync(AcaoTransferencia.Contas, Hoje, 0m);

        Erro(r).Should().Be("Deve ser informado o valor para transferência.");
        Erro(await Servico().ExecutarAsync(null, Hoje, 10m)).Should().Be("Deve ser selecionado a ação da transferência.");
    }

    [Fact]
    public async Task OP_E5_40_sem_parametro_de_operacao_as_operacoes_ficam_vazias()
    {
        _parametros[TransferenciaContasPadraoService.ParametroOperacaoCaixaBanco] = null;
        _parametros[TransferenciaContasPadraoService.ParametroOperacaoBancoCaixa] = "999";   // operação inexistente

        (await Executar(AcaoTransferencia.Deposito)).Value.Should().BeEquivalentTo(new EstadoTransferencia(AcaoTransferencia.Deposito, Caixa1, null, Banco4, null));
        (await Executar(AcaoTransferencia.Saque)).Value.Should().BeEquivalentTo(new EstadoTransferencia(AcaoTransferencia.Saque, Banco4, null, Caixa1, null));
    }

    [Fact]
    public async Task OP_E5_40_sem_parametro_de_conta_a_primeira_conta_do_tipo()
    {
        _parametros[TransferenciaContasPadraoService.ParametroContaCaixaPadrao] = null;
        _parametros[TransferenciaContasPadraoService.ParametroContaBancoPadrao] = "0";
        _parametros[TransferenciaContasPadraoService.ParametroContaCaixaCofrePadrao] = null;
        _contas.RemoveAll(c => c.Id == Caixa1);

        var deposito = (await Executar(AcaoTransferencia.Deposito)).Value!;
        deposito.IdCaixaBancoOrigem.Should().Be(Caixa2);
        deposito.IdCaixaBancoDestino.Should().Be(Banco4);

        // Sem a conta padrão, a aplicação pega a 1ª conta corrente com investimento vinculado.
        (await Executar(AcaoTransferencia.AplicacaoContaInvestimento)).Value!.IdCaixaBancoOrigem.Should().Be(Banco4);
        (await Executar(AcaoTransferencia.CofreCaixa)).Value!.IdCaixaBancoOrigem.Should().Be(Cofre);
    }

    [Fact]
    public async Task OP_E5_40_conta_padrao_de_tipo_errado_e_trocada_pela_primeira_do_tipo()
    {
        _parametros[TransferenciaContasPadraoService.ParametroContaBancoPadrao] = "7";   // investimento, não conta corrente

        (await Executar(AcaoTransferencia.Deposito)).Value!.IdCaixaBancoDestino.Should().Be(Banco4);
        (await Executar(AcaoTransferencia.Contas)).Value!.IdCaixaBancoOrigem.Should().Be(Banco4);
    }

    [Fact]
    public async Task OP_E5_40_conta_inativa_nao_e_sugerida()
    {
        _parametros[TransferenciaContasPadraoService.ParametroContaCaixaCofrePadrao] = null;
        _contas[2] = _contas[2] with { Ativo = false };   // o cofre

        Erro(await Executar(AcaoTransferencia.CaixaCofre))
            .Should().Be("Para ação 'Transferência caixa cofre', deve ter conta caixa do tipo 'Cofre' cadastrada e ativa\r\n" +
                         "e disponível ao usuário se trabalha com usuário vinculado ao caixa/banco.");
    }

    // ---- Domínio (travas) -------------------------------------------------------------------------------------

    [Fact]
    public async Task OP_E5_40_com_dominio_o_caixa_do_periodo_travado()
    {
        PeriodoAberto(Caixa2);

        (await Executar(AcaoTransferencia.Deposito)).Value.Should().BeEquivalentTo(
            new EstadoTransferencia(AcaoTransferencia.Deposito, Caixa2, OpCaixa, Banco4, OpBanco, OrigemTravada: true));
        (await Executar(AcaoTransferencia.Saque)).Value.Should().BeEquivalentTo(
            new EstadoTransferencia(AcaoTransferencia.Saque, Banco4, OpBanco, Caixa2, OpCaixa, DestinoTravada: true));
        (await Executar(AcaoTransferencia.CaixaCofre)).Value.Should().BeEquivalentTo(
            new EstadoTransferencia(AcaoTransferencia.CaixaCofre, Caixa2, OpCaixa, Cofre, OpCaixa, OrigemTravada: true));
        (await Executar(AcaoTransferencia.CofreCaixa)).Value.Should().BeEquivalentTo(
            new EstadoTransferencia(AcaoTransferencia.CofreCaixa, Cofre, OpCaixa, Caixa2, OpCaixa, DestinoTravada: true));
    }

    [Fact]
    public async Task OP_E5_40_com_dominio_a_aplicacao_usa_a_conta_padrao_sem_mais_filtro()
    {
        PeriodoAberto(Caixa2);

        (await Executar(AcaoTransferencia.AplicacaoContaInvestimento)).Value!.IdCaixaBancoOrigem.Should().Be(Banco4);
        (await Executar(AcaoTransferencia.Contas)).Value!.OrigemTravada.Should().BeFalse();
    }

    // ---- Usuário vinculado ao caixa/banco ---------------------------------------------------------------------

    [Fact]
    public async Task OP_E5_40_usuario_vinculado_filtra_as_contas_do_usuario()
    {
        _parametros[TransferenciaContasPadraoService.ParametroVinculaCaixaBancoUsuario] = "True";
        _parametros[TransferenciaContasPadraoService.ParametroContaCaixaPadrao] = null;
        _contas[0] = _contas[0] with { Usuarios = "|9|" };          // caixa 1 de outro usuário
        _contas[1] = _contas[1] with { Usuarios = $"|{Usuario}|" }; // caixa 2 do usuário

        (await Executar(AcaoTransferencia.Caixas)).Value!.IdCaixaBancoOrigem.Should().Be(Caixa2);
        (await Executar(AcaoTransferencia.Deposito)).Value!.IdCaixaBancoOrigem.Should().Be(Caixa2);
    }

    [Fact]
    public async Task OP_E5_40_usuario_vinculado_com_caixa_padrao_de_outro_usuario_usa_o_padrao_como_no_legado()
    {
        _parametros[TransferenciaContasPadraoService.ParametroVinculaCaixaBancoUsuario] = "True";
        _contas[0] = _contas[0] with { Usuarios = "|9|" };

        // GetTransferenciaCaixaBanco: o filtro do usuário não acha o padrão e a conferência seguinte o aceita pelo tipo.
        (await Executar(AcaoTransferencia.Caixas)).Value!.IdCaixaBancoOrigem.Should().Be(Caixa1);
    }

    [Fact]
    public async Task OP_E5_40_usuario_vinculado_na_aplicacao_nunca_devolve_a_conta_padrao_direta()
    {
        _parametros[TransferenciaContasPadraoService.ParametroVinculaCaixaBancoUsuario] = "True";
        _contas.Add(new Conta(8, ContaTipo.Banco, BancoTipo: TipoContaBancaria.Investimento, Vinculada: Banco5));
        _parametros[TransferenciaContasPadraoService.ParametroContaBancoPadrao] = "5";

        // O padrão (5) tem vínculo, mas o filtro com id exige PossuiContaVinculada = falso: cai na 1ª com vínculo (4).
        var r = (await Executar(AcaoTransferencia.AplicacaoContaInvestimento)).Value!;
        r.IdCaixaBancoOrigem.Should().Be(Banco4);
        r.IdCaixaBancoDestino.Should().Be(Invest7);
    }

    // ---- VAL-E5-84 --------------------------------------------------------------------------------------------

    private const string Sufixo = "\r\ne disponível ao usuário se trabalha com usuário vinculado ao caixa/banco.";

    [Fact]
    public async Task VAL_E5_84_aplicacao_sem_conta_corrente_com_investimento()
    {
        _contas.RemoveAll(c => c.Id == Invest7);

        Erro(await Executar(AcaoTransferencia.AplicacaoContaInvestimento)).Should().Be(
            "Para ação 'Aplicação conta investimento', deve ter conta de investimento cadastrada e ativa\r\n" +
            "e vinculada a uma conta bancária ativa e disponível ao usuário se trabalha com usuário vinculado ao caixa/banco.");
    }

    [Fact]
    public async Task VAL_E5_84_resgate_sem_conta_de_investimento()
    {
        _contas.RemoveAll(c => c.Id == Invest7);

        Erro(await Executar(AcaoTransferencia.ResgateContaInvestimento))
            .Should().Be("Para ação 'Resgate conta investimento', deve ter conta de investimento cadastrada e ativa" + Sufixo);
    }

    [Theory]
    [InlineData(AcaoTransferencia.CaixaCofre, "Transferência caixa cofre")]
    [InlineData(AcaoTransferencia.CofreCaixa, "Transferência cofre caixa")]
    public async Task VAL_E5_84_caixa_cofre_sem_caixa_normal_e_sem_cofre(AcaoTransferencia acao, string texto)
    {
        _contas.RemoveAll(c => c.Id == Cofre);
        Erro(await Executar(acao)).Should().Be(acao == AcaoTransferencia.CaixaCofre
            ? $"Para ação '{texto}', deve ter conta caixa do tipo 'Cofre' cadastrada e ativa" + Sufixo
            // Na ordem do legado a origem vem antes: no cofre→caixa a origem é o cofre, com o texto do caixa Normal.
            : $"Para ação '{texto}', deve ter conta caixa do tipo 'Normal' cadastrada e ativa" + Sufixo);
    }

    [Fact]
    public async Task VAL_E5_84_deposito_sem_caixa_e_sem_banco()
    {
        _contas.RemoveAll(c => c.Id is Banco4 or Banco5);
        Erro(await Executar(AcaoTransferencia.Deposito))
            .Should().Be("Para ação 'Depósito (caixa a banco)', deve ter conta bancária do tipo 'Conta corrente' cadastrada e ativa" + Sufixo);

        _contas.RemoveAll(c => c.Tipo == ContaTipo.Caixa);
        Erro(await Executar(AcaoTransferencia.Deposito))
            .Should().Be("Para ação 'Depósito (caixa a banco)', deve ter conta caixa do tipo 'Normal' cadastrada e ativa" + Sufixo);
    }

    [Fact]
    public async Task VAL_E5_84_saque_usa_os_textos_por_posicao_como_o_legado()
    {
        // Sem banco: a origem do saque (banco) falta, e o texto é o do caixa Normal.
        _contas.RemoveAll(c => c.Id is Banco4 or Banco5);
        Erro(await Executar(AcaoTransferencia.Saque))
            .Should().Be("Para ação 'Saque (banco a caixa)', deve ter conta caixa do tipo 'Normal' cadastrada e ativa" + Sufixo);
    }

    [Fact]
    public async Task VAL_E5_84_entre_caixas_e_entre_contas()
    {
        _contas.RemoveAll(c => c.Tipo == ContaTipo.Caixa && c.CaixaTipo == TipoContaCaixa.Normal);
        Erro(await Executar(AcaoTransferencia.Caixas))
            .Should().Be("Para ação 'Transferência entre caixas', deve ter conta caixa do tipo 'Normal' cadastrada e ativa" + Sufixo);

        _contas.RemoveAll(c => c.BancoTipo == TipoContaBancaria.ContaCorrente);
        Erro(await Executar(AcaoTransferencia.Contas))
            .Should().Be("Para ação 'Transferência entre contas', deve ter conta bancária do tipo 'Conta corrente' cadastrada e ativa" + Sufixo);
    }

    // ---- VAL-E5-85 --------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(AcaoTransferencia.AplicacaoContaInvestimento, "Para ação 'Aplicação conta investimento', a operação configurada no parâmetro deve ser do tipo 'Banco'.")]
    [InlineData(AcaoTransferencia.ResgateContaInvestimento, "Para ação 'Resgate conta investimento', a operação configurada no parâmetro deve ser do tipo 'Banco'.")]
    [InlineData(AcaoTransferencia.Saque, "Para ação 'Saque (banco a caixa)', a operação configurada no parâmetro deve ser do tipo 'Banco'.")]
    [InlineData(AcaoTransferencia.Contas, "Para ação 'Transferência entre contas', a operação configurada no parâmetro deve ser do tipo 'Banco'.")]
    public async Task VAL_E5_85_operacao_do_parametro_deve_ser_banco(AcaoTransferencia acao, string mensagem)
    {
        foreach (var nome in new[] { TransferenciaContasPadraoService.ParametroOperacaoContaInvestimento, TransferenciaContasPadraoService.ParametroOperacaoInvestimentoConta,
                     TransferenciaContasPadraoService.ParametroOperacaoBancoCaixa, TransferenciaContasPadraoService.ParametroOperacaoEntreBancos })
            _parametros[nome] = OpCaixa.ToString();

        Erro(await Executar(acao)).Should().Be(mensagem);
    }

    [Theory]
    [InlineData(AcaoTransferencia.CaixaCofre, "Para ação 'Transferência caixa cofre', a operação configurada no parâmetro deve ser do tipo 'Caixa'.")]
    [InlineData(AcaoTransferencia.CofreCaixa, "Para ação 'Transferência cofre caixa', a operação configurada no parâmetro deve ser do tipo 'Caixa'.")]
    [InlineData(AcaoTransferencia.Deposito, "Para ação 'Depósito (caixa a banco)', a operação configurada no parâmetro deve ser do tipo 'Caixa'.")]
    [InlineData(AcaoTransferencia.Caixas, "Para ação 'Transferência entre caixas', a operação configurada no parâmetro deve ser do tipo 'Caixa'.")]
    public async Task VAL_E5_85_operacao_do_parametro_deve_ser_caixa(AcaoTransferencia acao, string mensagem)
    {
        foreach (var nome in new[] { TransferenciaContasPadraoService.ParametroOperacaoCaixaCofreCaixa, TransferenciaContasPadraoService.ParametroOperacaoCaixaBanco,
                     TransferenciaContasPadraoService.ParametroOperacaoEntreCaixas })
            _parametros[nome] = OpBanco.ToString();

        Erro(await Executar(acao)).Should().Be(mensagem);
    }

    [Fact]
    public async Task VAL_E5_85_operacao_do_parametro_sem_a_operacao_derivada()
    {
        _operacoes[OpCaixa] = (_operacoes[OpCaixa].Info with { IdOperacaoBancoMovtoCaixa = null }, false);
        _operacoes[OpBanco] = (_operacoes[OpBanco].Info with { IdOperacaoContaInvestimento = null, IdOperacaoCaixaMovtoFinanceiro = null }, false);
        _operacoes[OpInvest] = (_operacoes[OpInvest].Info with { IdOperacaoBancoMovimento = null }, true);

        Erro(await Executar(AcaoTransferencia.AplicacaoContaInvestimento))
            .Should().Be("Para ação 'Aplicação conta investimento', a operação configurada no parâmetro deve ter uma conta de investimento informada.");
        Erro(await Executar(AcaoTransferencia.ResgateContaInvestimento))
            .Should().Be("Para ação 'Resgate conta investimento', a operação configurada no parâmetro deve ter uma conta de movimento para banco informada.");
        Erro(await Executar(AcaoTransferencia.Deposito))
            .Should().Be("Para ação 'Depósito (caixa a banco)', a operação configurada no parâmetro deve ter uma operação de banco informada.");
        Erro(await Executar(AcaoTransferencia.Saque))
            .Should().Be("Para ação 'Saque (banco a caixa)', a operação configurada no parâmetro deve ter uma operação de caixa informada.");
    }

    // ---- Sugestões recusadas pelos lookups (avisos) -----------------------------------------------------------

    [Fact]
    public async Task OP_E5_40_conta_sugerida_recusada_vira_aviso_e_limpa_o_destino()
    {
        // GetCaixaCofre usa o caixa padrão sem conferir o tipo: um banco é sugerido e o lookup da origem o recusa.
        _parametros[TransferenciaContasPadraoService.ParametroContaCaixaPadrao] = Banco4.ToString();

        var r = (await Executar(AcaoTransferencia.CaixaCofre)).Value!;

        r.IdCaixaBancoOrigem.Should().BeNull();
        r.IdCaixaBancoDestino.Should().BeNull();
        r.Avisos.Should().Equal("Deve ser informada uma conta do tipo 'Caixa'.");
    }

    [Fact]
    public async Task OP_E5_40_operacao_sugerida_recusada_vira_aviso()
    {
        // A operação de caixa do depósito aponta para uma operação de banco com "Conta investimento" marcada: o lookup do
        // destino (banco) a recusa (VAL-E5-82), e o destino fica sem operação.
        _operacoes[OpCaixa] = (_operacoes[OpCaixa].Info with { IdOperacaoBancoMovtoCaixa = OpInvest }, false);

        var r = (await Executar(AcaoTransferencia.Deposito)).Value!;

        r.IdOperacaoOrigem.Should().Be(OpCaixa);
        r.IdOperacaoDestino.Should().BeNull();
        r.Avisos.Should().Equal("Para a operação bancária do destino, deve ser informado operação com a opção 'Conta investimento' DESMARCADA.");
    }

    // ---- Trocas de campo --------------------------------------------------------------------------------------

    [Fact]
    public async Task Troca_da_conta_de_origem_no_resgate_sugere_o_destino_e_as_operacoes()
    {
        var r = await Servico().AlterarContaOrigemAsync(new EstadoTransferencia(AcaoTransferencia.ResgateContaInvestimento), Invest7);

        r.Value.Should().BeEquivalentTo(new EstadoTransferencia(AcaoTransferencia.ResgateContaInvestimento, Invest7, OpInvest, Banco4, OpBanco));
    }

    [Fact]
    public async Task Troca_da_conta_de_origem_na_aplicacao_sugere_a_conta_de_investimento()
    {
        var r = await Servico().AlterarContaOrigemAsync(new EstadoTransferencia(AcaoTransferencia.AplicacaoContaInvestimento), Banco4);

        r.Value.Should().BeEquivalentTo(new EstadoTransferencia(AcaoTransferencia.AplicacaoContaInvestimento, Banco4, OpBanco, Invest7, OpInvest));
    }

    [Fact]
    public async Task Troca_da_conta_de_origem_fora_do_resgate_e_da_aplicacao_limpa_a_operacao_do_destino()
    {
        var antes = new EstadoTransferencia(AcaoTransferencia.CaixaCofre, Caixa1, OpCaixa, Cofre, OpCaixa);

        // SetOperacaoDefaultDestino só deriva na aplicação, no resgate, no saque e no depósito (comportamento do legado).
        var r = await Servico().AlterarContaOrigemAsync(antes, Caixa2);

        r.Value.Should().BeEquivalentTo(antes with { IdCaixaBancoOrigem = Caixa2, IdOperacaoDestino = null });
    }

    [Fact]
    public async Task Troca_da_conta_de_origem_recusada_ou_vazia()
    {
        var antes = new EstadoTransferencia(AcaoTransferencia.Deposito, Caixa1, OpCaixa, Banco4, OpBanco);

        Erro(await Servico().AlterarContaOrigemAsync(antes, Banco5)).Should().Be("Deve ser informada uma conta do tipo 'Caixa'.");

        var vazia = (await Servico().AlterarContaOrigemAsync(antes, null)).Value!;
        vazia.IdCaixaBancoOrigem.Should().BeNull();
        vazia.IdCaixaBancoDestino.Should().BeNull();
        vazia.IdOperacaoOrigem.Should().Be(OpCaixa);
    }

    [Fact]
    public async Task Troca_da_conta_de_destino_sugere_a_operacao_do_destino()
    {
        var deposito = await Servico().AlterarContaDestinoAsync(new EstadoTransferencia(AcaoTransferencia.Deposito, Caixa1, OpCaixa), Banco5);
        deposito.Value.Should().BeEquivalentTo(new EstadoTransferencia(AcaoTransferencia.Deposito, Caixa1, OpCaixa, Banco5, OpBanco));

        // Entre contas: ao escolher o destino, a operação do parâmetro também vai para o destino.
        var contas = await Servico().AlterarContaDestinoAsync(new EstadoTransferencia(AcaoTransferencia.Contas, Banco4, OpBanco), Banco5);
        contas.Value!.IdOperacaoDestino.Should().Be(OpBanco);

        Erro(await Servico().AlterarContaDestinoAsync(new EstadoTransferencia(AcaoTransferencia.Contas), Caixa1))
            .Should().Be("Deve ser informada uma conta do tipo 'Banco'.");
    }

    [Fact]
    public async Task Troca_da_operacao_de_origem_sugere_a_do_destino()
    {
        var saque = await Servico().AlterarOperacaoOrigemAsync(new EstadoTransferencia(AcaoTransferencia.Saque, Banco4, null, Caixa1), OpBanco);
        saque.Value!.IdOperacaoDestino.Should().Be(OpCaixa);

        // Sem conta no destino, a operação do destino fica vazia.
        var semDestino = await Servico().AlterarOperacaoOrigemAsync(new EstadoTransferencia(AcaoTransferencia.Saque, Banco4, null, null, OpCaixa), OpBanco);
        semDestino.Value!.IdOperacaoDestino.Should().BeNull();

        Erro(await Servico().AlterarOperacaoOrigemAsync(new EstadoTransferencia(AcaoTransferencia.Saque, Banco4), OpCaixa))
            .Should().Be("Para a operação origem '100', deve ser do tipo 'Banco'.");
    }
}
