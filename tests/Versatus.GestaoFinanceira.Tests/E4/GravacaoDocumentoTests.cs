using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Moq;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.GestaoFinanceira.Application.Handlers.Documentos;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.GestaoFinanceira.Infrastructure;
using Versatus.GestaoFinanceira.Infrastructure.Repositories;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E4;

// Cobre (E4-T07a1): OP-E4-01, 06, 17..21, 28 · OP-E1-01, 08, 09 · DÚVIDA-E4-5/6 · portas pendentes de comissão e rateio.
public class GravacaoDocumentoTests : IDisposable
{
    private const int Usuario = 7;

    private readonly CenarioE4 _cenario = new();
    private readonly CadastroDocumentoFalso _cadastro = new();
    private readonly Mock<IParametroRepository> _parametros = new();
    private readonly SequencialFalso _sequencial = new();
    private readonly ConversorFalso _conversor = new();
    private PortaGravacaoFalsa _rateio = new();
    private PortaGravacaoFalsa _comissao = new();

    public GravacaoDocumentoTests()
    {
        _cenario.Contexto.SetupGet(c => c.IdEmpresa).Returns(1);
        _cenario.Contexto.SetupGet(c => c.IdUsuario).Returns(Usuario);
        Parametro(DocumentoPersistencia.ParametroVerificarDocumentoExiste, "True");
        Parametro(DocumentoPersistencia.ParametroPortadorPadrao, "1");
        _cadastro.FormasCobranca[6] = FormaCobrancaTipo.Boleto;
        _cadastro.FormasCobranca[8] = FormaCobrancaTipo.Duplicata;
    }

    public void Dispose() => _cenario.Dispose();

    // ---- OP-E4-01 — inclusão ---------------------------------------------------------------------

    [Fact]
    public async Task OP_E4_01_Inclusao_GeraChavesOrigemSituacaoEAuditoria()
    {
        var r = await Incluir(DocumentoNovo());

        r.IsSuccess.Should().BeTrue(Erros(r));
        var gravado = await Gravado(r.Value!.IdDocumento);
        gravado.IdDocumento.Should().Be(1000);
        gravado.IdFilial.Should().Be(CenarioE4.Filial);
        gravado.IdOrigem.Should().Be(gravado.IdDocumento);                 // ObjectGenerator: gerado por ele mesmo
        gravado.IdProcessoOrigem.Should().Be(ProcessoOrigem.Documento);
        gravado.IdSituacao.Should().Be(SituacaoDocumento.Aberto);          // CALC-E4-03
        gravado.IdUsuarioInclusao.Should().Be(Usuario);
        gravado.IdUsuarioAlteracao.Should().Be(Usuario);
        gravado.DataInclusao.Should().Be(DateTime.Today);
        gravado.ValorConvertido.Should().Be(300m);                         // mesmo índice: valor inalterado
        _sequencial.Pedidos.Should().Equal(DocumentoPersistencia.NomeSequencial, DocumentoPersistencia.NomeSequencialParcela);
    }

    [Fact]
    public async Task OP_E4_17_Inclusao_PreparaAsParcelas()
    {
        var r = await Incluir(DocumentoNovo());

        var parcela = (await Gravado(r.Value!.IdDocumento)).Parcelas.Single();
        parcela.IdDocumentoParcela.Should().Be(1000);
        parcela.IdDocumento.Should().Be(r.Value.IdDocumento);
        parcela.IdFilial.Should().Be(CenarioE4.Filial);
        parcela.DataCobranca.Should().Be(parcela.DataVencimento);         // cobrança vazia = vencimento
        parcela.IdSituacao.Should().Be(SituacaoDocumento.Aberto);          // CALC-E4-16
        parcela.ValorConvertido.Should().Be(300m);                         // CALC-E4-15
    }

