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

// Cobre (E4-T07c): OP-E4-12, 22 · VAL-E4-34/35 (efeito do Assimilar) · travas da tela FDocumentoManutencao como
// validação no servidor · itens financeiros e imagem do boleto na mesma transação · rateio enviado recusado
// (decisões do usuário 2026-12-24).
// InMemory não tem transação: "desfaz tudo" aqui é "recusa antes de gravar"; o rollback real é validado na E4-T08.
public class ManutencaoDocumentoTests : IDisposable
{
    private readonly GestaoFinanceiraDbContext _escrita;
    private readonly GestaoFinanceiraReadDbContext _leitura;
    private readonly RegistroSaveChanges _registro = new();
    private readonly Mock<Versatus.Framework.Context.IContextoExecucao> _contexto = new();
    private readonly CadastroDocumentoFalso _cadastro = new();
    private readonly Mock<IParametroRepository> _parametros = new();
    private readonly SequencialFalso _sequencial = new();
    private readonly ImagemBoletoFalsa _imagem = new();
    private PortaGravacaoFalsa _rateio = new();

    public ManutencaoDocumentoTests()
    {
        var banco = Guid.NewGuid().ToString();
        var raiz = new InMemoryDatabaseRoot();
        _escrita = new GestaoFinanceiraDbContext(new DbContextOptionsBuilder<GestaoFinanceiraDbContext>()
            .UseInMemoryDatabase(banco, raiz).ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .AddInterceptors(_registro).Options);
        _leitura = new GestaoFinanceiraReadDbContext(new DbContextOptionsBuilder<GestaoFinanceiraReadDbContext>()
            .UseInMemoryDatabase(banco, raiz).Options);
        _contexto.SetupGet(c => c.IdFilial).Returns(CenarioE4.Filial);
        _contexto.SetupGet(c => c.IdEmpresa).Returns(1);
        _contexto.SetupGet(c => c.IdUsuario).Returns(7);
    }

    public void Dispose()
    {
        _escrita.Dispose();
        _leitura.Dispose();
    }

    // ---- OP-E4-12 — documento ---------------------------------------------------------------------

    [Fact]
    public async Task OP_E4_12_NumeroCedenteHistorico_GravaSoEssasTresColunas()
    {
        await Semear(Documento(50));

        var r = await Manter(Comando(50, numero: "NF-9", cedente: "CED-1", historico: "Novo histórico"));

        r.IsSuccess.Should().BeTrue(Erros(r));
        var g = _registro.Gravacoes.Should().ContainSingle().Subject;
        g.Entidade.Should().Be("Documento");
        g.Estados.Should().Equal(EntityState.Modified);
        g.Colunas.Should().BeEquivalentTo("NumeroDocumento", "NumeroCedente", "Historico");
        var gravado = await Gravado(50);
        (gravado.NumeroDocumento, gravado.NumeroCedente, gravado.Historico).Should().Be(("NF-9", "CED-1", "Novo histórico"));
        gravado.Valor.Should().Be(300m);
    }

    [Fact]
    public async Task OP_E4_12_SemAlteracao_NaoGravaODocumento()
    {
        await Semear(Documento(50));

        var r = await Manter(Comando(50));

        r.IsSuccess.Should().BeTrue(Erros(r));
        _registro.Gravacoes.Should().BeEmpty();
    }

    [Fact]
    public async Task OP_E4_12_DocumentoInexistente_Recusa()
    {
        var r = await Manter(Comando(50));

        r.Errors.Single().Mensagem.Should().Be(DocumentoPersistencia.MsgNaoEncontrado);
    }

    [Theory]
    [InlineData(SituacaoDocumento.Liquidado)]
    [InlineData(SituacaoDocumento.Cancelado)]
    public async Task Trava_SituacaoDoDocumento_RecusaSemGravar(SituacaoDocumento situacao)
    {
        await Semear(Documento(50, situacao));

        var r = await Manter(Comando(50, historico: "Outro"));

        r.Errors.Single().Mensagem.Should().Be(DocumentoManutencaoService.MsgSituacaoDocumento);
        _registro.Gravacoes.Should().BeEmpty();
    }

