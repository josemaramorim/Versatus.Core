using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Moq;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Handlers.Documentos;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.GestaoFinanceira.Infrastructure;
using Versatus.GestaoFinanceira.Infrastructure.Repositories;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E4;

// Cobre (E4-T07b): OP-E4-02, 10, 13 · OP-E1-02 · VAL-E4-10..12 (ligadas à exclusão), 25, 26 · DÚVIDA-E4-3/11 ·
// cancelamento gravado (decisão do usuário 2026-12-24) · portas pendentes de comissão e rateio.
// InMemory não tem transação: "desfaz tudo" aqui é "recusa antes de gravar"; o rollback real é validado na E4-T08.
public class ExclusaoCancelamentoDocumentoTests : IDisposable
{
    private const int Usuario = 7;
    private const string Prefixo = DocumentoValidador.PrefixoDocumentoFinanceiro;

    private readonly CenarioE4 _cenario = new();
    private readonly CadastroDocumentoFalso _cadastro = new();
    private readonly Mock<IParametroRepository> _parametros = new();
    private readonly SequencialFalso _sequencial = new();
    private PortaGravacaoFalsa _rateio = new();
    private PortaGravacaoFalsa _comissao = new();

    public ExclusaoCancelamentoDocumentoTests()
    {
        _cenario.Contexto.SetupGet(c => c.IdEmpresa).Returns(1);
        _cenario.Contexto.SetupGet(c => c.IdUsuario).Returns(Usuario);
    }

    public void Dispose() => _cenario.Dispose();

    // ---- OP-E4-02 — exclusão ----------------------------------------------------------------------

    [Fact]
    public async Task OP_E4_02_Aberto_SemMovimento_ExcluiODocumentoEOsFilhos()
    {
        await SemearDocumentoCompleto(50);

        var r = await Excluir(50);

        r.IsSuccess.Should().BeTrue(Erros(r));
        (await _cenario.ReadContext.Documentos.AnyAsync(d => d.IdDocumento == 50)).Should().BeFalse();
        (await _cenario.ReadContext.DocumentoParcelas.AnyAsync(p => p.IdDocumento == 50)).Should().BeFalse();
        (await _cenario.ReadContext.DocumentoTributos.AnyAsync(t => t.IdDocumento == 50)).Should().BeFalse();
        (await _cenario.ReadContext.DoctoItensFinanceiros.AnyAsync(i => i.IdDocumento == 50)).Should().BeFalse();
        (await _cenario.ReadContext.DocumentoComissionados.AnyAsync(c => c.IdDocumento == 50)).Should().BeFalse();   // OP-E4-13
    }

    [Fact]
    public async Task OP_E4_02_SoExcluiODocumentoPedido()
    {
        await SemearDocumentoCompleto(50);
        await SemearDocumentoCompleto(51, parcelaInicial: 70);

        (await Excluir(50)).IsSuccess.Should().BeTrue();

        (await Gravado(51)).Parcelas.Should().HaveCount(2);
    }

    [Fact]
    public async Task VAL_E4_11_SituacaoDiferenteDeAberto_RecusaComORotuloSemExcluir()
    {
        await SemearDocumentoCompleto(50, SituacaoDocumento.Liquidado);

        var r = await Excluir(50);

        r.Errors.Single().Mensagem.Should().Be(Prefixo
            + "Este documento não pode ser excluído pelo(s) seguinte(s) motivo(s):\r\n"
            + "Somente é permitido documento 'Aberto' e a situação deste documento está 'Liquidado'.\r\n");
        (await _cenario.ReadContext.Documentos.AnyAsync(d => d.IdDocumento == 50)).Should().BeTrue();
    }

    [Fact]
    public async Task VAL_E4_12_AbertoComMovimento_RecusaSemExcluir()
    {
        await SemearDocumentoCompleto(50);
        await _cenario.SemearAsync(CenarioE4.Movimento(1, 60, ProcessoOrigem.Liquidacao, 1));

        var r = await Excluir(50);

        r.Errors.Single().Mensagem.Should().EndWith(DocumentoValidador.MsgExclusaoMovimento);
        (await _cenario.ReadContext.DocumentoParcelas.CountAsync(p => p.IdDocumento == 50)).Should().Be(2);
    }

