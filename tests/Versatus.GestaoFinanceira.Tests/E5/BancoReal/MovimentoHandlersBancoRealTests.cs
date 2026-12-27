using FluentAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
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
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.GestaoFinanceira.Infrastructure;
using Versatus.GestaoFinanceira.Infrastructure.Repositories;
using Versatus.Infra.Data.Context;
using Versatus.Infra.Data.Repositories;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E5.BancoReal;

// Cobre (E5-T06b): os handlers do lançamento manual no SQL Server de dev — o INSERT/UPDATE/DELETE de FINMOVIMENTO
// (um comando por movimento), a trigger TRGFINMOVIMENTOSALDOCAIXABANCO (OP-E5-14: no UPDATE e no DELETE marca o saldo
// a partir da data como não conferido e recua FINCAIXABANCO.ULTIMADATACONFERIDA), o saldo gravado na mesma transação
// (OP-E5-10/11) e o rollback: uma falha no saldo desfaz o movimento.
//
// Tudo numa transação externa sempre desfeita no fim (a do handler vira um savepoint dela): nada fica gravado. O
// sequencial é simulado para não consumir GLOSEQUENCIAL. O CI pula esta classe (Categoria=BancoReal).
[Trait("Categoria", "BancoReal")]
public sealed partial class MovimentoHandlersBancoRealTests : IAsyncLifetime
{
    // Cadastros reais do banco de dev (consultados só leitura antes de escrever o teste).
    private const int Filial = 1;
    private const int Caixa = 1;          // FINCAIXABANCO tipo Caixa (175)
    private const int Usuario = 1;        // GLOUSUARIO
    private const int PrimeiroMovimento = 900101;

    private static readonly DateTime D04 = new(2026, 12, 4), D05 = new(2026, 12, 5), D06 = new(2026, 12, 6), D07 = new(2026, 12, 7);

    private SqlConnection _conexao = null!;
    private GestaoFinanceiraDbContext _escrita = null!;
    private GestaoFinanceiraReadDbContext _leitura = null!;
    private IDbContextTransaction _externa = null!;
    private readonly Mock<IContextoExecucao> _contexto = new();
    private readonly Mock<IPeriodosAbertosService> _periodos = new();
    private readonly Mock<ICaixaBancoService> _caixaService = new();
    private readonly Mock<IParametroRepository> _parametros = new();
    private readonly Mock<IGeradorSequencial> _sequencial = new();
    private int _proximo = PrimeiroMovimento;
    private OperacaoMovimentoInfo _operacao = null!;