    [Fact]
    public async Task OP_E4_01_TipoSequencialSemNumero_UsaOSequencialDoTipo()
    {
        _cadastro.TiposDocumento[3] = new TipoDocumentoInfo(3, "Duplicata", true, DisponibilidadeTipoDocumento.Ambos);
        var documento = DocumentoNovo();
        documento.NumeroDocumento = "";

        var r = await Incluir(documento);

        r.IsSuccess.Should().BeTrue(Erros(r));
        (await Gravado(r.Value!.IdDocumento)).NumeroDocumento.Should().Be("1000");
        _sequencial.Pedidos.Should().Contain(DocumentoPersistencia.NomeSequencialTipoDocumento(3));
    }

    [Fact]
    public async Task OP_E4_01_TipoNaoSequencial_MantemONumeroInformado()
    {
        var r = await Incluir(DocumentoNovo());
        (await Gravado(r.Value!.IdDocumento)).NumeroDocumento.Should().Be("DOC-0");
        _sequencial.Pedidos.Should().NotContain(DocumentoPersistencia.NomeSequencialTipoDocumento(3));
    }

    [Theory]
    [InlineData("True", false, true)]
    [InlineData("True", true, false)]
    [InlineData("False", false, false)]
    public async Task OP_E4_01_LiberacaoAutomatica(string parametro, bool usuarioRequer, bool liberado)
    {
        Parametro(DocumentoPersistencia.ParametroRequerLiberacaoDoctoPagar, parametro);
        _cadastro.UsuariosRequerLiberacao[Usuario] = usuarioRequer;
        _cadastro.Operacoes[4] = new OperacaoDocumentoInfo(4, (int)OperacaoTipo.Pagar, "Op pagar");
        _cadastro.Entidades[99] = new EntidadePapeis(false, true, false);

        var r = await Incluir(DocumentoNovo(PagarReceberTipo.Pagar));

        r.IsSuccess.Should().BeTrue(Erros(r));
        var gravado = await Gravado(r.Value!.IdDocumento);
        gravado.DocumentoLiberado.Should().Be(liberado);
        gravado.IdUsuarioLiberacao.Should().Be(liberado ? Usuario : null);
    }

    [Fact]
    public async Task OP_E4_01_HistoricoPadrao_TrocaAsMarcacoes()
    {
        _cadastro.EntidadesHistorico[99] = new EntidadeHistoricoInfo("Cliente", false, false, null);
        var documento = DocumentoNovo();
        documento.Historico = "Doc {Numero} de {Entidade} - {TipoDocumento} {ValorTotal} {Outro}";

        var r = await Incluir(documento);

        (await Gravado(r.Value!.IdDocumento)).Historico.Should().Be("Doc DOC-0 de 99 - Cliente - Duplicata 300,00 (n/d)");
    }

    // ---- DÚVIDA-E4-5 / portas pendentes / valor convertido ----------------------------------------