    [Fact]
    public async Task Trava_LiquidadoParcial_Aceita()
    {
        await Semear(Documento(50, SituacaoDocumento.LiquidadoParcial));

        (await Manter(Comando(50, historico: "Outro"))).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Trava_NumeroComTipoSequencial_Recusa()
    {
        _cadastro.TiposDocumento[3] = new(3, "Duplicata", true, DisponibilidadeTipoDocumento.Ambos);
        await Semear(Documento(50));

        var r = await Manter(Comando(50, numero: "OUTRO"));

        r.Errors.Single().Mensagem.Should().Be(DocumentoManutencaoService.MsgNumeroSequencial);
    }

    [Fact]
    public async Task Trava_TipoSequencial_SemMudarONumero_GravaOHistorico()
    {
        _cadastro.TiposDocumento[3] = new(3, "Duplicata", true, DisponibilidadeTipoDocumento.Ambos);
        await Semear(Documento(50));

        (await Manter(Comando(50, historico: "Outro"))).IsSuccess.Should().BeTrue();
    }

    // ---- Rateio (porta pendente) ------------------------------------------------------------------

    [Fact]
    public async Task Rateio_Enviado_PortaRecusa_SemGravar()
    {
        _rateio = new PortaGravacaoFalsa("rateio pendente");
        await Semear(Documento(50));

        var r = await Manter(Comando(50, historico: "Outro") with { AlterarRateio = true });

        r.Errors.Single().Mensagem.Should().Be("rateio pendente");
        _registro.Gravacoes.Should().BeEmpty();
    }

    [Fact]
    public async Task Rateio_NaoEnviado_PortaNaoEConsultada()
    {
        _rateio = new PortaGravacaoFalsa("rateio pendente");
        await Semear(Documento(50));

        (await Manter(Comando(50, historico: "Outro"))).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Rateio_AdaptadorPendente_RecusaComMensagem()
    {
        var porta = new RateioDocumentoPendente(_leitura, _contexto.Object);

        var r = await porta.ValidarManutencaoAsync(Documento(50));

        r.Errors.Single().Mensagem.Should().Be(RateioDocumentoPendente.MensagemManutencao);
    }

    // ---- OP-E4-22 — parcela -----------------------------------------------------------------------

    [Fact]
    public async Task OP_E4_22_Assimilar_CopiaOsDadosDeCobranca_EmUmComandoPorParcela()
    {
        await Semear(Documento(50));

        var r = await Manter(Comando(50, parcelas: [Editada(60, portador: 9, formaCobranca: 8, banco: 341), Editada(61, aVista: true)]));

        r.IsSuccess.Should().BeTrue(Erros(r));
        _registro.Gravacoes.Should().HaveCount(2);
        _registro.Gravacoes.Should().AllSatisfy(g =>
        {
            g.Entidade.Should().Be("DocumentoParcela");
            g.Colunas.Should().BeEquivalentTo(ColunasParcela);
        });
        var p = (await Gravado(50)).Parcelas.Single(x => x.IdDocumentoParcela == 60);
        (p.IdPortador, p.IdFormaCobrancaParcela, p.IdBanco, p.NumeroAgencia, p.ContaCorrente, p.Favorecido)
            .Should().Be((9, 8, (int?)341, "1234", "99887", "Favorecido"));
        p.Valor.Should().Be(150m);
        (await Gravado(50)).Parcelas.Single(x => x.IdDocumentoParcela == 61).AVista.Should().BeTrue();
    }

    [Fact]
    public async Task VAL_E4_35_SemRemessa_LimpaNomeDataEHoraDoArquivo()
    {
        await Semear(Documento(50, boleto: true));

        (await Manter(Comando(50, parcelas: [Editada(60, boleto: true, remessa: false)]))).IsSuccess.Should().BeTrue();

        var p = (await Gravado(50)).Parcelas.Single(x => x.IdDocumentoParcela == 60);
        (p.NomeArquivoRemessa, p.DataArquivoRemessa, p.HoraArquivoRemessa).Should().Be(((string?)null, (DateTime?)null, (DateTime?)null));
        p.NossoNumero.Should().Be("123");
    }

    [Fact]
    public async Task VAL_E4_35_ComRemessa_MantemOArquivo()
    {
        await Semear(Documento(50, boleto: true));

        (await Manter(Comando(50, parcelas: [Editada(60, boleto: true, remessa: true)]))).IsSuccess.Should().BeTrue();

        (await Gravado(50)).Parcelas.Single(x => x.IdDocumentoParcela == 60).NomeArquivoRemessa.Should().Be("REM.TXT");
    }

    [Fact]
    public async Task VAL_E4_34_SemBoleto_LimpaOsDadosDoBoleto_EApagaAImagem()
    {
        await Semear(Documento(50, boleto: true));

        (await Manter(Comando(50, parcelas: [Editada(60, boleto: false, remessa: true)]))).IsSuccess.Should().BeTrue();

        var p = (await Gravado(50)).Parcelas.Single(x => x.IdDocumentoParcela == 60);
        p.Boleto.Should().BeFalse();
        (p.IdCaixaBancoParcela, p.NossoNumero, p.NossoNumeroDigito, p.NossoNumeroSequencial, p.CodigoBarras)
            .Should().Be(((int?)null, (string?)null, (string?)null, (decimal?)0m, (string?)null));
        _imagem.Excluidas.Should().Equal((60, CenarioE4.Filial));
    }

    [Fact]
    public async Task VAL_E4_34_ComBoleto_MantemOBoleto_ENaoApagaAImagem()
    {
        await Semear(Documento(50, boleto: true));

        (await Manter(Comando(50, parcelas: [Editada(60, boleto: true, remessa: true)]))).IsSuccess.Should().BeTrue();

        (await Gravado(50)).Parcelas.Single(x => x.IdDocumentoParcela == 60).NossoNumero.Should().Be("123");
        _imagem.Excluidas.Should().BeEmpty();
    }

    [Fact]
    public async Task Trava_BoletoDesmarcado_NaoPodeSerMarcadoDeNovo()
    {
        await Semear(Documento(50));

        var r = await Manter(Comando(50, parcelas: [Editada(60, boleto: true)]));

        r.Errors.Single().Mensagem.Should().Be(
            "NÃO é permitido marcar novamente o boleto, pois as informações referentes ao boleto já foram limpadas.\r\n"
            + "Caso queira restaurar as informações do boleto, cancelar e refazer novamente o processo de manutenção do documento.");
        _registro.Gravacoes.Should().BeEmpty();
    }

    [Fact]
    public async Task Trava_ParcelaLiquidada_Recusa()
    {
        await Semear(Documento(50, situacaoParcela1: SituacaoDocumento.Liquidado));

        var r = await Manter(Comando(50, parcelas: [Editada(60)]));

        r.Errors.Single().Mensagem.Should().Be("A parcela 1 não está 'Aberta' ou 'Liquidada parcial': não é permitida a manutenção.");
    }

    [Fact]
    public async Task Trava_ParcelaLiquidadaParcial_Aceita()
    {
        await Semear(Documento(50, situacaoParcela1: SituacaoDocumento.LiquidadoParcial));

        (await Manter(Comando(50, parcelas: [Editada(60)]))).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Parcela_DeOutroDocumento_Recusa()
    {
        await Semear(Documento(50));

        var r = await Manter(Comando(50, parcelas: [Editada(99)]));

        r.Errors.Single().Mensagem.Should().Be("A parcela 99 não pertence a este documento.");
    }

    // ---- Itens financeiros (PersistirDocumentoItemFinanceiro) -------------------------------------

    [Fact]
    public async Task Itens_IncluiAlteraEExclui_ConformeAListaFinal()
    {
        await Semear(Documento(50, itens: [Item(500, 7, 1m), Item(501, 8, 2m)]));

        var r = await Manter(Comando(50, itens: [Item(500, 7, 5m), Item(0, 9, 3m)]));

        r.IsSuccess.Should().BeTrue(Erros(r));
        var itens = (await Gravado(50)).ItensFinanceiros.OrderBy(i => i.IdDoctoItemFinanceiro).ToList();
        itens.Select(i => (i.IdDoctoItemFinanceiro, i.IdItemFinanceiro, i.Valor, i.IdDocumento))
            .Should().Equal((500, 7, 5m, 50), (1000, 9, 3m, 50));
        _sequencial.Pedidos.Should().Equal(DocumentoPersistencia.NomeSequencialItemFinanceiro);
        _registro.Gravacoes.Should().ContainSingle().Which.Estados.Should()
            .BeEquivalentTo([EntityState.Modified, EntityState.Added, EntityState.Deleted]);
    }

    [Fact]
    public async Task Itens_NaoEnviados_NaoMexeNaLista()
    {
        await Semear(Documento(50, itens: [Item(500, 7, 1m)]));

        (await Manter(Comando(50, historico: "Outro"))).IsSuccess.Should().BeTrue();

        (await Gravado(50)).ItensFinanceiros.Should().ContainSingle(i => i.IdDoctoItemFinanceiro == 500);
    }

    [Fact]
    public async Task Itens_ListaVazia_ExcluiTodos()
    {
        await Semear(Documento(50, itens: [Item(500, 7, 1m)]));

        (await Manter(Comando(50, itens: []))).IsSuccess.Should().BeTrue();

        (await Gravado(50)).ItensFinanceiros.Should().BeEmpty();
    }

    [Fact]
    public async Task VAL_E4_19_ItemRepetido_RecusaSemGravar()
    {
        await Semear(Documento(50));

        var r = await Manter(Comando(50, historico: "Outro", itens: [Item(0, 7, 1m), Item(0, 7, 2m)]));

        r.Errors.Single().Mensagem.Should().Be(DocumentoValidador.MsgItemFinanceiroJaInformado);
        _registro.Gravacoes.Should().BeEmpty();
    }

    [Fact]
    public async Task VAL_E4_14_ItemQueNaoAceitaAOperacao_Recusa()
    {
        _cadastro.OperacoesDoItem[7] = [11];
        await Semear(Documento(50));

        var r = await Manter(Comando(50, itens: [Item(0, 7, 1m)]));

        r.Errors.Single().Mensagem.Should().Be("O Item Financeiro 7 não é válido para a Operação 4");
    }

    [Fact]
    public async Task Itens_IdQueNaoEDoDocumento_Recusa()
    {
        await Semear(Documento(50));

        var r = await Manter(Comando(50, itens: [Item(777, 7, 1m)]));

        r.Errors.Single().Mensagem.Should().Be("O item financeiro 777 não pertence a este documento.");
    }

    // ---- Ordem da transação -----------------------------------------------------------------------

    [Fact]
    public async Task Ordem_DocumentoParcelasEItens_ComoATela()
    {
        await Semear(Documento(50, itens: [Item(500, 7, 1m)]));

        var r = await Manter(Comando(50, historico: "Outro", parcelas: [Editada(60), Editada(61)], itens: [Item(500, 7, 2m)]));

        r.IsSuccess.Should().BeTrue(Erros(r));
        _registro.Gravacoes.Select(g => g.Entidade).Should()
            .Equal("Documento", "DocumentoParcela", "DocumentoParcela", "DoctoItemFinanceiro");
    }

    [Fact]
    public async Task Falha_NumaParcela_NaoGravaODocumentoNemAsOutras()
    {
        await Semear(Documento(50));

        var r = await Manter(Comando(50, historico: "Outro", parcelas: [Editada(60, portador: 9), Editada(99)]));

        r.IsSuccess.Should().BeFalse();
        _registro.Gravacoes.Should().BeEmpty();
        var gravado = await Gravado(50);
        gravado.Historico.Should().NotBe("Outro");
        gravado.Parcelas.Single(p => p.IdDocumentoParcela == 60).IdPortador.Should().Be(2);
    }

    // ---- Apoio ------------------------------------------------------------------------------------

    private static readonly string[] ColunasParcela =
    [
        "Boleto", "Remessa", "IdPortador", "IdFormaCobrancaParcela", "IdBanco", "NumeroAgencia", "DigitoAgencia", "ContaCorrente",
        "DigitoConta", "Favorecido", "TipoConta", "CpfCnpjFavorecido", "Complemento", "AVista", "NomeArquivoRemessa",
        "DataArquivoRemessa", "HoraArquivoRemessa", "IdCaixaBancoParcela", "NossoNumero", "NossoNumeroDigito",
        "NossoNumeroSequencial", "CodigoBarras",
    ];

    private static Documento Documento(int id, SituacaoDocumento situacao = SituacaoDocumento.Aberto, bool boleto = false,
        SituacaoDocumento situacaoParcela1 = SituacaoDocumento.Aberto, DoctoItemFinanceiro[]? itens = null)
    {
        var documento = CenarioE4.Documento(id, situacao: situacao);
        documento.NumeroCedente = "CED-0";
        documento.Historico = "Histórico";
        var p1 = CenarioE4.Parcela(60, id, 1, 150m, CenarioE4.Emissao.AddDays(30), boleto: boleto, situacao: situacaoParcela1);
        var p2 = CenarioE4.Parcela(61, id, 2, 150m, CenarioE4.Emissao.AddDays(60), boleto: boleto);
        foreach (var p in new[] { p1, p2 })
        {
            if (!boleto)
                continue;
            p.Remessa = true;
            p.NomeArquivoRemessa = "REM.TXT";
            p.DataArquivoRemessa = CenarioE4.Emissao;
            p.HoraArquivoRemessa = CenarioE4.Emissao;
            p.NossoNumero = "123";
            p.NossoNumeroDigito = "4";
            p.NossoNumeroSequencial = 123m;
            p.CodigoBarras = "34191...";
        }
        documento.AdicionarParcela(p1);
        documento.AdicionarParcela(p2);
        foreach (var item in itens ?? [])
        {
            item.IdDocumento = id;
            documento.AdicionarItemFinanceiro(item);
        }
        return documento;
    }

    private static DoctoItemFinanceiro Item(int id, int idItem, decimal valor) => new()
    {
        IdDoctoItemFinanceiro = id,
        IdFilial = CenarioE4.Filial,
        IdItemFinanceiro = idItem,
        Valor = valor,
    };

    private static ManutencaoDocumento Comando(int id, string numero = "DOC-50", string cedente = "CED-0", string historico = "Histórico",
        ParcelaManutencao[]? parcelas = null, DoctoItemFinanceiro[]? itens = null)
        => new(id, numero, cedente, historico, parcelas, itens);

    private static ParcelaManutencao Editada(int id, bool boleto = false, bool remessa = false, int portador = 2, int formaCobranca = 6,
        int? banco = null, bool? aVista = null)
        => new(id, boleto, remessa, portador, formaCobranca, banco, "1234", "5", "99887", "6", "Favorecido", "CC", "12345678901",
            "Compl", aVista);

    private async Task Semear(Documento documento)
    {
        _escrita.Add(documento);
        await _escrita.SaveChangesAsync();
        _escrita.ChangeTracker.Clear();
        _registro.Gravacoes.Clear();
    }

    private Task<Result<Documento>> Manter(ManutencaoDocumento comando)
        => new ManutencaoDocumentoHandler(Servico(), Repositorio()).ExecutarAsync(comando);

    private DocumentoRepository Repositorio() => new(_escrita, _leitura);

    private DocumentoManutencaoService Servico() => new(Repositorio(), _cadastro, Persistencia(), _rateio, _imagem, _sequencial,
        _contexto.Object);

    private DocumentoPersistencia Persistencia() => new(
        _cadastro,
        new SemBloqueio(),
        new RateioTributoOk(),
        new ComissaoDocumentoPendente(),
        Repositorio(),
        _parametros.Object,
        _contexto.Object,
        new ConversorFalso(),
        new DocumentoGeracaoParcelasService(_cadastro, new CalendarioFalso(), _parametros.Object, _contexto.Object),
        _sequencial,
        _rateio,
        new PortaGravacaoFalsa());

    private async Task<Documento> Gravado(int id)
        => (await Repositorio().ObterCompletoAsync(id, CenarioE4.Filial))!;

    private static string Erros<T>(Result<T> r) => string.Join(" | ", r.Errors.Select(e => e.Mensagem));

    private sealed class ImagemBoletoFalsa : IImagemBoletoParcelaPorta
    {
        public List<(int, int)> Excluidas { get; } = [];

        public Task ExcluirAsync(int idDocumentoParcela, int idFilial, CancellationToken cancellationToken = default)
        {
            Excluidas.Add((idDocumentoParcela, idFilial));
            return Task.CompletedTask;
        }
    }

    private sealed class SemBloqueio : IDataBloqueioPorta
    {
        public Task<string?> ValidarAsync(string rotulo, DateTime data, CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
    }

    private sealed class RateioTributoOk : IRateioTributoPorta
    {
        public Task<ValidationResult> ValidarClassesAsync(Documento documento, CancellationToken cancellationToken = default)
            => Task.FromResult(ValidationResult.Ok());
    }

    /// <summary>Cada SaveChanges: o tipo da entidade, os estados e as colunas marcadas como alteradas.</summary>
    private sealed class RegistroSaveChanges : SaveChangesInterceptor
    {
        public List<GravacaoRegistrada> Gravacoes { get; } = [];

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            var entradas = eventData.Context!.ChangeTracker.Entries()
                .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToList();
            if (entradas.Count > 0)
                Gravacoes.Add(new GravacaoRegistrada(
                    entradas[0].Metadata.ClrType.Name,
                    [.. entradas.Select(e => e.State)],
                    [.. entradas.Where(e => e.State == EntityState.Modified).SelectMany(e => e.Properties).Where(p => p.IsModified)
                        .Select(p => p.Metadata.Name).Distinct()]));
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private sealed record GravacaoRegistrada(string Entidade, IReadOnlyCollection<EntityState> Estados, IReadOnlyCollection<string> Colunas);
}
