using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Moq;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Handlers.Movimentos;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.Bancos;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Dominio;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.GestaoFinanceira.Infrastructure;
using Versatus.GestaoFinanceira.Infrastructure.Repositories;
using Versatus.SharedKernel.Enums;
using DominioEntidade = Versatus.GestaoFinanceira.Domain.Dominio.Dominio;

namespace Versatus.GestaoFinanceira.Tests.E5;

/// <summary>
/// E5-T06b — handlers do movimento (matriz-rot.md#E5): OP-E5-01 (incluir), 02 (alterar), 03 (excluir), 09 (cheque
/// emitido), 15 (linha do período), 16 (porta do E2), 17/18 (movimento de entidade e adiantamento: porta pendente),
/// 43 (lançamento manual) e a confirmação do saldo (DÚVIDA-E5-12 / VAL-E5-26). Movimento e caixas num banco InMemory;
/// a gravação do saldo, os períodos e os cadastros do MOD-02 simulados. A trigger (OP-E5-14), o SQL do saldo e o
/// rollback ficam no teste BancoReal (MovimentoHandlersBancoRealTests).
/// </summary>
public sealed partial class MovimentoHandlersTests : IDisposable
{
    private const int Empresa = 1;
    private const int Filial = 10;
    private const int Usuario = 5;

    private const int Caixa = 1;
    private const int Banco = 2;

    private const int OpCaixa = 100;
    private const int OpBanco = 200;
    private const int OpComEntidade = 300;

    private const int Periodo = 4;
    private const int FormaDinheiro = 1;
    private const int PrimeiroSequencial = 7001;

    private static readonly DateTime Data = new(2026, 12, 20);

    private readonly string _banco = Guid.NewGuid().ToString();
    private readonly InMemoryDatabaseRoot _raiz = new();
    private readonly GestaoFinanceiraDbContext _context;
    private readonly GestaoFinanceiraReadDbContext _readContext;
    private readonly RepositorioMovimentoTeste _repositorio;
    private readonly Mock<ICaixaBancoService> _caixaService = new();
    private readonly Mock<IPeriodosAbertosService> _periodos = new();
    private readonly Mock<IDominioRepository> _dominios = new();
    private readonly Mock<IDataBloqueioPorta> _bloqueio = new();
    private readonly Mock<IMovimentoCadastroConsulta> _cadastro = new();
    private readonly Mock<ICadastroDocumentoConsulta> _cadastroDocumento = new();
    private readonly Mock<IParametroRepository> _parametros = new();
    private readonly Mock<IFormaPagamentoCadastroConsulta> _formas = new();
    private readonly Mock<IDominioPeriodoRepository> _dominioPeriodo = new();
    private readonly Mock<ISaldoCaixaBancoGravacao> _gravacaoSaldo = new();
    private readonly Mock<IGeradorSequencial> _sequencial = new();
    private readonly Mock<IContextoExecucao> _contexto = new();
    private readonly List<(ItemSaldoCaixa Item, IReadOnlyDictionary<string, decimal> Valores)> _saldos = [];
    private int _proximo = PrimeiroSequencial;