    [Fact]
    public async Task VAL_E4_10_OrigemDiferenteDeDocumento_Recusa()
    {
        await SemearDocumentoCompleto(50, origem: ProcessoOrigem.Venda);

        var r = await Excluir(50);

        r.Errors.Single().Mensagem.Should().Be(Prefixo
            + "Este documento não pode ser excluído pelo(s) seguinte(s) motivo(s):\r\n"
            + DocumentoValidador.MsgExclusaoOrigem);
    }

    [Fact]
    public async Task VAL_E4_10_SemValidarProcessoOrigem_Exclui()
    {
        await SemearDocumentoCompleto(50, origem: ProcessoOrigem.Venda);

        var r = await Persistencia().ExcluirAsync(50, validarProcessoOrigem: false);

        r.IsSuccess.Should().BeTrue(Erros(r));
        (await _cenario.ReadContext.Documentos.AnyAsync(d => d.IdDocumento == 50)).Should().BeFalse();
    }

    [Fact]
    public async Task Exclusao_ComCancelamentoGravado_RecusaComMensagem()
    {
        await SemearDocumentoCompleto(50);
        await _cenario.SemearAsync(Cancelamento(1, 50));

        var r = await Excluir(50);

        r.Errors.Single().Mensagem.Should().Be(Prefixo
            + "Este documento não pode ser excluído pelo(s) seguinte(s) motivo(s):\r\n"
            + DocumentoValidador.MsgExclusaoCancelamento);
        (await _cenario.ReadContext.Documentos.AnyAsync(d => d.IdDocumento == 50)).Should().BeTrue();
    }

    [Fact]
    public async Task Exclusao_DocumentoInexistente_Recusa()
        => (await Excluir(404)).Errors.Single().Mensagem.Should().Be(DocumentoPersistencia.MsgNaoEncontrado);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Exclusao_PortaPendenteRecusa_NaoExclui(bool rateio)
    {
        await SemearDocumentoCompleto(50);
        if (rateio)
            _rateio = new PortaGravacaoFalsa("rateio pendente");
        else
            _comissao = new PortaGravacaoFalsa("comissão pendente");

        var r = await Excluir(50);

        r.Errors.Single().Mensagem.Should().Be(rateio ? "rateio pendente" : "comissão pendente");
        (await _cenario.ReadContext.Documentos.AnyAsync(d => d.IdDocumento == 50)).Should().BeTrue();
    }

    [Fact]
    public async Task OP_E4_28_Exclusao_UmaParcelaPorComando()
    {
        var (escrita, leitura, contador) = ContextosContados();
        await using (escrita)
        await using (leitura)
        {
            var documento = CenarioE4.Documento(1);
            documento.AdicionarParcela(CenarioE4.Parcela(10, 1, 1, 150m, CenarioE4.Emissao.AddDays(30)));
            documento.AdicionarParcela(CenarioE4.Parcela(11, 1, 2, 150m, CenarioE4.Emissao.AddDays(60)));
            documento.AdicionarTributo(new DocumentoTributo { IdDocumento = 1, IdFilial = CenarioE4.Filial, IdTributo = 3 });
            await Semear(escrita, contador, documento);

            await new DocumentoRepository(escrita, leitura).ExcluirAsync(documento);

            contador.Lotes.Should().Equal(1, 1, 1, 1);   // parcela 1, parcela 2, demais filhos, documento
        }
    }

    // ---- OP-E4-10 — cancelamento ------------------------------------------------------------------

    [Fact]
    public async Task OP_E4_10_CancelaTodasAsAbertas_DocumentoViraCancelado()
    {
        await SemearDocumentoCompleto(50);

        var r = await Cancelar(50, [60, 61]);

        r.IsSuccess.Should().BeTrue(Erros(r));
        var documento = await Gravado(50);
        documento.Parcelas.Should().OnlyContain(p => p.IdSituacao == SituacaoDocumento.Cancelado && p.ValorCancelado == 150m);
        documento.ValorCancelado.Should().Be(300m);
        documento.IdSituacao.Should().Be(SituacaoDocumento.Cancelado);   // DÚVIDA-E4-11: pendente depois do cancelamento
    }

