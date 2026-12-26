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
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.GestaoFinanceira.Infrastructure;
using Versatus.GestaoFinanceira.Infrastructure.Repositories;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E5;

/// <summary>
/// E5-T04b2 — regras de servidor das telas do movimento: travas do lançamento manual (VAL-E5-95..97), conciliação
/// bancária (VAL-E5-86..88, 90, 91 e as consultas da OP-E5-42) e recálculo do saldo (VAL-E5-98..100).
/// Movimentos num banco InMemory; períodos, data de bloqueio e cadastros do MOD-02 simulados.
/// </summary>
public sealed class RegrasTelasMovimentoTests : IDisposable
{
    private const int Empresa = 1;
    private const int Filial = 10;
    private const int OutraFilial = 11;
    private const int Usuario = 5;
    private const int Caixa = 1;
    private const int Banco = 2;
    private const int OutroBanco = 3;
    private const int OpCaixa = 100;
    private const int OpSemNatureza = 101;

    private static readonly DateTime Data = new(2026, 12, 20);

    private readonly string _banco = Guid.NewGuid().ToString();
    private readonly InMemoryDatabaseRoot _raiz = new();
    private readonly GestaoFinanceiraDbContext _context;
    private readonly GestaoFinanceiraReadDbContext _readContext;
    private readonly Mock<IPeriodosAbertosService> _periodos = new();
    private readonly Mock<IDataBloqueioPorta> _bloqueio = new();
    private readonly Mock<IMovimentoCadastroConsulta> _cadastro = new();
    private readonly Mock<IParametroRepository> _parametros = new();
    private readonly Mock<IContextoExecucao> _contexto = new();

