using System.Reflection;
using FluentAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Moq;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.Framework.Context;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Handlers.Documentos;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Infrastructure;
using Versatus.GestaoFinanceira.Infrastructure.Repositories;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E4.BancoReal;

// Cobre (E4-T08b): o que os testes InMemory das T07 não alcançam — a trigger TRGFINDOCUMENTOPARCELA (uma parcela
// por comando, DÚVIDA-E4-6), o rollback de verdade, o UPDATE parcial da manutenção, o DELETE da imagem do boleto e
// a FK que barra a exclusão.
//
// Rodam no SQL Server de dev (VERSATUS_SQL_CONNECTION) dentro de UMA transação externa sempre desfeita no fim:
// nada fica gravado. A transação de cada handler vira um savepoint dessa transação externa, para que o rollback
// do handler também seja exercitado. O CI pula esta classe (Categoria=BancoReal).
[Trait("Categoria", "BancoReal")]
public sealed class DocumentoBancoRealTests : IAsyncLifetime
{
    // Cadastros reais do banco de dev (consultados só leitura antes de escrever o teste).
    private const int Filial = 1;
    private const int Empresa = 1;
    private const int Usuario = 1;
    private const int Operacao = 9;          // Provisão de documento a receber; sem regra de rateio na filial 1
    private const int Cliente = 2;           // GLOENTIDADE.CLIENTE = 1 e linha em GLOCLIENTE
    private const int TipoDocumento = 3;     // não sequencial
    private const int Condicao = 2;          // "Livre"
    private const int Indice = 1;
    private const int Portador = 1;
    private const int FormaCobranca = 1;     // Cobrador
    private const int PrimeiroId = 900000;

    private static readonly DateTime Emissao = new(2027, 1, 4);

    private SqlConnection _conexao = null!;
    private GestaoFinanceiraDbContext _escrita = null!;
    private GestaoFinanceiraReadDbContext _leitura = null!;
    private IDbContextTransaction _externa = null!;
    private readonly Mock<IContextoExecucao> _contexto = new();
    private readonly Mock<IParametroRepository> _parametros = new();
    private readonly SequencialFalso _sequencial = new() { Inicio = PrimeiroId };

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