    [Fact]
    public async Task OP_E4_10_GravaOCancelamentoComOrigemEProcessoDele()
    {
        await SemearDocumentoCompleto(50);

        var r = await Cancelar(50, [60, 61], "Desistência");

        var cancelamento = await _cenario.ReadContext.DoctosCancelados.Include(c => c.Parcelas).SingleAsync();
        cancelamento.IdDoctoCancelado.Should().Be(1000);
        cancelamento.IdFilial.Should().Be(CenarioE4.Filial);
        cancelamento.IdDocumento.Should().Be(50);
        cancelamento.IdUsuario.Should().Be(Usuario);
        cancelamento.Motivo.Should().Be("Desistência");
        cancelamento.DataMovto.Should().Be(CenarioE4.Emissao.AddDays(5));
        cancelamento.DataInclusao.Should().Be(DateTime.Today);
        cancelamento.IdOrigem.Should().Be(1000);                                            // DÚVIDA-E4-3
        cancelamento.IdProcessoOrigem.Should().Be(ProcessoOrigem.CancelamentoDocumentoFinanceiro);
        cancelamento.Parcelas.OrderBy(p => p.IdDocumentoParcela).Select(p => (p.IdDoctoCanceladoParcela, p.IdDocumentoParcela, p.ValorPendente))
            .Should().Equal((1000, 60, 150m), (1001, 61, 150m));
        _sequencial.Pedidos.Should().Equal(DocumentoPersistencia.NomeSequencialCancelamento,
            DocumentoPersistencia.NomeSequencialCancelamentoParcela, DocumentoPersistencia.NomeSequencialCancelamentoParcela);
        r.Value!.IdDoctoCancelado.Should().Be(1000);
    }

    [Fact]
    public async Task OP_E4_10_CancelamentoParcial_DocumentoContinuaAberto()
    {
        await SemearDocumentoCompleto(50);

        (await Cancelar(50, [61])).IsSuccess.Should().BeTrue();

        var documento = await Gravado(50);
        documento.Parcelas.Single(p => p.IdDocumentoParcela == 60).IdSituacao.Should().Be(SituacaoDocumento.Aberto);
        documento.Parcelas.Single(p => p.IdDocumentoParcela == 61).IdSituacao.Should().Be(SituacaoDocumento.Cancelado);
        documento.ValorCancelado.Should().Be(150m);
        documento.IdSituacao.Should().Be(SituacaoDocumento.Aberto);
    }

    [Fact]
    public async Task OP_E4_10_ParcelaComLiquidacao_ViraLiquidadaEODocumentoLiquidado()
    {
        var documento = CenarioE4.Documento(50, situacao: SituacaoDocumento.LiquidadoParcial);
        documento.ValorLiquidado = 200m;
        var paga = CenarioE4.Parcela(60, 50, 1, 150m, CenarioE4.Emissao.AddDays(30), situacao: SituacaoDocumento.Liquidado);
        paga.ValorLiquidado = 150m;
        var parcial = CenarioE4.Parcela(61, 50, 2, 150m, CenarioE4.Emissao.AddDays(60), situacao: SituacaoDocumento.LiquidadoParcial);
        parcial.ValorLiquidado = 50m;
        documento.AdicionarParcela(paga);
        documento.AdicionarParcela(parcial);
        await _cenario.SemearAsync(documento);

        (await Cancelar(50, [61])).IsSuccess.Should().BeTrue();

        var gravado = await Gravado(50);
        var cancelada = gravado.Parcelas.Single(p => p.IdDocumentoParcela == 61);
        cancelada.IdSituacao.Should().Be(SituacaoDocumento.Liquidado);
        cancelada.ValorCancelado.Should().Be(100m);
        gravado.ValorCancelado.Should().Be(100m);
        gravado.IdSituacao.Should().Be(SituacaoDocumento.Liquidado);
        (await _cenario.ReadContext.DoctoCanceladoParcelas.SingleAsync()).ValorPendente.Should().Be(100m);
    }