    public RegrasTelasMovimentoTests()
    {
        _context = new GestaoFinanceiraDbContext(new DbContextOptionsBuilder<GestaoFinanceiraDbContext>()
            .UseInMemoryDatabase(_banco, _raiz)
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options);
        _readContext = new GestaoFinanceiraReadDbContext(new DbContextOptionsBuilder<GestaoFinanceiraReadDbContext>()
            .UseInMemoryDatabase(_banco, _raiz)
            .Options);

        _contexto.SetupGet(x => x.IdEmpresa).Returns(Empresa);
        _contexto.SetupGet(x => x.IdFilial).Returns(Filial);
        _contexto.SetupGet(x => x.IdUsuario).Returns(Usuario);

        _periodos.Setup(x => x.PodeEditarCaixaBancoAsync(true, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _periodos.Setup(x => x.RetornarIdCaixaBancoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Caixa);

        _cadastro.Setup(x => x.ObterOperacaoAsync(OpCaixa, It.IsAny<CancellationToken>())).ReturnsAsync(Operacao(OpCaixa, NaturezaTipo.Credora));
        _cadastro.Setup(x => x.ObterOperacaoAsync(OpSemNatureza, It.IsAny<CancellationToken>())).ReturnsAsync(Operacao(OpSemNatureza, null));
    }

    public void Dispose()
    {
        _context.Dispose();
        _readContext.Dispose();
    }

    private static OperacaoMovimentoInfo Operacao(int id, NaturezaTipo? natureza)
        => new(id, (int)OperacaoTipo.Caixa, true, natureza, null, false, null, null, false, false, false, false, false);

    private MovimentoFinanceiroRepository Repositorio() => new(_context, _readContext);

    private MovimentoFinanceiroService ServicoMovimento()
        => new(Repositorio(), new CaixaBancoRepository(_context, _readContext), new ContaBancariaRepository(_context, _readContext),
            Mock.Of<ICaixaBancoService>(), _periodos.Object, Mock.Of<IDominioRepository>(), _bloqueio.Object, _cadastro.Object,
            Mock.Of<ICadastroDocumentoConsulta>(), new RateioMovimentoPendente(), _parametros.Object, _contexto.Object);

    private ConciliacaoBancariaService ServicoConciliacao() => new(Repositorio(), _bloqueio.Object, _contexto.Object);

    private static MovimentoFinanceiro Movimento(ProcessoOrigem? origem = ProcessoOrigem.CaixaBanco) => new()
    {
        IdMovimentoFinanceiro = 50,
        IdFilial = Filial,
        IdCaixaBanco = Caixa,
        IdOperacao = OpCaixa,
        DataMovimento = Data,
        IdNatureza = NaturezaTipo.Credora,
        Valor = 10m,
        Historico = "HIST",
        Documento = "DOC",
        IdEntidade = 7,
        IdProcessoOrigem = origem,
    };

    private static MovimentoFinanceiro Copia(MovimentoFinanceiro m) => new()
    {
        IdMovimentoFinanceiro = m.IdMovimentoFinanceiro,
        IdFilial = m.IdFilial,
        IdCaixaBanco = m.IdCaixaBanco,
        IdOperacao = m.IdOperacao,
        DataMovimento = m.DataMovimento,
        IdNatureza = m.IdNatureza,
        Valor = m.Valor,
        Historico = m.Historico,
        Documento = m.Documento,
        IdEntidade = m.IdEntidade,
        LancaMovtoEntidade = m.LancaMovtoEntidade,
        IdNaturezaEntidade = m.IdNaturezaEntidade,
        TipoEntidade = m.TipoEntidade,
        IdProcessoOrigem = m.IdProcessoOrigem,
        IdProcessoOrigemTransacao = m.IdProcessoOrigemTransacao,
    };

    private static string Erro(ValidationResult r)
    {
        r.IsValid.Should().BeFalse();
        return r.Errors.Single().Mensagem;
    }

    // ---- VAL-E5-96, 97 — travas da inclusão ------------------------------------------------------

    [Fact]
    public async Task VAL_E5_96_outro_caixa_sem_permissao_de_editar_recusa()
    {
        _periodos.Setup(x => x.PodeEditarCaixaBancoAsync(true, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        var m = Movimento();
        m.IdCaixaBanco = Banco;

        Erro(await ServicoMovimento().ValidarTravasInclusaoAsync(m)).Should().Be(MovimentoFinanceiroService.MsgCaixaBancoNaoEditavel);
    }

    [Fact]
    public async Task VAL_E5_96_caixa_do_periodo_sem_permissao_de_editar_passa()
    {
        _periodos.Setup(x => x.PodeEditarCaixaBancoAsync(true, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        (await ServicoMovimento().ValidarTravasInclusaoAsync(Movimento())).IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task VAL_E5_96_outro_caixa_com_permissao_de_editar_passa()
    {
        var m = Movimento();
        m.IdCaixaBanco = Banco;

        (await ServicoMovimento().ValidarTravasInclusaoAsync(m)).IsValid.Should().BeTrue();
        _periodos.Verify(x => x.PodeEditarCaixaBancoAsync(true, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task VAL_E5_97_natureza_diferente_da_operacao_recusa()
    {
        var m = Movimento();
        m.IdNatureza = NaturezaTipo.Devedora;

        Erro(await ServicoMovimento().ValidarTravasInclusaoAsync(m)).Should().Be(MovimentoFinanceiroService.MsgNaturezaDiferenteOperacao);
    }

    [Fact]
    public async Task VAL_E5_97_parametro_de_nivel_perfil_nao_e_lido()
    {
        var m = Movimento();
        m.IdNatureza = NaturezaTipo.Devedora;

        await ServicoMovimento().ValidarTravasInclusaoAsync(m);

        _parametros.Verify(x => x.GetParametroValorAsync(MovimentoFinanceiroService.ParametroPermiteAlterarNaturezaMovtoCaixaBanco,
            It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task VAL_E5_97_natureza_igual_a_da_operacao_passa()
        => (await ServicoMovimento().ValidarTravasInclusaoAsync(Movimento())).IsValid.Should().BeTrue();

    [Fact]
    public async Task VAL_E5_97_operacao_sem_natureza_passa()
    {
        var m = Movimento();
        m.IdOperacao = OpSemNatureza;
        m.IdNatureza = NaturezaTipo.Devedora;

        (await ServicoMovimento().ValidarTravasInclusaoAsync(m)).IsValid.Should().BeTrue();
    }

    // ---- VAL-E5-95 — travas da alteração ---------------------------------------------------------

    [Fact]
    public void VAL_E5_95_sem_mudanca_passa()
        => MovimentoFinanceiroService.ValidarTravasAlteracao(Movimento(), Movimento()).IsValid.Should().BeTrue();

    [Fact]
    public void VAL_E5_95_historico_documento_e_entidade_podem_mudar()
    {
        var alterado = Movimento();
        alterado.Historico = "OUTRO";
        alterado.Documento = "OUTRO";
        alterado.IdEntidade = 8;

        MovimentoFinanceiroService.ValidarTravasAlteracao(Movimento(), alterado).IsValid.Should().BeTrue();
    }

    public static TheoryData<string> CamposTravados => ["IdCaixaBanco", "IdOperacao", "DataMovimento", "IdNatureza", "Valor",
        "LancaMovtoEntidade", "IdNaturezaEntidade", "TipoEntidade"];

    [Theory]
    [MemberData(nameof(CamposTravados))]
    public void VAL_E5_95_outro_campo_recusa(string campo)
    {
        var gravado = Movimento();
        var alterado = Copia(gravado);
        switch (campo)
        {
            case "IdCaixaBanco": alterado.IdCaixaBanco = Banco; break;
            case "IdOperacao": alterado.IdOperacao = OpSemNatureza; break;
            case "DataMovimento": alterado.DataMovimento = Data.AddDays(1); break;
            case "IdNatureza": alterado.IdNatureza = NaturezaTipo.Devedora; break;
            case "Valor": alterado.Valor = 11m; break;
            case "LancaMovtoEntidade": alterado.LancaMovtoEntidade = true; break;
            case "IdNaturezaEntidade": alterado.IdNaturezaEntidade = NaturezaTipo.Devedora; break;
            case "TipoEntidade": alterado.TipoEntidade = 5; break;
        }

        Erro(MovimentoFinanceiroService.ValidarTravasAlteracao(gravado, alterado)).Should().Be(MovimentoFinanceiroService.MsgAlteracaoSomenteCampos);
    }

    [Fact]
    public void VAL_E5_95_rateio_informado_recusa()
        => Erro(MovimentoFinanceiroService.ValidarTravasAlteracao(Movimento(), Movimento(), rateioInformado: true))
            .Should().Be(MovimentoFinanceiroService.MsgAlteracaoSomenteCampos);

    [Fact]
    public void VAL_E5_95_entidade_com_movimento_de_entidade_recusa()
    {
        var gravado = Movimento();
        gravado.LancaMovtoEntidade = true;
        var alterado = Copia(gravado);
        alterado.IdEntidade = 8;

        Erro(MovimentoFinanceiroService.ValidarTravasAlteracao(gravado, alterado))
            .Should().Be(MovimentoFinanceiroService.MsgAlteracaoEntidadeMovtoEntidade);
    }

    [Fact]
    public void VAL_E5_95_origem_de_outro_processo_nao_muda_nada()
    {
        var gravado = Movimento(ProcessoOrigem.Documento);
        var alterado = Copia(gravado);
        alterado.Historico = "OUTRO";

        Erro(MovimentoFinanceiroService.ValidarTravasAlteracao(gravado, alterado)).Should().Be(MovimentoFinanceiroService.MsgAlteracaoBloqueada);
    }

    [Fact]
    public void VAL_E5_95_transacao_entre_filiais_nao_muda_nada()
    {
        var gravado = Movimento();
        gravado.IdProcessoOrigemTransacao = ProcessoOrigem.TransacaoFilial;
        var alterado = Copia(gravado);
        alterado.Documento = "OUTRO";

        Erro(MovimentoFinanceiroService.ValidarTravasAlteracao(gravado, alterado)).Should().Be(MovimentoFinanceiroService.MsgAlteracaoBloqueada);
    }

    [Fact]
    public void VAL_E5_95_origem_de_outro_processo_sem_mudanca_passa()
    {
        var gravado = Movimento(ProcessoOrigem.Documento);

        MovimentoFinanceiroService.ValidarTravasAlteracao(gravado, Copia(gravado)).IsValid.Should().BeTrue();
    }

    // ---- VAL-E5-86..88 — filtro da conciliação ---------------------------------------------------

    [Fact]
    public async Task VAL_E5_86_sem_conta_recusa()
        => Erro(await ServicoConciliacao().ValidarFiltroAsync(null, Data)).Should().Be(ConciliacaoBancariaService.MsgContaObrigatoria);

    [Fact]
    public async Task VAL_E5_87_sem_data_recusa()
        => Erro(await ServicoConciliacao().ValidarFiltroAsync(Banco, null)).Should().Be(ConciliacaoBancariaService.MsgDataObrigatoria);

    [Fact]
    public async Task VAL_E5_88_data_bloqueada_recusa_com_o_texto_da_porta()
    {
        _bloqueio.Setup(x => x.ValidarAsync("conciliação", Data, It.IsAny<CancellationToken>())).ReturnsAsync("Data bloqueada.");

        Erro(await ServicoConciliacao().ValidarFiltroAsync(Banco, Data)).Should().Be("Data bloqueada.");
    }

    [Fact]
    public async Task Filtro_valido_passa()
        => (await ServicoConciliacao().ValidarFiltroAsync(Banco, Data)).IsValid.Should().BeTrue();

    // ---- OP-E5-42 — consultas da conciliação ---------------------------------------------------

    private void Gravar(int id, int conta = Banco, bool conciliado = false, DateTime? dataConciliacao = null, int filial = Filial,
        SituacaoMovimento situacao = SituacaoMovimento.Normal, ProcessoOrigem? origem = ProcessoOrigem.CaixaBanco, DateTime? data = null,
        decimal valor = 10m, string? documento = null, NaturezaTipo natureza = NaturezaTipo.Credora)
    {
        _context.MovimentosFinanceiros.Add(new MovimentoFinanceiro
        {
            IdMovimentoFinanceiro = id,
            IdFilial = filial,
            IdCaixaBanco = conta,
            IdOperacao = OpCaixa,
            DataMovimento = data ?? Data,
            IdNatureza = natureza,
            Valor = valor,
            Documento = documento,
            IdSituacao = situacao,
            Conciliado = conciliado,
            DataConciliacao = dataConciliacao,
            IdProcessoOrigem = origem,
        });
        _context.SaveChanges();
    }

    [Fact]
    public async Task OP_E5_42_conciliados_na_data_por_id()
    {
        Gravar(9, conciliado: true, dataConciliacao: Data);
        Gravar(3, conciliado: true, dataConciliacao: Data);
        Gravar(4, conciliado: true, dataConciliacao: Data.AddDays(-1));
        Gravar(5, conta: OutroBanco, conciliado: true, dataConciliacao: Data);
        Gravar(6, conciliado: true, dataConciliacao: Data, situacao: SituacaoMovimento.Cancelado);
        Gravar(7, conciliado: true, dataConciliacao: Data, filial: OutraFilial);
        Gravar(8);

        var r = await ServicoConciliacao().ListarConciliadosAsync(Banco, Data);

        r.IsSuccess.Should().BeTrue();
        r.Value!.Select(x => x.IdMovimentoFinanceiro).Should().Equal(3, 9);
    }

    [Fact]
    public async Task OP_E5_42_conciliados_com_filtro_invalido_recusa()
    {
        var r = await ServicoConciliacao().ListarConciliadosAsync(null, Data);

        r.IsSuccess.Should().BeFalse();
        r.Errors.Single().Mensagem.Should().Be(ConciliacaoBancariaService.MsgContaObrigatoria);
    }

    [Fact]
    public async Task OP_E5_42_a_conciliar_por_data_e_id()
    {
        Gravar(5, data: Data.AddDays(1));
        Gravar(9);
        Gravar(2);
        Gravar(3, conciliado: true, dataConciliacao: Data);
        Gravar(4, situacao: SituacaoMovimento.Cancelado);
        Gravar(6, conta: OutroBanco);
        Gravar(7, filial: OutraFilial);

        var r = await ServicoConciliacao().ListarAConciliarAsync(new FiltroMovimentoAConciliarDto(Banco));

        r.Value!.Select(x => x.IdMovimentoFinanceiro).Should().Equal(2, 9, 5);
    }

    [Theory]
    [InlineData(OpcaoMovimentoConciliacao.ChequeEmitido, new[] { 1 })]
    [InlineData(OpcaoMovimentoConciliacao.LancamentoPendente, new[] { 2 })]
    [InlineData(OpcaoMovimentoConciliacao.Ambos, new[] { 1, 2, 3 })]
    public async Task OP_E5_42_opcao_cheque_emitido_pendente_ou_ambos(OpcaoMovimentoConciliacao opcao, int[] esperados)
    {
        Gravar(1, origem: ProcessoOrigem.MovimentoChequeEmitido);
        Gravar(2, origem: ProcessoOrigem.CaixaBanco);
        Gravar(3, origem: null); // NotEquals do legado: a origem NULL fica fora do "pendente"

        var r = await ServicoConciliacao().ListarAConciliarAsync(new FiltroMovimentoAConciliarDto(Banco, opcao));

        r.Value!.Select(x => x.IdMovimentoFinanceiro).Should().Equal(esperados);
    }

    [Fact]
    public async Task OP_E5_42_filtros_de_documento_data_valor_e_natureza()
    {
        Gravar(1, documento: "NF1", valor: 50m, data: Data);
        Gravar(2, documento: "NF2", valor: 50m, data: Data);
        Gravar(3, documento: "NF1", valor: 5m, data: Data);
        Gravar(4, documento: "NF1", valor: 50m, data: Data.AddDays(-5));
        Gravar(5, documento: "NF1", valor: 500m, data: Data);
        Gravar(6, documento: "NF1", valor: 50m, data: Data, natureza: NaturezaTipo.Devedora);

        var filtro = new FiltroMovimentoAConciliarDto(Banco, Documento: "NF1", DataInicial: Data.AddDays(-1), DataFinal: Data,
            ValorInicial: 10m, ValorFinal: 100m, Natureza: NaturezaTipo.Credora);
        var r = await ServicoConciliacao().ListarAConciliarAsync(filtro);

        r.Value!.Select(x => x.IdMovimentoFinanceiro).Should().Equal(1);
    }

    [Fact]
    public async Task OP_E5_42_valor_zero_nao_filtra()
    {
        Gravar(1, valor: 0m);
        Gravar(2, valor: 50m);

        var r = await ServicoConciliacao().ListarAConciliarAsync(new FiltroMovimentoAConciliarDto(Banco, ValorInicial: 0m, ValorFinal: 0m));

        r.Value!.Select(x => x.IdMovimentoFinanceiro).Should().Equal(1, 2);
    }

    // ---- VAL-E5-91 — valores do filtro ----------------------------------------------------------

    [Fact]
    public async Task VAL_E5_91_valor_inicial_negativo_recusa()
    {
        var r = await ServicoConciliacao().ListarAConciliarAsync(new FiltroMovimentoAConciliarDto(Banco, ValorInicial: -1m));

        r.Errors.Single().Mensagem.Should().Be(ConciliacaoBancariaService.MsgValorInicialNegativo);
    }

    [Fact]
    public async Task VAL_E5_91_valor_final_negativo_recusa()
    {
        var r = await ServicoConciliacao().ListarAConciliarAsync(new FiltroMovimentoAConciliarDto(Banco, ValorFinal: -1m));

        r.Errors.Single().Mensagem.Should().Be(ConciliacaoBancariaService.MsgValorFinalNegativo);
    }

    // ---- VAL-E5-90 — lista da conciliação --------------------------------------------------------

    [Fact]
    public void VAL_E5_90_lista_nula_recusa()
        => Erro(ConciliacaoBancariaService.ValidarLista(null)).Should().Be(ConciliacaoBancariaService.MsgListaVazia);

    [Fact]
    public void VAL_E5_90_lista_vazia_recusa()
        => Erro(ConciliacaoBancariaService.ValidarLista([])).Should().Be(ConciliacaoBancariaService.MsgListaVazia);

    [Fact]
    public void VAL_E5_90_lista_com_movimento_passa()
        => ConciliacaoBancariaService.ValidarLista([1]).IsValid.Should().BeTrue();

    // ---- VAL-E5-98..100 — recálculo do saldo -----------------------------------------------------

    [Fact]
    public void VAL_E5_98_data_futura_recusa()
        => Erro(RecalculoSaldoFinanceiroValidador.Validar(Data.AddDays(1), Data, Caixa, false, false))
            .Should().Be("A data informada deve ser MENOR que a data atual (20/12/2026).");

    [Fact]
    public void VAL_E5_98_data_de_hoje_e_aceita()
        => RecalculoSaldoFinanceiroValidador.Validar(Data, Data, Caixa, false, false).IsValid.Should().BeTrue();

    [Fact]
    public void VAL_E5_98_sem_data_passa()
        => RecalculoSaldoFinanceiroValidador.Validar(null, Data, null, true, false).IsValid.Should().BeTrue();

    [Fact]
    public void VAL_E5_99_sem_conta_e_sem_opcoes_recusa()
        => Erro(RecalculoSaldoFinanceiroValidador.Validar(Data, Data, null, false, false))
            .Should().Be(RecalculoSaldoFinanceiroValidador.MsgNenhumaConta);

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void VAL_E5_100_conta_com_opcao_todas_recusa(bool todasCaixa, bool todosBanco)
        => Erro(RecalculoSaldoFinanceiroValidador.Validar(Data, Data, Caixa, todasCaixa, todosBanco))
            .Should().Be(RecalculoSaldoFinanceiroValidador.MsgContaComTodas);

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void VAL_E5_99_100_so_opcoes_passa(bool todasCaixa, bool todosBanco)
        => RecalculoSaldoFinanceiroValidador.Validar(Data, Data, null, todasCaixa, todosBanco).IsValid.Should().BeTrue();
}