    public MovimentoHandlersTests()
    {
        _context = new GestaoFinanceiraDbContext(new DbContextOptionsBuilder<GestaoFinanceiraDbContext>()
            .UseInMemoryDatabase(_banco, _raiz)
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options);
        _readContext = new GestaoFinanceiraReadDbContext(new DbContextOptionsBuilder<GestaoFinanceiraReadDbContext>()
            .UseInMemoryDatabase(_banco, _raiz)
            .Options);
        _repositorio = new RepositorioMovimentoTeste(new MovimentoFinanceiroRepository(_context, _readContext));

        _context.CaixasBanco.AddRange(
            new CaixaBanco { IdCaixaBanco = Caixa, IdFilial = Filial, Descricao = "CAIXA LOJA", TipoConta = ContaTipo.Caixa, Ativo = true, TipoContaCaixa = TipoContaCaixa.Normal },
            new CaixaBanco { IdCaixaBanco = Banco, IdFilial = Filial, Descricao = "BANCO CC", TipoConta = ContaTipo.Banco, Ativo = true });
        _context.ContasBancarias.Add(
            new ContaBancaria { IdCaixaBanco = Banco, IdFilial = Filial, IdAgencia = 1, NumeroConta = "111", ContaBancariaTipo = TipoContaBancaria.ContaCorrente });
        _context.SaveChanges();

        _contexto.SetupGet(x => x.IdEmpresa).Returns(Empresa);
        _contexto.SetupGet(x => x.IdFilial).Returns(Filial);
        _contexto.SetupGet(x => x.IdUsuario).Returns(Usuario);

        Status(PeriodoStatus.NaoAplicavel);
        _periodos.Setup(x => x.PodeEditarCaixaBancoAsync(true, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _periodos.Setup(x => x.RetornarIdCaixaBancoDoPeriodoAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(Caixa);
        _periodos.Setup(x => x.RetornarIdPeriodoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Result<int?>.Ok(Periodo));
        _caixaService.Setup(x => x.ValidarControleCaixaBancoAsync(It.IsAny<PeriodoStatus>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ValidationResult.Ok());
        _caixaService.Setup(x => x.ValidarCaixaPeriodoAsync(It.IsAny<CaixaBanco>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ValidationResult.Ok());
        _cadastro.Setup(x => x.ExisteFormaPagamentoDoTipoAsync(FormaPagtoTipo.Dinheiro, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _formas.Setup(x => x.ObterFormaPagamentoDoTipoAsync(FormaPagtoTipo.Dinheiro, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FormaPagamentoInfo(FormaDinheiro, "DINHEIRO", FormaPagtoTipo.Dinheiro, true, false, false, null));
        _formas.Setup(x => x.ObterFormaPagamentoAsync(FormaDinheiro, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FormaPagamentoInfo(FormaDinheiro, "DINHEIRO", FormaPagtoTipo.Dinheiro, true, false, false, null));

        Operacao(OpCaixa, OperacaoTipo.Caixa, natureza: NaturezaTipo.Credora, historico: "SUPRIMENTO");
        Operacao(OpBanco, OperacaoTipo.Banco);
        Operacao(OpComEntidade, OperacaoTipo.Caixa, movtoEntidade: true);

        _sequencial.Setup(x => x.ProximoAsync(It.IsAny<string>(), SequencialTipo.Filial, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => _proximo++);
        _gravacaoSaldo.Setup(x => x.SomarNaDataAsync(It.IsAny<ItemSaldoCaixa>(), It.IsAny<IReadOnlyDictionary<string, decimal>>(), It.IsAny<CancellationToken>()))
            .Callback((ItemSaldoCaixa item, IReadOnlyDictionary<string, decimal> valores, CancellationToken _) => _saldos.Add((item, valores)))
            .ReturnsAsync(1);
    }

    public void Dispose()
    {
        _context.Dispose();
        _readContext.Dispose();
    }

    // ---- montagem -------------------------------------------------------------------------------

    private MovimentoFinanceiroService Servico()
        => new(_repositorio, new CaixaBancoRepository(_context, _readContext), new ContaBancariaRepository(_context, _readContext),
            _caixaService.Object, _periodos.Object, _dominios.Object, _bloqueio.Object, _cadastro.Object, _cadastroDocumento.Object,
            new RateioMovimentoPendente(), _parametros.Object, _contexto.Object);

    private MovimentoFinanceiroPersistencia Persistencia(MovimentoFinanceiroService servico)
        => new(servico, _repositorio, _cadastro.Object, _formas.Object, _periodos.Object,
            new DominioPeriodoFormaPagtoService(_dominioPeriodo.Object, _periodos.Object, _parametros.Object, _sequencial.Object, _contexto.Object),
            _dominioPeriodo.Object, new CaixaBancoRepository(_context, _readContext), _sequencial.Object, _contexto.Object);

    private SaldoCaixaBancoPersistencia Saldo() => new(_gravacaoSaldo.Object);

    private IncluirMovimentoHandler Incluir()
    {
        var servico = Servico();
        return new IncluirMovimentoHandler(servico, Persistencia(servico), Saldo(), _repositorio, _contexto.Object);
    }

    private AlterarMovimentoHandler Alterar()
    {
        var servico = Servico();
        return new AlterarMovimentoHandler(servico, Persistencia(servico), Saldo(), _repositorio, _contexto.Object);
    }

    private ExcluirMovimentoHandler Excluir() => new(Persistencia(Servico()), Saldo(), _repositorio, _contexto.Object);

    private GeradorMovimentoPeriodo Gerador()
    {
        var servico = Servico();
        return new GeradorMovimentoPeriodo(servico, Persistencia(servico), Saldo(), _cadastro.Object, _contexto.Object);
    }

    private void Status(PeriodoStatus status)
        => _periodos.Setup(x => x.ValidarPeriodoAbertoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(status);

    private void Operacao(int id, OperacaoTipo tipo, NaturezaTipo? natureza = null, string? historico = null, bool movtoEntidade = false)
        => _cadastro.Setup(x => x.ObterOperacaoAsync(id, It.IsAny<CancellationToken>())).ReturnsAsync(new OperacaoMovimentoInfo(
            id, (int)tipo, true, natureza, historico, movtoEntidade, null, null, false, false, false, false, false));

    private static MovimentoFinanceiro Lancamento(int caixa = Caixa, int operacao = OpCaixa, decimal valor = 10m,
        NaturezaTipo natureza = NaturezaTipo.Credora) => new()
        {
            IdCaixaBanco = caixa,
            IdOperacao = operacao,
            DataMovimento = Data,
            IdNatureza = natureza,
            Valor = valor,
            Historico = "LANCAMENTO",
        };

    private async Task<MovimentoFinanceiro> Gravado(int id = 50, int caixa = Caixa, decimal valor = 10m, NaturezaTipo natureza = NaturezaTipo.Credora,
        ProcessoOrigem origem = ProcessoOrigem.CaixaBanco, int? idPeriodo = null, int operacao = OpCaixa)
    {
        var m = Lancamento(caixa, operacao, valor, natureza);
        m.IdMovimentoFinanceiro = id;
        m.IdFilial = Filial;
        m.IdProcessoOrigem = origem;
        m.IdOrigem = id;
        m.IdDominioPeriodo = idPeriodo;
        m.Documento = "DOC";
        _context.MovimentosFinanceiros.Add(m);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        return m;
    }

    private Task<MovimentoFinanceiro?> Ler(int id)
        => _readContext.MovimentosFinanceiros.AsNoTracking().SingleOrDefaultAsync(x => x.IdMovimentoFinanceiro == id && x.IdFilial == Filial);

    private decimal Somado(SaldoCaixaTipo tipo, string campo)
        => _saldos.Where(s => s.Item.Tipo == tipo && s.Valores.ContainsKey(campo)).Sum(s => s.Valores[campo]);

    private static string Mensagem<T>(Result<T> r)
    {
        r.IsSuccess.Should().BeFalse();
        return r.Errors.Single().Mensagem;
    }

    // ---- OP-E5-43 → OP-E5-01: inclusão ------------------------------------------------------------

    [Fact]
    public async Task OP_E5_01_incluir_grava_com_sequencial_origem_propria_e_soma_o_saldo()
    {
        var r = await Incluir().ExecutarAsync(new IncluirMovimentoCommand(Lancamento(valor: 25m)));

        r.IsSuccess.Should().BeTrue();
        var gravado = await Ler(PrimeiroSequencial);
        gravado.Should().NotBeNull();
        gravado!.IdFilial.Should().Be(Filial);
        gravado.IdProcessoOrigem.Should().Be(ProcessoOrigem.CaixaBanco);
        gravado.IdOrigem.Should().Be(PrimeiroSequencial);                  // ObjectGenerator: a origem é o próprio movimento
        gravado.IdUsuarioInclusao.Should().Be(Usuario);                    // OP-E5-06
        gravado.DataInclusao.Should().Be(DateTime.Today);
        _sequencial.Verify(x => x.ProximoAsync(MovimentoFinanceiroPersistencia.NomeSequencial, SequencialTipo.Filial, It.IsAny<CancellationToken>()), Times.Once);

        Somado(SaldoCaixaTipo.Caixa, SaldoCaixaBancoCalculo.Saldo).Should().Be(25m);             // OP-E5-10/11
        Somado(SaldoCaixaTipo.SaldoCaixa, SaldoCaixaBancoCalculo.TotalCredito).Should().Be(25m);
    }

    [Fact]
    public async Task OP_E5_43_incluir_ignora_id_origem_e_filial_do_pedido()
    {
        var m = Lancamento();
        m.IdMovimentoFinanceiro = 999;
        m.IdFilial = 77;
        m.IdProcessoOrigem = ProcessoOrigem.MovimentoChequeEmitido;
        m.IdOrigem = 123;
        m.IdSituacao = SituacaoMovimento.Cancelado;

        var r = await Incluir().ExecutarAsync(new IncluirMovimentoCommand(m));

        r.IsSuccess.Should().BeTrue();
        r.Value!.IdMovimentoFinanceiro.Should().Be(PrimeiroSequencial);
        r.Value.IdFilial.Should().Be(Filial);
        r.Value.IdProcessoOrigem.Should().Be(ProcessoOrigem.CaixaBanco);
        r.Value.IdOrigem.Should().Be(PrimeiroSequencial);
        r.Value.IdSituacao.Should().Be(SituacaoMovimento.Normal);
    }

    [Fact]
    public async Task OP_E5_01_validacao_recusada_nao_grava_nem_soma_saldo()
    {
        var r = await Incluir().ExecutarAsync(new IncluirMovimentoCommand(Lancamento(valor: -1m)));

        Mensagem(r).Should().Be(DocumentoValidador.MsgValorForaFaixa);   // VAL-E5-17
        (await _readContext.MovimentosFinanceiros.CountAsync()).Should().Be(0);
        _saldos.Should().BeEmpty();
        _sequencial.Verify(x => x.ProximoAsync(It.IsAny<string>(), It.IsAny<SequencialTipo>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task OP_E5_17_18_movimento_de_entidade_e_recusado_como_porta_pendente()
    {
        // CarregarMovtoEntidade (edição da operação, OP-E5-05) marca o movimento; a gravação recusa antes de tudo
        var m = Lancamento(operacao: OpComEntidade);
        m.LancaMovtoEntidade = true;

        var r = await Incluir().ExecutarAsync(new IncluirMovimentoCommand(m));

        Mensagem(r).Should().Be(MovimentoFinanceiroPersistencia.MsgMovtoEntidadePendente);
        (await _readContext.MovimentosFinanceiros.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task VAL_E5_20_rateio_informado_e_recusado()
    {
        var r = await Incluir().ExecutarAsync(new IncluirMovimentoCommand(Lancamento(), RateioInformado: true));

        r.IsSuccess.Should().BeFalse();
        (await _readContext.MovimentosFinanceiros.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task VAL_E5_97_natureza_diferente_da_operacao_e_recusada_antes_de_gravar()
    {
        var r = await Incluir().ExecutarAsync(new IncluirMovimentoCommand(Lancamento(natureza: NaturezaTipo.Devedora)));

        Mensagem(r).Should().Be(MovimentoFinanceiroService.MsgNaturezaDiferenteOperacao);
        (await _readContext.MovimentosFinanceiros.CountAsync()).Should().Be(0);
    }

    // ---- DÚVIDA-E5-12 / VAL-E5-26: confirmação do saldo ----------------------------------------------

    private void SaidaComSaldo(decimal saldoDinheiro)
    {
        Status(PeriodoStatus.Aberto);
        Operacao(OpCaixa, OperacaoTipo.Caixa, natureza: NaturezaTipo.Devedora);
        _dominios.Setup(x => x.ObterDominioDoUsuarioAsync(Usuario, Filial, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DominioEntidade { IdDominio = 1, IdFilial = Filial, SaldoDinheiro = saldoDinheiro });
    }

    [Fact]
    public async Task VAL_E5_26_sem_confirmacao_devolve_o_pedido_com_valor_e_saldo_formatados()
    {
        SaidaComSaldo(5m);

        var r = await Incluir().ExecutarAsync(new IncluirMovimentoCommand(Lancamento(valor: 1234.5m, natureza: NaturezaTipo.Devedora)));

        r.IsSuccess.Should().BeFalse();
        r.Errors.Single().Campo.Should().Be(LancamentoManual.CampoConfirmarSaldo);
        r.Errors.Single().Mensagem.Should().Be(
            "O valor informado (1.234,50) é maior que o saldo disponível (5,00) do período.\r\nDeseja efetuar realmente este movimento ?");
        (await _readContext.MovimentosFinanceiros.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task VAL_E5_26_com_confirmacao_grava()
    {
        SaidaComSaldo(5m);

        var r = await Incluir().ExecutarAsync(new IncluirMovimentoCommand(Lancamento(valor: 10m, natureza: NaturezaTipo.Devedora), ConfirmarSaldo: true));

        r.IsSuccess.Should().BeTrue();
        (await Ler(PrimeiroSequencial)).Should().NotBeNull();
    }

    // ---- OP-E5-15: linha do período ---------------------------------------------------------------------

    [Fact]
    public async Task OP_E5_15_periodo_aberto_no_caixa_grava_a_linha_dinheiro_do_periodo()
    {
        Status(PeriodoStatus.Aberto);
        DominioPeriodoFormaPagto? linha = null;
        _dominioPeriodo.Setup(x => x.AdicionarFormaPagtoAsync(It.IsAny<DominioPeriodoFormaPagto>(), It.IsAny<CancellationToken>()))
            .Callback((DominioPeriodoFormaPagto f, CancellationToken _) => linha = f).Returns(Task.CompletedTask);

        var r = await Incluir().ExecutarAsync(new IncluirMovimentoCommand(Lancamento(valor: 30m)));

        r.IsSuccess.Should().BeTrue();
        r.Value!.IdDominioPeriodo.Should().Be(Periodo);                     // Factory.SetMovimentoPeriodo
        linha.Should().NotBeNull();
        linha!.IdFormaPagamento.Should().Be(FormaDinheiro);
        linha.IdDominioPeriodo.Should().Be(Periodo);
        linha.IdOrigem.Should().Be(PrimeiroSequencial);
        linha.IdProcessoOrigem.Should().Be(ProcessoOrigem.CaixaBanco);
        linha.Credito.Should().Be(30m);
    }

    [Fact]
    public async Task OP_E5_15_conta_banco_nao_grava_linha_do_periodo()
    {
        Status(PeriodoStatus.Aberto);

        var r = await Incluir().ExecutarAsync(new IncluirMovimentoCommand(Lancamento(Banco, OpBanco)));

        r.IsSuccess.Should().BeTrue();
        _dominioPeriodo.Verify(x => x.AdicionarFormaPagtoAsync(It.IsAny<DominioPeriodoFormaPagto>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ---- OP-E5-43 → OP-E5-02: alteração ---------------------------------------------------------------

    [Fact]
    public async Task OP_E5_02_alterar_muda_so_historico_documento_e_entidade()
    {
        await Gravado();
        var pedido = Lancamento();
        pedido.IdMovimentoFinanceiro = 50;
        pedido.Historico = "NOVO HISTORICO";
        pedido.Documento = "NF 9";
        pedido.IdEntidade = 8;

        var r = await Alterar().ExecutarAsync(new AlterarMovimentoCommand(pedido));

        r.IsSuccess.Should().BeTrue();
        var lido = await Ler(50);
        lido!.Historico.Should().Be("NOVO HISTORICO");
        lido.Documento.Should().Be("NF 9");
        lido.IdEntidade.Should().Be(8);
        lido.Valor.Should().Be(10m);
        _saldos.Should().BeEmpty();                                         // valor e conciliação iguais: nada a somar (CALC-E5-02)
        _sequencial.Verify(x => x.ProximoAsync(It.IsAny<string>(), It.IsAny<SequencialTipo>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task VAL_E5_95_alterar_o_valor_e_recusado()
    {
        await Gravado();
        var pedido = Lancamento(valor: 99m);
        pedido.IdMovimentoFinanceiro = 50;

        var r = await Alterar().ExecutarAsync(new AlterarMovimentoCommand(pedido));

        Mensagem(r).Should().Be(MovimentoFinanceiroService.MsgAlteracaoSomenteCampos);
        (await Ler(50))!.Valor.Should().Be(10m);
    }

    [Fact]
    public async Task OP_E5_02_alterar_movimento_inexistente_recusa()
    {
        var pedido = Lancamento();
        pedido.IdMovimentoFinanceiro = 404;

        Mensagem(await Alterar().ExecutarAsync(new AlterarMovimentoCommand(pedido))).Should().Be(MovimentoFinanceiroService.MsgNaoEncontrado);
    }

    [Fact]
    public async Task OP_E5_02_movimento_com_rateio_gravado_recusa_a_alteracao()
    {
        await Gravado();
        _repositorio.ComRateio = true;
        var pedido = Lancamento();
        pedido.IdMovimentoFinanceiro = 50;
        pedido.Historico = "OUTRO";

        Mensagem(await Alterar().ExecutarAsync(new AlterarMovimentoCommand(pedido))).Should().Be(MovimentoFinanceiroPersistencia.MsgRateioGravado);
        (await Ler(50))!.Historico.Should().Be("LANCAMENTO");
    }

    // ---- OP-E5-43 → OP-E5-03: exclusão ----------------------------------------------------------------

    [Fact]
    public async Task OP_E5_03_excluir_apaga_e_subtrai_o_saldo()
    {
        await Gravado(valor: 40m);

        var r = await Excluir().ExecutarAsync(new ExcluirMovimentoCommand(50));

        r.IsSuccess.Should().BeTrue();
        (await Ler(50)).Should().BeNull();
        Somado(SaldoCaixaTipo.Caixa, SaldoCaixaBancoCalculo.Saldo).Should().Be(-40m);
        Somado(SaldoCaixaTipo.SaldoCaixa, SaldoCaixaBancoCalculo.TotalCredito).Should().Be(-40m);
    }

    [Fact]
    public async Task OP_E5_03_excluir_inexistente_recusa()
        => Mensagem(await Excluir().ExecutarAsync(new ExcluirMovimentoCommand(404))).Should().Be(MovimentoFinanceiroService.MsgNaoEncontrado);

    [Fact]
    public async Task OP_E5_03_movimento_com_rateio_gravado_recusa_a_exclusao()
    {
        await Gravado();
        _repositorio.ComRateio = true;

        Mensagem(await Excluir().ExecutarAsync(new ExcluirMovimentoCommand(50))).Should().Be(MovimentoFinanceiroPersistencia.MsgRateioExclusao);
        (await Ler(50)).Should().NotBeNull();
        _saldos.Should().BeEmpty();
    }

    [Fact]
    public async Task VAL_E5_22_movimento_de_outra_origem_nao_e_excluido()
    {
        await Gravado(origem: ProcessoOrigem.Documento);

        Mensagem(await Excluir().ExecutarAsync(new ExcluirMovimentoCommand(50))).Should().Be(MovimentoFinanceiroService.MsgNaoExcluiOrigem);
        (await Ler(50)).Should().NotBeNull();
    }

    [Fact]
    public async Task OP_E5_09_movimento_de_cheque_emitido_e_excluido_e_tira_o_cheque_pendente()
    {
        await Gravado(caixa: Banco, operacao: OpBanco, natureza: NaturezaTipo.Devedora, valor: 15m, origem: ProcessoOrigem.MovimentoChequeEmitido);

        var r = await Excluir().ExecutarAsync(new ExcluirMovimentoCommand(50));

        r.IsSuccess.Should().BeTrue();                                      // PermiteExcluirMovto: cheque emitido sempre
        Somado(SaldoCaixaTipo.ContaBanco, SaldoCaixaBancoCalculo.ChequePendente).Should().Be(-15m);
    }

    [Fact]
    public async Task OP_E5_03_periodo_aberto_apaga_as_linhas_do_periodo_geradas_pelo_movimento()
    {
        await Gravado(valor: 20m, idPeriodo: Periodo);
        Status(PeriodoStatus.Aberto);
        var linha = new DominioPeriodoFormaPagto
        {
            IdDominioPeriodoFormaPagto = 3, IdFilial = Filial, IdDominioPeriodo = Periodo, IdFormaPagamento = FormaDinheiro,
            IdOrigem = 50, IdProcessoOrigem = ProcessoOrigem.CaixaBanco, Credito = 20m,
        };
        _dominioPeriodo.Setup(x => x.ListarFormasPagtoPorOrigemAsync(Filial, Periodo, 50, ProcessoOrigem.CaixaBanco, It.IsAny<CancellationToken>()))
            .ReturnsAsync([linha]);

        var r = await Excluir().ExecutarAsync(new ExcluirMovimentoCommand(50));

        r.IsSuccess.Should().BeTrue();
        _dominioPeriodo.Verify(x => x.RemoverFormaPagto(linha), Times.Once);
        (await Ler(50)).Should().BeNull();
    }

    // ---- OP-E5-16: porta do E2 (DominioPeriodoLacto.GerarMovimentoFinanceiro) ----------------------------

    [Fact]
    public async Task OP_E5_16_gera_o_movimento_do_lancamento_com_natureza_e_historico_da_operacao()
    {
        var r = await Gerador().GerarAsync(new MovimentoPeriodo(Caixa, OpCaixa, 12m, Periodo, Data, 33));

        r.IsValid.Should().BeTrue();
        var gravado = await Ler(PrimeiroSequencial);
        gravado.Should().NotBeNull();
        gravado!.IdProcessoOrigem.Should().Be(ProcessoOrigem.DominioPeriodoLancto);
        gravado.IdOrigem.Should().Be(33);
        gravado.IdNatureza.Should().Be(NaturezaTipo.Credora);
        gravado.Historico.Should().Be("SUPRIMENTO");
        gravado.IdDominioPeriodo.Should().Be(Periodo);
        gravado.Valor.Should().Be(12m);
        Somado(SaldoCaixaTipo.Caixa, SaldoCaixaBancoCalculo.Saldo).Should().Be(12m);
        // origem diferente de CaixaBanco: sem linha do período aqui (o lançamento do domínio grava a dele)
        _dominioPeriodo.Verify(x => x.AdicionarFormaPagtoAsync(It.IsAny<DominioPeriodoFormaPagto>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task OP_E5_16_movimento_recusado_devolve_a_mensagem_e_nao_grava()
    {
        var r = await Gerador().GerarAsync(new MovimentoPeriodo(Caixa, OpCaixa, -5m, Periodo, Data, 33));

        r.IsValid.Should().BeFalse();
        r.Errors.Single().Mensagem.Should().Be(DocumentoValidador.MsgValorForaFaixa);
        (await _readContext.MovimentosFinanceiros.CountAsync()).Should().Be(0);
    }

    /// <summary>O repositório real, com o rateio gravado (FINMOVIMENTORATEIO, SQL) simulado — o InMemory não roda SQL.</summary>
    private sealed class RepositorioMovimentoTeste(MovimentoFinanceiroRepository alvo) : IMovimentoFinanceiroRepository
    {
        public bool ComRateio { get; set; }

        public Task<bool> ExisteRateioAsync(MovimentoFinanceiro movimento, CancellationToken cancellationToken = default) => Task.FromResult(ComRateio);

        public Task<IDbContextTransaction> IniciarTransacaoAsync(CancellationToken cancellationToken = default) => alvo.IniciarTransacaoAsync(cancellationToken);

        public Task<MovimentoFinanceiro?> ObterAsync(int idMovimentoFinanceiro, int idFilial, CancellationToken cancellationToken = default)
            => alvo.ObterAsync(idMovimentoFinanceiro, idFilial, cancellationToken);

        public Task<MovimentoFinanceiro?> ObterParaEdicaoAsync(int idMovimentoFinanceiro, int idFilial, CancellationToken cancellationToken = default)
            => alvo.ObterParaEdicaoAsync(idMovimentoFinanceiro, idFilial, cancellationToken);

        public Task<IReadOnlyList<MovimentoFinanceiro>> ListarConciliadosAsync(int idFilial, int idCaixaBanco, DateTime dataConciliacao,
            CancellationToken cancellationToken = default) => alvo.ListarConciliadosAsync(idFilial, idCaixaBanco, dataConciliacao, cancellationToken);

        public Task<IReadOnlyList<MovimentoFinanceiro>> ListarAConciliarAsync(int idFilial, FiltroMovimentoAConciliarDto filtro,
            CancellationToken cancellationToken = default) => alvo.ListarAConciliarAsync(idFilial, filtro, cancellationToken);

        public Task<MovimentoFinanceiro?> GetByIdAsync(object id, CancellationToken cancellationToken = default) => alvo.GetByIdAsync(id, cancellationToken);

        public Task<IEnumerable<MovimentoFinanceiro>> GetAllAsync(CancellationToken cancellationToken = default) => alvo.GetAllAsync(cancellationToken);

        public Task AddAsync(MovimentoFinanceiro entity, CancellationToken cancellationToken = default) => alvo.AddAsync(entity, cancellationToken);

        public Task UpdateAsync(MovimentoFinanceiro entity, CancellationToken cancellationToken = default) => alvo.UpdateAsync(entity, cancellationToken);

        public Task DeleteAsync(MovimentoFinanceiro entity, CancellationToken cancellationToken = default) => alvo.DeleteAsync(entity, cancellationToken);

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => alvo.SaveChangesAsync(cancellationToken);
    }
}