    public async Task InitializeAsync()
    {
        var conexao = Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION");
        if (string.IsNullOrWhiteSpace(conexao))
            throw new InvalidOperationException("Defina VERSATUS_SQL_CONNECTION para rodar os testes BancoReal.");

        _conexao = new SqlConnection(conexao);
        await _conexao.OpenAsync();
        _escrita = new GestaoFinanceiraDbContext(new DbContextOptionsBuilder<GestaoFinanceiraDbContext>().UseSqlServer(_conexao).Options);
        _leitura = new GestaoFinanceiraReadDbContext(new DbContextOptionsBuilder<GestaoFinanceiraReadDbContext>().UseSqlServer(_conexao).Options);
        _externa = await _escrita.Database.BeginTransactionAsync();
        await _leitura.Database.UseTransactionAsync(_externa.GetDbTransaction());

        _contexto.SetupGet(x => x.IdEmpresa).Returns(1);
        _contexto.SetupGet(x => x.IdFilial).Returns(Filial);
        _contexto.SetupGet(x => x.IdUsuario).Returns(Usuario);
        _periodos.Setup(x => x.ValidarPeriodoAbertoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(PeriodoStatus.NaoAplicavel);
        _periodos.Setup(x => x.PodeEditarCaixaBancoAsync(true, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _caixaService.Setup(x => x.ValidarControleCaixaBancoAsync(It.IsAny<PeriodoStatus>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ValidationResult.Ok());
        _caixaService.Setup(x => x.ValidarCaixaPeriodoAsync(It.IsAny<CaixaBanco>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ValidationResult.Ok());
        _sequencial.Setup(x => x.ProximoAsync(It.IsAny<string>(), SequencialTipo.Filial, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => _proximo++);
        // O caixa conferido depois da data do movimento só é editável com o parâmetro (VAL-E5-04 / VAL-E5-21)
        _parametros.Setup(x => x.GetParametroValorAsync(MovimentoFinanceiroService.ParametroPermiteAlterarCaixaConferido, It.IsAny<int>(),
            It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync("True");

        // Uma operação de caixa real sem movimento de entidade e sem regra de rateio (portas pendentes)
        var cadastro = Cadastro();
        var candidatas = await _leitura.Database.SqlQuery<int>(
            $"SELECT IDGLOOPERACAO AS Value FROM GLOOPERACAO WHERE IDGLOTIPOOPERACAO = {(int)OperacaoTipo.Caixa} ORDER BY IDGLOOPERACAO").ToListAsync();
        foreach (var id in candidatas)
        {
            if (await cadastro.ObterOperacaoAsync(id) is { LancaMovtoEntidade: false, TemRegraRateio: false } info)
            {
                _operacao = info;
                break;
            }
        }
        _operacao.Should().NotBeNull("o banco de dev precisa de uma operação de caixa sem movimento de entidade e sem rateio");

        // Ponto de partida conhecido dentro da transação: caixa sem saldo, sem saldo diário e sem conferência
        await Sql($"DELETE FROM FINSALDOCAIXABANCO WHERE IDGLOFILIAL = {Filial} AND IDFINCAIXABANCO = {Caixa}");
        await Sql($"UPDATE FINCAIXABANCO SET SALDO = 0, ULTIMADATACONFERIDA = NULL WHERE IDGLOFILIAL = {Filial} AND IDFINCAIXABANCO = {Caixa}");
    }

    public async Task DisposeAsync()
    {
        await _externa.RollbackAsync();
        await _externa.DisposeAsync();
        await _leitura.DisposeAsync();
        await _escrita.DisposeAsync();
        await _conexao.DisposeAsync();
    }

    private NaturezaTipo Natureza => _operacao.IdNatureza ?? NaturezaTipo.Credora;

    // ---- OP-E5-01 + OP-E5-10/11 ---------------------------------------------------------------------

    [Fact]
    public async Task Incluir_grava_o_movimento_e_o_saldo_do_caixa_na_mesma_transacao()
    {
        var r = await Incluir(Lancamento(D05, 25m));

        r.IsSuccess.Should().BeTrue(Erros(r));
        var linha = (await Movimentos()).Should().ContainSingle().Subject;
        linha.Should().Be(new MovimentoLinha(PrimeiroMovimento, Caixa, _operacao.IdOperacao, D05, (int)Natureza, 25m,
            (int)ProcessoOrigem.CaixaBanco, PrimeiroMovimento, Usuario));

        var sinal = Natureza == NaturezaTipo.Credora ? 1m : -1m;
        (await SaldoCaixa()).Should().Be(25m * sinal);
        var saldo = (await LinhasSaldo()).Should().ContainSingle().Subject;
        saldo.DataSaldo.Should().Be(D05);
        (Natureza == NaturezaTipo.Credora ? saldo.TotalCredito : saldo.TotalDebito).Should().Be(25m);
    }

    // ---- OP-E5-14: a trigger no UPDATE e no DELETE ----------------------------------------------------------

    [Fact]
    public async Task Alterar_dispara_a_trigger_que_desmarca_a_conferencia_a_partir_da_data()
    {
        (await Incluir(Lancamento(D05, 10m))).IsSuccess.Should().BeTrue();
        await Conferir(D07, D06);

        var pedido = Lancamento(D05, 10m);
        pedido.IdMovimentoFinanceiro = PrimeiroMovimento;
        pedido.Historico = "HISTORICO ALTERADO";
        var r = await Alterar(pedido);

        r.IsSuccess.Should().BeTrue(Erros(r));
        (await Historico(PrimeiroMovimento)).Should().Be("HISTORICO ALTERADO");
        (await LinhasSaldo()).Should().OnlyContain(l => !l.Conferido);                 // DATASALDO >= 05/12
        (await UltimaDataConferida()).Should().Be(D04);                                 // @datamovto - 1
    }

    [Fact]
    public async Task Excluir_apaga_o_movimento_estorna_o_saldo_e_dispara_a_trigger()
    {
        (await Incluir(Lancamento(D05, 10m))).IsSuccess.Should().BeTrue();
        await Conferir(D07, D06);

        var r = await Excluir(PrimeiroMovimento);

        r.IsSuccess.Should().BeTrue(Erros(r));
        (await Movimentos()).Should().BeEmpty();
        (await SaldoCaixa()).Should().Be(0m);
        var saldo = (await LinhasSaldo()).Single(l => l.DataSaldo == D05);
        (saldo.TotalCredito + saldo.TotalDebito).Should().Be(0m);
        (await UltimaDataConferida()).Should().Be(D04);
    }

    // ---- rollback (Artigo VII.6: 1 handler = 1 transação) ------------------------------------------------

    [Fact]
    public async Task Falha_ao_gravar_o_saldo_desfaz_o_movimento()
    {
        var servico = Servico();
        var handler = new IncluirMovimentoHandler(servico, Persistencia(servico), new SaldoCaixaBancoPersistencia(new GravacaoQueFalha()),
            Repositorio(), _contexto.Object);

        var acao = () => handler.ExecutarAsync(new IncluirMovimentoCommand(Lancamento(D05, 10m)));

        await acao.Should().ThrowAsync<InvalidOperationException>().WithMessage(GravacaoQueFalha.Mensagem);
        _escrita.ChangeTracker.Clear();
        (await Movimentos()).Should().BeEmpty();
        (await SaldoCaixa()).Should().Be(0m);
    }

    [Fact]
    public async Task Falha_ao_gravar_o_saldo_desfaz_tambem_o_sequencial_real()
    {
        // fix/sequencial-transacao: o gerador real grava GLOSEQUENCIALITEM na transação do handler (savepoint da externa)
        var conexao = Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION")!;
        await using var framework = new VersatusDbContext(new DbContextOptionsBuilder<VersatusDbContext>().UseSqlServer(conexao).Options);
        var gerador = new GeradorSequencialService(
            new SequenciaRepository(framework, [new ParticipanteTransacaoEf<GestaoFinanceiraDbContext>(_escrita)]), _contexto.Object);
        var antes = await NumeroSequencial();
        var servico = Servico();
        var handler = new IncluirMovimentoHandler(servico, Persistencia(servico, gerador), new SaldoCaixaBancoPersistencia(new GravacaoQueFalha()),
            Repositorio(), _contexto.Object);

        var acao = () => handler.ExecutarAsync(new IncluirMovimentoCommand(Lancamento(D05, 10m)));

        await acao.Should().ThrowAsync<InvalidOperationException>().WithMessage(GravacaoQueFalha.Mensagem);
        _escrita.ChangeTracker.Clear();
        (await NumeroSequencial()).Should().Be(antes);
    }

    [Fact]
    public async Task Inclusao_com_o_sequencial_real_usa_o_proximo_numero_do_movimento()
    {
        var conexao = Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION")!;
        await using var framework = new VersatusDbContext(new DbContextOptionsBuilder<VersatusDbContext>().UseSqlServer(conexao).Options);
        var gerador = new GeradorSequencialService(
            new SequenciaRepository(framework, [new ParticipanteTransacaoEf<GestaoFinanceiraDbContext>(_escrita)]), _contexto.Object);
        var antes = await NumeroSequencial();
        var servico = Servico();

        var r = await new IncluirMovimentoHandler(servico, Persistencia(servico, gerador), Saldo(), Repositorio(), _contexto.Object)
            .ExecutarAsync(new IncluirMovimentoCommand(Lancamento(D05, 10m)));
        _escrita.ChangeTracker.Clear();

        r.IsSuccess.Should().BeTrue(Erros(r));
        var esperado = (antes ?? 0) + 1;
        r.Value!.IdMovimentoFinanceiro.Should().Be(esperado);
        (await NumeroSequencial()).Should().Be(esperado);
    }

    private async Task<int?> NumeroSequencial()
        => (await _escrita.Database.SqlQuery<int?>($"""
            SELECT i.NUMERO AS Value FROM GLOSEQUENCIALITEM i JOIN GLOSEQUENCIAL s ON s.IDGLOSEQUENCIAL = i.IDGLOSEQUENCIAL
            WHERE s.NOMEOBJETO = {MovimentoFinanceiroPersistencia.NomeSequencial} AND i.IDGLOFILIAL = {Filial} AND i.IDGLOEMPRESA IS NULL
            """).ToListAsync()).SingleOrDefault();

    // ---- montagem ------------------------------------------------------------------------------------

    private MovimentoFinanceiro Lancamento(DateTime data, decimal valor) => new()
    {
        IdCaixaBanco = Caixa,
        IdOperacao = _operacao.IdOperacao,
        DataMovimento = data,
        IdNatureza = Natureza,
        Valor = valor,
        Historico = "T06B BANCO REAL",
    };

    private MovimentoCadastroConsulta Cadastro() => new(_leitura, _contexto.Object);

    private IMovimentoFinanceiroRepository Repositorio() => new RepositorioMovimentoComSavepoint(new MovimentoFinanceiroRepository(_escrita, _leitura), _externa);

    private MovimentoFinanceiroService Servico() => new(Repositorio(), new CaixaBancoRepository(_escrita, _leitura),
        new ContaBancariaRepository(_escrita, _leitura), _caixaService.Object, _periodos.Object, Mock.Of<IDominioRepository>(),
        Mock.Of<IDataBloqueioPorta>(), Cadastro(), new CadastroDocumentoConsulta(_leitura, _contexto.Object), new RateioMovimentoPendente(),
        _parametros.Object, _contexto.Object);

    private MovimentoFinanceiroPersistencia Persistencia(MovimentoFinanceiroService servico, IGeradorSequencial? gerador = null)
    {
        var dominioPeriodo = new DominioPeriodoRepository(_escrita, _leitura);
        return new MovimentoFinanceiroPersistencia(servico, Repositorio(), Cadastro(), new FormaPagamentoCadastroConsulta(_leitura, _contexto.Object),
            _periodos.Object, new DominioPeriodoFormaPagtoService(dominioPeriodo, _periodos.Object, _parametros.Object, _sequencial.Object, _contexto.Object),
            dominioPeriodo, new CaixaBancoRepository(_escrita, _leitura), gerador ?? _sequencial.Object, _contexto.Object);
    }

    private SaldoCaixaBancoPersistencia Saldo() => new(new SaldoCaixaBancoGravacao(_escrita));

    private async Task<Result<MovimentoFinanceiro>> Incluir(MovimentoFinanceiro movimento)
    {
        try
        {
            var servico = Servico();
            return await new IncluirMovimentoHandler(servico, Persistencia(servico), Saldo(), Repositorio(), _contexto.Object)
                .ExecutarAsync(new IncluirMovimentoCommand(movimento));
        }
        finally { _escrita.ChangeTracker.Clear(); }
    }

    private async Task<Result<MovimentoFinanceiro>> Alterar(MovimentoFinanceiro movimento)
    {
        try
        {
            var servico = Servico();
            return await new AlterarMovimentoHandler(servico, Persistencia(servico), Saldo(), Repositorio(), _contexto.Object)
                .ExecutarAsync(new AlterarMovimentoCommand(movimento));
        }
        finally { _escrita.ChangeTracker.Clear(); }
    }

    private async Task<Result<MovimentoFinanceiro>> Excluir(int id)
    {
        try
        {
            return await new ExcluirMovimentoHandler(Persistencia(Servico()), Saldo(), Repositorio(), _contexto.Object)
                .ExecutarAsync(new ExcluirMovimentoCommand(id));
        }
        finally { _escrita.ChangeTracker.Clear(); }
    }

    // ---- SQL direto (na transação externa) -------------------------------------------------------------

    private Task Sql(FormattableString sql) => _escrita.Database.ExecuteSqlInterpolatedAsync(sql);

    /// <summary>Caixa conferido até <paramref name="ultima"/>, com uma linha de saldo conferida em <paramref name="data"/>.</summary>
    private async Task Conferir(DateTime ultima, DateTime data)
    {
        await Sql($"""
            INSERT INTO FINSALDOCAIXABANCO (IDFINCAIXABANCO, IDGLOFILIAL, DATASALDO, SALDOANTERIOR, TOTALDEBITO, TOTALCREDITO, CONFERIDO, SALDOANTERIORCONCILIADO, TOTALDEBITOCONCILIADO, TOTALCREDITOCONCILIADO)
            VALUES ({Caixa}, {Filial}, {data}, 0, 0, 0, 1, 0, 0, 0)
            """);
        await Sql($"UPDATE FINSALDOCAIXABANCO SET CONFERIDO = 1 WHERE IDGLOFILIAL = {Filial} AND IDFINCAIXABANCO = {Caixa}");
        await Sql($"UPDATE FINCAIXABANCO SET ULTIMADATACONFERIDA = {ultima} WHERE IDGLOFILIAL = {Filial} AND IDFINCAIXABANCO = {Caixa}");
    }

    private sealed record MovimentoLinha(int Id, int IdCaixaBanco, int IdOperacao, DateTime DataMovimento, int IdNatureza, decimal Valor,
        int? IdProcessoOrigem, int? IdOrigem, int? IdUsuarioInclusao);

    private Task<List<MovimentoLinha>> Movimentos() => _escrita.Database.SqlQuery<MovimentoLinha>($"""
        SELECT IDFINMOVIMENTO AS Id, IDFINCAIXABANCO AS IdCaixaBanco, IDGLOOPERACAO AS IdOperacao, DATAMOVIMENTO AS DataMovimento,
            IDNATUREZA AS IdNatureza, CAST(VALOR AS DECIMAL(17,2)) AS Valor, IDPROCESSOORIGEM AS IdProcessoOrigem, IDORIGEM AS IdOrigem,
            IDGLOUSUARIOINCLUSAO AS IdUsuarioInclusao
        FROM FINMOVIMENTO WHERE IDGLOFILIAL = {Filial} AND IDFINMOVIMENTO >= {PrimeiroMovimento} AND IDFINMOVIMENTO < {PrimeiroMovimento + 100}
        ORDER BY IDFINMOVIMENTO
        """).ToListAsync();

    private async Task<string?> Historico(int id)
        => (await _escrita.Database.SqlQuery<string?>(
            $"SELECT HISTORICO AS Value FROM FINMOVIMENTO WHERE IDGLOFILIAL = {Filial} AND IDFINMOVIMENTO = {id}").ToListAsync()).Single();

    private async Task<decimal?> SaldoCaixa()
        => (await _escrita.Database.SqlQuery<decimal?>(
            $"SELECT SALDO AS Value FROM FINCAIXABANCO WHERE IDGLOFILIAL = {Filial} AND IDFINCAIXABANCO = {Caixa}").ToListAsync()).Single();

    private async Task<DateTime?> UltimaDataConferida()
        => (await _escrita.Database.SqlQuery<DateTime?>(
            $"SELECT ULTIMADATACONFERIDA AS Value FROM FINCAIXABANCO WHERE IDGLOFILIAL = {Filial} AND IDFINCAIXABANCO = {Caixa}").ToListAsync()).Single();

    private Task<List<SaldoCaixaBanco>> LinhasSaldo()
        => _escrita.SaldosCaixaBanco.AsNoTracking().Where(x => x.IdFilial == Filial && x.IdCaixaBanco == Caixa)
            .OrderBy(x => x.DataSaldo).ToListAsync();

    private static string Erros<T>(Result<T> r) => string.Join(" | ", r.Errors.Select(e => e.Mensagem));

    /// <summary>A gravação do saldo que falha: prova que o movimento já gravado é desfeito junto.</summary>
    private sealed class GravacaoQueFalha : ISaldoCaixaBancoGravacao
    {
        public const string Mensagem = "falha simulada na gravação do saldo";

        public Task<IDbContextTransaction> IniciarTransacaoAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<int> SomarNaDataAsync(ItemSaldoCaixa item, IReadOnlyDictionary<string, decimal> valores, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException(Mensagem);

        public Task SomarNasDatasPosterioresAsync(ItemSaldoCaixa item, IReadOnlyDictionary<string, decimal> saldos, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException(Mensagem);

        public Task<SaldoCaixaBanco?> ObterLinhaAnteriorAsync(int idFilial, int idCaixaBanco, DateTime data, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException(Mensagem);

        public Task InserirLinhaAsync(SaldoCaixaBanco linha, CancellationToken cancellationToken = default) => throw new InvalidOperationException(Mensagem);

        public Task<IReadOnlyList<SaldoPersistidoRecalculo>> ListarSaldosPersistidosAsync(int idFilial, FiltroRecalculoSaldo filtro,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task ZerarSaldoFinanceiroAsync(int idFilial, FiltroRecalculoSaldo filtro, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<LinhaMovimentoRecalculo>> ListarMovimentosRecalculoAsync(int idFilial, FiltroRecalculoSaldo filtro,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task AtualizarCaixaBancoAsync(int idFilial, AtualizarCaixaBanco passo, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    /// <summary>O repositório real com uma troca: a transação do handler vira um savepoint da transação externa do teste.</summary>
    private sealed class RepositorioMovimentoComSavepoint(MovimentoFinanceiroRepository alvo, IDbContextTransaction externa) : IMovimentoFinanceiroRepository
    {
        public async Task<IDbContextTransaction> IniciarTransacaoAsync(CancellationToken cancellationToken = default)
        {
            var nome = "T06B_" + Guid.NewGuid().ToString("N")[..8];
            await externa.CreateSavepointAsync(nome, cancellationToken);
            return new TransacaoSavepoint(externa, nome);
        }

        public Task<bool> ExisteRateioAsync(MovimentoFinanceiro movimento, CancellationToken cancellationToken = default)
            => alvo.ExisteRateioAsync(movimento, cancellationToken);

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

    private sealed class TransacaoSavepoint(IDbContextTransaction externa, string nome) : IDbContextTransaction
    {
        private bool _concluida;

        public Guid TransactionId => externa.TransactionId;

        public void Commit() => _concluida = true;

        public Task CommitAsync(CancellationToken cancellationToken = default)
        {
            _concluida = true;
            return Task.CompletedTask;
        }

        public void Rollback()
        {
            _concluida = true;
            externa.RollbackToSavepoint(nome);
        }

        public Task RollbackAsync(CancellationToken cancellationToken = default)
        {
            _concluida = true;
            return externa.RollbackToSavepointAsync(nome, cancellationToken);
        }

        public void Dispose()
        {
            if (!_concluida) Rollback();
        }

        public async ValueTask DisposeAsync()
        {
            if (!_concluida) await RollbackAsync();
        }
    }
}