        _contexto.SetupGet(c => c.IdFilial).Returns(Filial);
        _contexto.SetupGet(c => c.IdEmpresa).Returns(Empresa);
        _contexto.SetupGet(c => c.IdUsuario).Returns(Usuario);
        Parametro(DocumentoPersistencia.ParametroVerificarDocumentoExiste, "True");
        Parametro(DocumentoPersistencia.ParametroPortadorPadrao, Portador.ToString());
    }

    public async Task DisposeAsync()
    {
        await _externa.RollbackAsync();
        await _externa.DisposeAsync();
        await _escrita.DisposeAsync();
        await _leitura.DisposeAsync();
        await _conexao.DisposeAsync();
    }

    // ---- Inclusão + trigger --------------------------------------------------------------------------

    [Fact]
    public async Task Inclusao_GravaDocumentoEParcelasEATriggerContaCadaParcela()
    {
        var antes = await Estatisticas();

        var r = await Incluir(DocumentoNovo(150m, 250m));

        r.IsSuccess.Should().BeTrue(Erros(r));
        var id = r.Value!.IdDocumento;
        id.Should().BeGreaterThanOrEqualTo(PrimeiroId);
        (await Contar($"SELECT COUNT(*) AS Value FROM FINDOCUMENTO WHERE IDFINDOCUMENTO = {id} AND IDGLOFILIAL = {Filial}")).Should().Be(1);
        (await Contar($"SELECT COUNT(*) AS Value FROM FINDOCUMENTOPARCELA WHERE IDFINDOCUMENTO = {id} AND IDGLOFILIAL = {Filial}")).Should().Be(2);

        // Uma parcela por comando: a trigger processa uma linha por vez, então a estatística do cliente
        // só soma as duas parcelas (quantidade 2, valor 400) se cada INSERT for um comando próprio.
        var depois = await Estatisticas();
        Diferenca(antes, depois).Should().ContainSingle(d => d.Quantidade == 2 && d.Valor == 400m,
            "a trigger tem de contar as duas parcelas; diferenças: {0}", Descrever(Diferenca(antes, depois)));
    }

    [Fact]
    public async Task Inclusao_FalhaNaParcela_DesfazODocumento()
    {
        var documento = DocumentoNovo(150m, 250m);
        documento.Parcelas.Last().IdPortador = 999_999;       // FK_FINDOCUMENTOPARCELA_GLOPORTADOR recusa

        var acao = () => Incluir(documento);

        await acao.Should().ThrowAsync<DbUpdateException>();
        (await Contar($"SELECT COUNT(*) AS Value FROM FINDOCUMENTO WHERE IDFINDOCUMENTO >= {PrimeiroId}")).Should().Be(0);
        (await Contar($"SELECT COUNT(*) AS Value FROM FINDOCUMENTOPARCELA WHERE IDFINDOCUMENTO >= {PrimeiroId}")).Should().Be(0);
    }

    // ---- Alteração ---------------------------------------------------------------------------------

    [Fact]
    public async Task Alteracao_RegravaParcelasEMantemAEstatisticaCoerente()
    {
        var id = await IncluirGravado(150m, 250m);
        var antes = await Estatisticas();

        var editado = await Gravado(id);
        editado.Historico = "alterado no banco real";
        editado.Parcelas.First().Valor = 100m;
        editado.Parcelas.Last().Valor = 300m;

        var r = await Alterar(editado);

        r.IsSuccess.Should().BeTrue(Erros(r));
        var depois = await Gravado(id);
        depois.Historico.Should().Be("alterado no banco real");
        depois.Parcelas.OrderBy(p => p.NumeroParcela).Select(p => p.Valor).Should().Equal(100m, 300m);
        // UPDATE das duas parcelas: a trigger tira o valor antigo e põe o novo; o total (400) não muda.
        Diferenca(antes, await Estatisticas()).Should().OnlyContain(d => d.Quantidade == 0 && d.Valor == 0m);
    }

    // ---- Manutenção: UPDATE parcial e DELETE da imagem -----------------------------------------------

    [Fact]
    public async Task Manutencao_AtualizaSoAsColunasDaTelaEApagaAImagemDoBoleto()
    {
        var id = await IncluirGravado(150m, 250m);
        var parcela = (await Gravado(id)).Parcelas.OrderBy(p => p.NumeroParcela).First();
        await Executar($"UPDATE FINDOCUMENTOPARCELA SET BOLETO = 1, NOSSONUMERO = '123', CODIGOBARRA = '999' WHERE IDFINDOCUMENTOPARCELA = {parcela.IdDocumentoParcela} AND IDGLOFILIAL = {Filial}");
        await Executar($"INSERT INTO FINDOCUMENTOPARCELAIMAGEM (IDFINDOCUMENTOPARCELA, IDGLOFILIAL, IMAGEMBARRABOLETO) VALUES ({parcela.IdDocumentoParcela}, {Filial}, 0x01)");
        _escrita.ChangeTracker.Clear();

        var r = await Manutencao(new ManutencaoDocumento(id, "MAN-1", "CED-1", "manutenção",
            [new ParcelaManutencao(parcela.IdDocumentoParcela, Boleto: false, Remessa: false, Portador, FormaCobranca,
                null, null, null, null, null, null, null, null, null, null)]));

        r.IsSuccess.Should().BeTrue(Erros(r));
        var depois = await Gravado(id);
        depois.NumeroDocumento.Should().Be("MAN-1");
        depois.NumeroCedente.Should().Be("CED-1");
        depois.Historico.Should().Be("manutenção");
        depois.Valor.Should().Be(400m);                                   // fora da tela: intocado
        var editada = depois.Parcelas.Single(p => p.IdDocumentoParcela == parcela.IdDocumentoParcela);
        editada.Boleto.Should().BeFalse();
        editada.NossoNumero.Should().BeNullOrEmpty();
        editada.CodigoBarras.Should().BeNullOrEmpty();
        editada.Valor.Should().Be(150m);                                  // fora da tela: intocado
        (await Contar($"SELECT COUNT(*) AS Value FROM FINDOCUMENTOPARCELAIMAGEM WHERE IDFINDOCUMENTOPARCELA = {parcela.IdDocumentoParcela}"))
            .Should().Be(0);
    }

    // ---- Cancelamento --------------------------------------------------------------------------------

    [Fact]
    public async Task Cancelamento_DeTodasAsParcelas_DeixaODocumentoCancelado()
    {
        var id = await IncluirGravado(150m, 250m);
        var parcelas = (await Gravado(id)).Parcelas.Select(p => p.IdDocumentoParcela).ToArray();
        var antes = await Estatisticas();

        var r = await new CancelarDocumentoHandler(Persistencia(), Repositorio())
            .ExecutarAsync(new CancelarDocumentoCommand(id, parcelas, "teste banco real", Emissao));

        r.IsSuccess.Should().BeTrue(Erros(r));
        _escrita.ChangeTracker.Clear();
        var depois = await Gravado(id);
        depois.IdSituacao.Should().Be(SituacaoDocumento.Cancelado);
        depois.ValorCancelado.Should().Be(400m);
        depois.Parcelas.Should().OnlyContain(p => p.IdSituacao == SituacaoDocumento.Cancelado && p.ValorCancelado == p.Valor);
        (await Contar($"SELECT COUNT(*) AS Value FROM FINDOCTOCANCELADO WHERE IDFINDOCUMENTO = {id} AND IDGLOFILIAL = {Filial}")).Should().Be(1);
        (await Contar($"SELECT COUNT(*) AS Value FROM FINDOCTOCANCELADOPARCELA WHERE IDFINDOCTOCANCELADO = {r.Value!.IdDoctoCancelado}"))
            .Should().Be(2);
        // A trigger viu o cancelamento: as duas parcelas deixam de estar pendentes.
        Diferenca(antes, await Estatisticas()).Should().Contain(d => d.Quantidade == -2 && d.Valor == -400m,
            "diferenças: {0}", Descrever(Diferenca(antes, await Estatisticas())));
    }

    // ---- Exclusão ------------------------------------------------------------------------------------

    [Fact]
    public async Task Exclusao_ApagaTudoEDesfazAEstatistica()
    {
        var antes = await Estatisticas();
        var id = await IncluirGravado(150m, 250m);

        var r = await new ExcluirDocumentoHandler(Persistencia(), Repositorio()).ExecutarAsync(new ExcluirDocumentoCommand(id));

        r.IsSuccess.Should().BeTrue(Erros(r));
        (await Contar($"SELECT COUNT(*) AS Value FROM FINDOCUMENTO WHERE IDFINDOCUMENTO = {id}")).Should().Be(0);
        (await Contar($"SELECT COUNT(*) AS Value FROM FINDOCUMENTOPARCELA WHERE IDFINDOCUMENTO = {id}")).Should().Be(0);
        Diferenca(antes, await Estatisticas()).Should().OnlyContain(d => d.Quantidade == 0 && d.Valor == 0m);
    }

    [Fact]
    public async Task Exclusao_BarradaPorFkDeOutraTabela_NaoApagaNada()
    {
        var id = await IncluirGravado(150m, 250m);
        var parcela = (await Gravado(id)).Parcelas.First().IdDocumentoParcela;
        // A imagem do boleto referencia a parcela (FK sem cascata) e a exclusão não a apaga, como no legado.
        await Executar($"INSERT INTO FINDOCUMENTOPARCELAIMAGEM (IDFINDOCUMENTOPARCELA, IDGLOFILIAL, IMAGEMBARRABOLETO) VALUES ({parcela}, {Filial}, 0x01)");
        _escrita.ChangeTracker.Clear();

        var acao = () => new ExcluirDocumentoHandler(Persistencia(), Repositorio()).ExecutarAsync(new ExcluirDocumentoCommand(id));

        await acao.Should().ThrowAsync<DbUpdateException>();
        (await Contar($"SELECT COUNT(*) AS Value FROM FINDOCUMENTO WHERE IDFINDOCUMENTO = {id}")).Should().Be(1);
        (await Contar($"SELECT COUNT(*) AS Value FROM FINDOCUMENTOPARCELA WHERE IDFINDOCUMENTO = {id}")).Should().Be(2);
    }

    // ---- Montagem ------------------------------------------------------------------------------------

    private static Documento DocumentoNovo(params decimal[] valores)
    {
        var documento = new Documento
        {
            IdTipoDocumento = TipoDocumento,
            NumeroDocumento = "BANCO-REAL-T08B",
            NumeroCedente = string.Empty,
            Historico = "teste E4-T08b",
            IdOperacao = Operacao,
            IdCondicaoPagamento = Condicao,
            IdIndiceEconomico = Indice,
            IdIndiceConversao = Indice,
            IdEntidade = Cliente,
            PagarReceber = PagarReceberTipo.Receber,
            DataEmissao = Emissao,
            Valor = valores.Sum(),
        };
        for (var i = 0; i < valores.Length; i++)
            documento.AdicionarParcela(new DocumentoParcela
            {
                NumeroParcela = i + 1,
                Ativo = true,
                IdSituacao = SituacaoDocumento.Aberto,
                TipoRegistro = RegistroDocumentoTipo.Normal,
                IdPortador = Portador,
                IdFormaCobrancaParcela = FormaCobranca,
                DataVencimento = Emissao.AddDays(30 * (i + 1)),
                Valor = valores[i],
            });
        return documento;
    }

    private async Task<int> IncluirGravado(params decimal[] valores)
    {
        var r = await Incluir(DocumentoNovo(valores));
        r.IsSuccess.Should().BeTrue(Erros(r));
        return r.Value!.IdDocumento;
    }

    private async Task<Result<Documento>> Incluir(Documento documento)
    {
        try { return await new IncluirDocumentoHandler(Persistencia(), Repositorio()).ExecutarAsync(new IncluirDocumentoCommand(documento)); }
        finally { _escrita.ChangeTracker.Clear(); }
    }

    private async Task<Result<Documento>> Alterar(Documento documento)
    {
        try { return await new AlterarDocumentoHandler(Persistencia(), Repositorio()).ExecutarAsync(new AlterarDocumentoCommand(documento)); }
        finally { _escrita.ChangeTracker.Clear(); }
    }

    private async Task<Result<Documento>> Manutencao(ManutencaoDocumento comando)
    {
        try
        {
            var servico = new DocumentoManutencaoService(Repositorio(), Cadastro(), Persistencia(), new RateioDocumentoPendente(_leitura, _contexto.Object),
                new ImagemBoletoParcelaSql(_escrita), _sequencial, _contexto.Object);
            return await new ManutencaoDocumentoHandler(servico, Repositorio()).ExecutarAsync(comando);
        }
        finally { _escrita.ChangeTracker.Clear(); }
    }

    private async Task<Documento> Gravado(int id)
        => (await new DocumentoRepository(_escrita, _leitura).ObterCompletoAsync(id, Filial))!;

    private IDocumentoRepository Repositorio() => RepositorioComSavepoint.Criar(new DocumentoRepository(_escrita, _leitura), _externa);

    private CadastroDocumentoConsulta Cadastro() => new(_leitura, _contexto.Object);

    private DocumentoPersistencia Persistencia() => new(
        Cadastro(),
        new DataBloqueioConsulta(_parametros.Object, _contexto.Object),
        new RateioTributoPendente(_parametros.Object, _contexto.Object),
        new ComissaoDocumentoPendente(),
        Repositorio(),
        _parametros.Object,
        _contexto.Object,
        new ConversorFalso(),
        new DocumentoGeracaoParcelasService(Cadastro(), new CalendarioConsulta(_leitura), _parametros.Object, _contexto.Object),
        _sequencial,
        new RateioDocumentoPendente(_leitura, _contexto.Object),
        new ComissaoGravacaoPendente());

    private void Parametro(string nome, string valor)
        => _parametros.Setup(p => p.GetParametroValorAsync(nome, It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(valor);

    // ---- SQL direto (na transação externa) -------------------------------------------------------------

    // Interpolação = parâmetros SQL (SqlQuery/ExecuteSql com FormattableString).
    private Task<int> Contar(FormattableString sql) => _escrita.Database.SqlQuery<int>(sql).SingleAsync();

    private Task<int> Executar(FormattableString sql) => _escrita.Database.ExecuteSqlAsync(sql);

    private sealed record Estatistica(int Tipo, decimal Quantidade, decimal Valor);

    private async Task<List<Estatistica>> Estatisticas()
        => await _escrita.Database.SqlQuery<Estatistica>(
                $"SELECT IDTIPOESTATISTICA AS Tipo, CAST(ISNULL(QUANTIDADE, 0) AS DECIMAL(17,2)) AS Quantidade, CAST(ISNULL(VALOR, 0) AS DECIMAL(17,2)) AS Valor FROM GLOESTATISTICACLIENTE WHERE IDGLOCLIENTE = {Cliente} AND IDGLOFILIAL = {Filial}")
            .ToListAsync();

    private static List<Estatistica> Diferenca(List<Estatistica> antes, List<Estatistica> depois)
        => antes.Select(e => e.Tipo).Union(depois.Select(e => e.Tipo)).Order()
            .Select(t => new Estatistica(t,
                depois.Where(e => e.Tipo == t).Sum(e => e.Quantidade) - antes.Where(e => e.Tipo == t).Sum(e => e.Quantidade),
                depois.Where(e => e.Tipo == t).Sum(e => e.Valor) - antes.Where(e => e.Tipo == t).Sum(e => e.Valor)))
            .ToList();

    private static string Descrever(IEnumerable<Estatistica> d) => string.Join("; ", d.Select(e => $"{e.Tipo}: {e.Quantidade} / {e.Valor}"));

    private static string Erros<T>(Result<T> r) => string.Join(" | ", r.Errors.Select(e => e.Mensagem));
}

/// <summary>
/// Repositório real com uma única troca: a transação do handler vira um savepoint da transação externa do teste.
/// Commit só marca como concluída; sair sem commit volta ao savepoint (o rollback do handler, de verdade).
/// </summary>
public class RepositorioComSavepoint : DispatchProxy
{
    private IDocumentoRepository _alvo = null!;
    private IDbContextTransaction _externa = null!;

    internal static IDocumentoRepository Criar(IDocumentoRepository alvo, IDbContextTransaction externa)
    {
        var proxy = Create<IDocumentoRepository, RepositorioComSavepoint>();
        var self = (RepositorioComSavepoint)(object)proxy;
        self._alvo = alvo;
        self._externa = externa;
        return proxy;
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        if (targetMethod!.Name == nameof(IDocumentoRepository.IniciarTransacaoAsync))
            return IniciarAsync((CancellationToken)args![0]!);
        try { return targetMethod.Invoke(_alvo, args); }
        catch (TargetInvocationException e) when (e.InnerException is not null) { throw e.InnerException; }
    }

    private async Task<IDbContextTransaction> IniciarAsync(CancellationToken cancellationToken)
    {
        var nome = "T08B_" + Guid.NewGuid().ToString("N")[..8];
        await _externa.CreateSavepointAsync(nome, cancellationToken);
        return new TransacaoSavepoint(_externa, nome);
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