    [Fact]
    public async Task OP_E4_10_SoGravaValorCanceladoESituacao()
    {
        await SemearDocumentoCompleto(50);

        (await Cancelar(50, [60, 61])).IsSuccess.Should().BeTrue();

        var documento = await Gravado(50);
        documento.NumeroDocumento.Should().Be("DOC-50");
        documento.DataAlteracao.Should().Be(CenarioE4.Emissao);            // DocumentoManutencao não tem auditoria
        documento.IdUsuarioAlteracao.Should().BeNull();
        documento.Parcelas.Should().OnlyContain(p => p.IdPortador == 2 && p.IdFormaCobrancaParcela == 6);
    }

    [Fact]
    public async Task Cancelamento_SemParcelas_Recusa()
    {
        await SemearDocumentoCompleto(50);
        (await Cancelar(50, [])).Errors.Single().Mensagem.Should().Be(DocumentoPersistencia.MsgCancelamentoSemParcelas);
        (await _cenario.ReadContext.DoctosCancelados.AnyAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task Cancelamento_ParcelaDeOutroDocumento_RecusaSemGravar()
    {
        await SemearDocumentoCompleto(50);

        var r = await Cancelar(50, [60, 99]);

        r.Errors.Single().Mensagem.Should().Be(string.Format(DocumentoPersistencia.MsgParcelaNaoEncontrada, 99));
        (await Gravado(50)).Parcelas.Should().OnlyContain(p => p.IdSituacao == SituacaoDocumento.Aberto);
    }

    [Fact]
    public async Task Cancelamento_DocumentoInexistente_Recusa()
        => (await Cancelar(404, [1])).Errors.Single().Mensagem.Should().Be(DocumentoPersistencia.MsgNaoEncontrado);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Cancelamento_PortaPendenteRecusa_NaoGrava(bool rateio)
    {
        await SemearDocumentoCompleto(50);
        if (rateio)
            _rateio = new PortaGravacaoFalsa("rateio pendente");
        else
            _comissao = new PortaGravacaoFalsa("comissão pendente");

        var r = await Cancelar(50, [60]);

        r.Errors.Single().Mensagem.Should().Be(rateio ? "rateio pendente" : "comissão pendente");
        (await Gravado(50)).ValorCancelado.Should().BeNull();
        (await _cenario.ReadContext.DoctosCancelados.AnyAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task OP_E4_28_Cancelamento_UmaParcelaPorComando()
    {
        var (escrita, leitura, contador) = ContextosContados();
        await using (escrita)
        await using (leitura)
        {
            var documento = CenarioE4.Documento(1);
            var p1 = CenarioE4.Parcela(10, 1, 1, 150m, CenarioE4.Emissao.AddDays(30));
            var p2 = CenarioE4.Parcela(11, 1, 2, 150m, CenarioE4.Emissao.AddDays(60));
            documento.AdicionarParcela(p1);
            documento.AdicionarParcela(p2);
            await Semear(escrita, contador, documento);
            var cancelamento = Cancelamento(1, 1);
            cancelamento.AdicionarParcela(new DoctoCanceladoParcela { IdDoctoCanceladoParcela = 1, IdFilial = CenarioE4.Filial, IdDoctoCancelado = 1, IdDocumentoParcela = 10 });
            cancelamento.AdicionarParcela(new DoctoCanceladoParcela { IdDoctoCanceladoParcela = 2, IdFilial = CenarioE4.Filial, IdDoctoCancelado = 1, IdDocumentoParcela = 11 });

            await new DocumentoRepository(escrita, leitura).GravarCancelamentoAsync(documento, [p1, p2], cancelamento);

            contador.Lotes.Should().Equal(1, 1, 1, 3);   // parcela 1, parcela 2, documento, cancelamento + 2 parcelas
        }
    }

    // ---- Portas pendentes (adaptadores) -------------------------------------------------------------

    [Theory]
    [InlineData(PagarReceberTipo.Receber, true, false)]
    [InlineData(PagarReceberTipo.Pagar, true, true)]
    [InlineData(PagarReceberTipo.MovimentoCartao, true, true)]
    [InlineData(PagarReceberTipo.Receber, false, true)]
    public async Task ComissaoPendente_Exclusao_SoRecusaAReceberComComissionado(PagarReceberTipo tipo, bool comissionado, bool passa)
    {
        var documento = ComComissionado(tipo, comissionado);
        var r = await new ComissaoGravacaoPendente().ValidarExclusaoAsync(documento);
        r.IsValid.Should().Be(passa);
        if (!passa)
            r.Errors.Single().Mensagem.Should().Be(ComissaoGravacaoPendente.MensagemExclusao);
    }

    [Theory]
    [InlineData(PagarReceberTipo.Receber, true, false)]
    [InlineData(PagarReceberTipo.MovimentoCartao, true, false)]
    [InlineData(PagarReceberTipo.Pagar, true, true)]
    [InlineData(PagarReceberTipo.Receber, false, true)]
    public async Task ComissaoPendente_Cancelamento_NaoRecusaAPagar(PagarReceberTipo tipo, bool comissionado, bool passa)
    {
        var documento = ComComissionado(tipo, comissionado);
        var r = await new ComissaoGravacaoPendente().ValidarCancelamentoAsync(documento);
        r.IsValid.Should().Be(passa);
        if (!passa)
            r.Errors.Single().Mensagem.Should().Be(ComissaoGravacaoPendente.MensagemCancelamento);
    }

    // ---- VAL-E4-25/26 — mensagens do RemoverDocumento -----------------------------------------------

    [Theory]
    [InlineData(PagarReceberTipo.Pagar, "Dococumento a pagar")]
    [InlineData(PagarReceberTipo.Receber, "Dococumento a receber")]
    [InlineData(PagarReceberTipo.MovimentoCartao, "Dococumento cartão")]
    public void VAL_E4_25_NaoAberto_DevolveAMensagem(PagarReceberTipo tipo, string tipoDoc)
    {
        var documento = CenarioE4.Documento(45, pagarReceber: tipo, situacao: SituacaoDocumento.Liquidado, numero: "123");

        DocumentoValidador.MensagemRemocao(documento, "NF", "Liquidado", possuiMovimento: false, cancelarParcelasMovimento: true)
            .Should().Be($"{tipoDoc}: 'NF-123(45)'  Situação: Liquidado");
    }

    [Fact]
    public void VAL_E4_26_AbertoComMovimentoSemCancelar_DevolveAMensagem()
    {
        var documento = CenarioE4.Documento(45, numero: "123");

        DocumentoValidador.MensagemRemocao(documento, "NF", "Aberto", possuiMovimento: true, cancelarParcelasMovimento: false)
            .Should().Be("O Dococumento a receber: 'NF-123(45)'  Situação: Aberto, possui movimento de parcelas mas não é permitido "
                + "cancelar as parcelas restantes deste documento.");
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void VAL_E4_25_26_AbertoQuePodeSeguir_DevolveVazio(bool possuiMovimento, bool cancelar)
        => DocumentoValidador.MensagemRemocao(CenarioE4.Documento(45), "NF", "Aberto", possuiMovimento, cancelar).Should().BeEmpty();

    [Fact]
    public void ValidarExclusao_MovimentoECancelamento_AcumulaEmLinhas()
    {
        var r = DocumentoValidador.ValidarExclusao(CenarioE4.Documento(1), possuiMovimento: true, "Aberto", possuiCancelamento: true);

        r.Errors.Single().Mensagem.Should().EndWith(DocumentoValidador.MsgExclusaoMovimento + "\r\n" + DocumentoValidador.MsgExclusaoCancelamento);
    }

    // ---- Apoio ------------------------------------------------------------------------------------

    /// <summary>Documento a receber de 300 em aberto: parcelas 60 e 61 (150 cada), um tributo, um item e um comissionado.</summary>
    private async Task SemearDocumentoCompleto(int id, SituacaoDocumento situacao = SituacaoDocumento.Aberto,
        ProcessoOrigem origem = ProcessoOrigem.Documento, int parcelaInicial = 60)
    {
        var documento = CenarioE4.Documento(id, situacao: situacao);
        documento.IdProcessoOrigem = origem;
        documento.AdicionarParcela(CenarioE4.Parcela(parcelaInicial, id, 1, 150m, CenarioE4.Emissao.AddDays(30)));
        documento.AdicionarParcela(CenarioE4.Parcela(parcelaInicial + 1, id, 2, 150m, CenarioE4.Emissao.AddDays(60)));
        documento.AdicionarTributo(new DocumentoTributo { IdDocumento = id, IdFilial = CenarioE4.Filial, IdTributo = 3, BaseCalculo = 300m, Percentual = 1m, Valor = 3m });
        documento.AdicionarItemFinanceiro(new DoctoItemFinanceiro { IdDoctoItemFinanceiro = id, IdFilial = CenarioE4.Filial, IdDocumento = id, IdItemFinanceiro = 7 });
        documento.AdicionarComissionado(new DocumentoComissionado { IdDocumento = id, IdComissionado = 8, IdFilial = CenarioE4.Filial, Percentual = 2m });
        await _cenario.SemearAsync(documento);
    }

    private static DoctoCancelado Cancelamento(int id, int idDocumento) => new()
    {
        IdDoctoCancelado = id,
        IdFilial = CenarioE4.Filial,
        IdDocumento = idDocumento,
        IdUsuario = Usuario,
        Motivo = "Anterior",
        DataMovto = CenarioE4.Emissao,
        DataInclusao = CenarioE4.Emissao,
        HoraInclusao = CenarioE4.Emissao,
        IdOrigem = id,
        IdProcessoOrigem = ProcessoOrigem.CancelamentoDocumentoFinanceiro,
    };

    private static Documento ComComissionado(PagarReceberTipo tipo, bool comissionado)
    {
        var documento = CenarioE4.Documento(1, pagarReceber: tipo);
        if (comissionado)
            documento.AdicionarComissionado(new DocumentoComissionado { IdDocumento = 1, IdComissionado = 8, IdFilial = CenarioE4.Filial, Percentual = 2m });
        return documento;
    }

    private Task<Result<Documento>> Excluir(int id)
        => new ExcluirDocumentoHandler(Persistencia(), Repositorio()).ExecutarAsync(new ExcluirDocumentoCommand(id));

    private Task<Result<DoctoCancelado>> Cancelar(int id, int[] parcelas, string motivo = "Motivo")
        => new CancelarDocumentoHandler(Persistencia(), Repositorio())
            .ExecutarAsync(new CancelarDocumentoCommand(id, parcelas, motivo, CenarioE4.Emissao.AddDays(5)));

    private DocumentoRepository Repositorio() => new(_cenario.Context, _cenario.ReadContext);

    private DocumentoPersistencia Persistencia() => new(
        _cadastro,
        new SemBloqueio(),
        new RateioTributoOk(),
        new ComissaoDocumentoPendente(),
        Repositorio(),
        _parametros.Object,
        _cenario.Contexto.Object,
        new ConversorFalso(),
        new DocumentoGeracaoParcelasService(_cadastro, new CalendarioFalso(), _parametros.Object, _cenario.Contexto.Object),
        _sequencial,
        _rateio,
        _comissao);

    private async Task<Documento> Gravado(int id)
        => (await Repositorio().ObterCompletoAsync(id, CenarioE4.Filial))!;

    private static (GestaoFinanceiraDbContext, GestaoFinanceiraReadDbContext, ContadorSaveChanges) ContextosContados()
    {
        var contador = new ContadorSaveChanges();
        var banco = Guid.NewGuid().ToString();
        var raiz = new InMemoryDatabaseRoot();
        var escrita = new GestaoFinanceiraDbContext(new DbContextOptionsBuilder<GestaoFinanceiraDbContext>()
            .UseInMemoryDatabase(banco, raiz).AddInterceptors(contador).Options);
        var leitura = new GestaoFinanceiraReadDbContext(new DbContextOptionsBuilder<GestaoFinanceiraReadDbContext>()
            .UseInMemoryDatabase(banco, raiz).Options);
        return (escrita, leitura, contador);
    }

    private static async Task Semear(GestaoFinanceiraDbContext escrita, ContadorSaveChanges contador, object entidade)
    {
        escrita.Add(entidade);
        await escrita.SaveChangesAsync();
        escrita.ChangeTracker.Clear();
        contador.Lotes.Clear();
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