    [Fact]
    public async Task DUVIDA_E4_5_CondicaoZero_RecusaSemGravar()
    {
        var documento = DocumentoNovo();
        documento.IdCondicaoPagamento = 0;

        var r = await Incluir(documento);

        Erros(r).Should().Contain(DocumentoPersistencia.MsgCondicaoObrigatoria);
        (await _cenario.ReadContext.Documentos.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Comissao_PortaPendente_RecusaSemGravar()
    {
        _comissao = new PortaGravacaoFalsa(ComissaoGravacaoPendente.Mensagem);
        var r = await Incluir(DocumentoNovo());
        Erros(r).Should().Be(ComissaoGravacaoPendente.Mensagem);
        (await _cenario.ReadContext.Documentos.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Rateio_PortaPendente_RecusaSemGravar()
    {
        _rateio = new PortaGravacaoFalsa(RateioDocumentoPendente.MensagemRateioGravado);
        var r = await Incluir(DocumentoNovo());
        Erros(r).Should().Be(RateioDocumentoPendente.MensagemRateioGravado);
        (await _cenario.ReadContext.Documentos.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task OP_E1_09_ValorConvertido_ConverteParaOIndiceDeConversao()
    {
        var documento = DocumentoNovo();
        documento.IdIndiceConversao = 2;

        var r = await Incluir(documento);

        (await Gravado(r.Value!.IdDocumento)).ValorConvertido.Should().Be(600m);
        _conversor.Chamadas.Should().Contain((1, 2));
    }

    [Fact]
    public async Task OP_E1_09_IndiceDeConversaoZero_UsaOIndicePadrao()
    {
        var documento = DocumentoNovo();
        documento.IdIndiceConversao = 0;

        await Incluir(documento);

        _conversor.Chamadas.Should().Contain((1, null));
    }

    [Fact]
    public async Task OP_E1_09_SemIndiceEconomico_ValorConvertidoZero()
    {
        var documento = DocumentoNovo();
        documento.IdIndiceEconomico = 0;

        var r = await Incluir(documento);

        (await Gravado(r.Value!.IdDocumento)).ValorConvertido.Should().Be(0m);
        _conversor.Chamadas.Should().BeEmpty();
    }

    [Fact]
    public async Task OP_E1_09_FalhaNaConversao_RecusaSemGravar()
    {
        _conversor.Erro = "sem índice";
        var documento = DocumentoNovo();
        documento.IdIndiceConversao = 2;

        var r = await Incluir(documento);

        Erros(r).Should().Be("sem índice");
        (await _cenario.ReadContext.Documentos.CountAsync()).Should().Be(0);
    }

    // ---- OP-E4-01 — alteração ---------------------------------------------------------------------

    [Fact]
    public async Task OP_E4_01_Alteracao_MantemOQueATelaNaoEdita()
    {
        var gravado = CenarioE4.Documento(50);
        gravado.ValorLiquidado = 100m;
        gravado.IdUsuarioInclusao = 3;
        var parcela = CenarioE4.Parcela(60, 50, 1, 300m, CenarioE4.Emissao.AddDays(30));
        parcela.ValorLiquidado = 100m;
        parcela.NossoNumero = "123";
        gravado.AdicionarParcela(parcela);
        await _cenario.SemearAsync(gravado);

        var editado = await Gravado(50);
        editado.ValorLiquidado = 0m;
        editado.IdUsuarioInclusao = 99;
        editado.Parcelas.Single().ValorLiquidado = 0m;
        editado.Parcelas.Single().NossoNumero = null;
        editado.Historico = "alterado";

        var r = await Alterar(editado);

        r.IsSuccess.Should().BeTrue(Erros(r));
        var depois = await Gravado(50);
        depois.Historico.Should().Be("alterado");
        depois.ValorLiquidado.Should().Be(100m);
        depois.IdUsuarioInclusao.Should().Be(3);
        depois.IdUsuarioAlteracao.Should().Be(Usuario);
        depois.IdSituacao.Should().Be(SituacaoDocumento.LiquidadoParcial);   // CALC-E4-03 com o liquidado gravado
        depois.Parcelas.Single().ValorLiquidado.Should().Be(100m);
        depois.Parcelas.Single().NossoNumero.Should().Be("123");
    }

    [Fact]
    public async Task OP_E4_01_Alteracao_RemoveEAcrescentaParcelas()
    {
        var gravado = CenarioE4.Documento(50);
        gravado.AdicionarParcela(CenarioE4.Parcela(60, 50, 1, 150m, CenarioE4.Emissao.AddDays(30)));
        gravado.AdicionarParcela(CenarioE4.Parcela(61, 50, 2, 150m, CenarioE4.Emissao.AddDays(60)));
        await _cenario.SemearAsync(gravado);

        var editado = await Gravado(50);
        editado.RemoverParcela(editado.Parcelas.Single(p => p.IdDocumentoParcela == 61));
        editado.AdicionarParcela(CenarioE4.Parcela(0, 50, 2, 150m, CenarioE4.Emissao.AddDays(45)));

        var r = await Alterar(editado);

        r.IsSuccess.Should().BeTrue(Erros(r));
        (await Gravado(50)).Parcelas.Select(p => p.IdDocumentoParcela).Should().BeEquivalentTo([60, 1000]);
    }

    [Fact]
    public async Task Gravacao_ValoresNaoInformados_SaoGravadosComoZero()
    {
        // E4-T08b: no legado essas colunas são double (Gentle grava 0, nunca NULL); a trigger da parcela depende disso.
        var r = await Incluir(DocumentoNovo());

        r.IsSuccess.Should().BeTrue(Erros(r));
        var gravado = await Gravado(r.Value!.IdDocumento);
        new[] { gravado.ValorLiquidado, gravado.ValorRevertido, gravado.ValorCancelado, gravado.ValorParcelado, gravado.ValorConvertido }
            .Should().NotContainNulls();
        var parcela = gravado.Parcelas.Single();
        new[] { parcela.ValorLiquidado, parcela.ValorRevertido, parcela.ValorCancelado, parcela.ItemFinanceiro, parcela.ItemFinanceiroConvertido }
            .Should().AllBeEquivalentTo(0m);
    }

    [Fact]
    public async Task OP_E4_01_AlteracaoDeDocumentoInexistente_Recusa()
    {
        var r = await Alterar(DocumentoNovo(id: 77));
        Erros(r).Should().Be(DocumentoPersistencia.MsgNaoEncontrado);
    }

    // ---- Handlers ---------------------------------------------------------------------------------

    [Fact]
    public async Task Handlers_RecusamOperacaoTrocada()
    {
        Erros(await Incluir(DocumentoNovo(id: 5))).Should().Be(GravarDocumentoHandlerBase.MsgDocumentoJaGravado);
        Erros(await Alterar(DocumentoNovo())).Should().Be(DocumentoPersistencia.MsgNaoEncontrado);
    }

    [Fact]
    public async Task OP_E4_18_CondicaoQueAlteraParcelas_NaoGera()
    {
        CondicaoDuasParcelas(alteraParcelas: true);
        var documento = DocumentoNovo();

        var r = await Persistencia().DefinirCondicaoPagamentoAsync(documento, 5, reaplicar: true);

        r.IsSuccess.Should().BeTrue(Erros(r));
        documento.Parcelas.Should().BeEmpty();
    }

    [Fact]
    public async Task OP_E4_18_21_IncluirGerandoParcelas_PelaCondicao()
    {
        CondicaoDuasParcelas();
        var documento = DocumentoNovo();
        documento.LimparParcelas();

        var r = await Incluir(documento, AjusteParcelas.GerarPelaCondicao);

        r.IsSuccess.Should().BeTrue(Erros(r));
        var parcelas = (await Gravado(r.Value!.IdDocumento)).Parcelas.OrderBy(p => p.NumeroParcela).ToList();
        var esperadas = CondicaoPagamentoCalculo.GerarParcela(_cadastro.CondicoesGeracao[5], 300m, CenarioE4.Emissao, _ => false)!;
        parcelas.Select(p => p.NumeroParcela).Should().Equal(1, 2);
        parcelas.Select(p => p.DataVencimento).Should().Equal(esperadas.Select(e => e.Vencimento));
        parcelas.Sum(p => p.Valor).Should().Be(300m);
        // forma da condição; portador padrão a receber = o do ClienteFilial (2), GetPortadorDefault do original (.rar)
        parcelas.Should().OnlyContain(p => p.IdFormaCobrancaParcela == 8 && p.IdPortador == 2);
    }

    [Fact]
    public async Task OP_E4_20_AlterarRecalculandoValores()
    {
        CondicaoDuasParcelas();
        var gravado = CenarioE4.Documento(50);
        gravado.AdicionarParcela(CenarioE4.Parcela(60, 50, 1, 150m, CenarioE4.Emissao.AddDays(30)));
        gravado.AdicionarParcela(CenarioE4.Parcela(61, 50, 2, 150m, CenarioE4.Emissao.AddDays(60)));
        await _cenario.SemearAsync(gravado);

        var editado = await Gravado(50);
        editado.Valor = 400m;

        var r = await Alterar(editado, AjusteParcelas.RecalcularValores);

        r.IsSuccess.Should().BeTrue(Erros(r));
        (await Gravado(50)).Parcelas.Sum(p => p.Valor).Should().Be(400m);
    }

    // ---- DefinirCondicaoPagamento / PermiteAplicarCondicaoPagto -----------------------------------

    [Fact]
    public async Task OP_E1_08_CondicaoIndisponivel_FicaZero()
    {
        _cadastro.Condicoes[9] = new CondicaoPagamentoInfo(9, Disponibilidade.Pagamento);
        var documento = DocumentoNovo();

        var r = await Persistencia().DefinirCondicaoPagamentoAsync(documento, 9);

        r.IsSuccess.Should().BeFalse();
        documento.IdCondicaoPagamento.Should().Be(0);
    }

    [Fact]
    public void PermiteAplicarCondicaoPagto_SemEmissao_LimpaParcelasEZeraCondicao()
    {
        var documento = DocumentoNovo();
        documento.DataEmissao = DateTime.MinValue;

        DocumentoPersistencia.PermiteAplicarCondicaoPagto(documento).Should().BeFalse();
        documento.Parcelas.Should().BeEmpty();
        documento.IdCondicaoPagamento.Should().Be(0);
    }

    [Fact]
    public void PermiteAplicarCondicaoPagto_CondicaoZero_LimpaParcelas()
    {
        var documento = DocumentoNovo();
        documento.IdCondicaoPagamento = 0;

        DocumentoPersistencia.PermiteAplicarCondicaoPagto(documento).Should().BeFalse();
        documento.Parcelas.Should().BeEmpty();
    }

    // ---- OP-E4-28 — uma parcela por comando (trigger TRGFINDOCUMENTOPARCELA) -----------------------

    [Fact]
    public async Task OP_E4_28_GravaUmaParcelaPorComando()
    {
        var contador = new ContadorSaveChanges();
        var banco = Guid.NewGuid().ToString();
        var raiz = new InMemoryDatabaseRoot();
        await using var escrita = new GestaoFinanceiraDbContext(new DbContextOptionsBuilder<GestaoFinanceiraDbContext>()
            .UseInMemoryDatabase(banco, raiz).AddInterceptors(contador).Options);
        await using var leitura = new GestaoFinanceiraReadDbContext(new DbContextOptionsBuilder<GestaoFinanceiraReadDbContext>()
            .UseInMemoryDatabase(banco, raiz).Options);

        var documento = DocumentoNovo();
        documento.IdDocumento = 1;
        foreach (var (p, i) in documento.Parcelas.Select((p, i) => (p, i)))
            (p.IdDocumentoParcela, p.IdDocumento) = (10 + i, 1);
        documento.AdicionarParcela(CenarioE4.Parcela(11, 1, 2, 0m, CenarioE4.Emissao.AddDays(60)));

        await new DocumentoRepository(escrita, leitura).GravarAsync(documento, null);

        contador.Lotes.Should().Equal(1, 1, 1, 0);   // documento, parcela 1, parcela 2, demais filhos (nenhum)
    }

    // ---- Apoio ------------------------------------------------------------------------------------

    /// <param name="alteraParcelas">Condição que deixa o usuário digitar as parcelas: a geração não cria nenhuma.</param>
    private void CondicaoDuasParcelas(bool alteraParcelas = false)
    {
        _cadastro.Condicoes[5] = new CondicaoPagamentoInfo(5, Disponibilidade.Ambas, 8);
        _cadastro.CondicoesParcelamento[5] = new CondicaoParcelamento(5, CondicaoPagtoTipo.Parcelada, alteraParcelas, true, false,
            ParcelamentoArredondamento.Ultima, [new RegraParcelada(1, 0, 50m, 0m), new RegraParcelada(2, 0, 50m, 0m)]);
        _cadastro.CondicoesGeracao[5] = new CondicaoGeracao(5, CondicaoPagtoTipo.Parcelada, VencimentoTipo.Normal, ParcelamentoTipo.DiasEntreParcela,
            DivisaoParcelamentoTipo.Percentual, 30, 2, 0, false, ParcelamentoArredondamento.Ultima, null,
            [new RegraGeracao(30, 50m), new RegraGeracao(60, 50m)], []);
    }

    private Task<Result<Documento>> Incluir(Documento documento, AjusteParcelas ajuste = AjusteParcelas.Nenhum)
        => new IncluirDocumentoHandler(Persistencia(), Repositorio()).ExecutarAsync(new IncluirDocumentoCommand(documento, ajuste));

    private Task<Result<Documento>> Alterar(Documento documento, AjusteParcelas ajuste = AjusteParcelas.Nenhum)
        => new AlterarDocumentoHandler(Persistencia(), Repositorio()).ExecutarAsync(new AlterarDocumentoCommand(documento, ajuste));

    private DocumentoRepository Repositorio() => new(_cenario.Context, _cenario.ReadContext);

    private DocumentoPersistencia Persistencia() => new(
        _cadastro,
        new SemBloqueio(),
        new RateioTributoOk(),
        new ComissaoDocumentoPendente(),
        Repositorio(),
        _parametros.Object,
        _cenario.Contexto.Object,
        _conversor,
        new DocumentoGeracaoParcelasService(_cadastro, new CalendarioFalso(), _parametros.Object, _cenario.Contexto.Object),
        _sequencial,
        _rateio,
        _comissao);

    private async Task<Documento> Gravado(int id)
        => (await Repositorio().ObterCompletoAsync(id, CenarioE4.Filial))!;

    private void Parametro(string nome, string? valor)
        => _parametros.Setup(p => p.GetParametroValorAsync(nome, 1, CenarioE4.Filial, It.IsAny<CancellationToken>())).ReturnsAsync(valor);

    /// <summary>Documento novo a receber, uma parcela de 300 vencendo em 30 dias, sem filial nem origem.</summary>
    private static Documento DocumentoNovo(PagarReceberTipo tipo = PagarReceberTipo.Receber, int id = 0)
    {
        var documento = CenarioE4.Documento(id, pagarReceber: tipo);
        documento.NumeroDocumento = "DOC-0";
        documento.IdFilial = 0;
        documento.IdProcessoOrigem = null;
        documento.ValorParcelado = null;
        documento.AdicionarParcela(CenarioE4.Parcela(0, id, 1, 300m, CenarioE4.Emissao.AddDays(30), filial: 0));
        return documento;
    }

    private static string Erros<T>(Result<T> r) => string.Join(" | ", r.Errors.Select(e => e.Mensagem));

    private sealed class SemBloqueio : IDataBloqueioPorta
    {
        public Task<string?> ValidarAsync(string rotulo, DateTime data, CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
    }

    private sealed class RateioTributoOk : IRateioTributoPorta
    {
        public Task<ValidationResult> ValidarClassesAsync(Documento documento, CancellationToken cancellationToken = default)
            => Task.FromResult(ValidationResult.Ok());
    }

    /// <summary>Quantas entidades cada SaveChanges grava.</summary>
    private sealed class ContadorSaveChanges : SaveChangesInterceptor
    {
        public List<int> Lotes { get; } = [];

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            Lotes.Add(eventData.Context!.ChangeTracker.Entries().Count(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted));
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }
}
