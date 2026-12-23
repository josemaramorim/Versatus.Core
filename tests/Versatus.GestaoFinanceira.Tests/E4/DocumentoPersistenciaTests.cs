using FluentAssertions;
using Moq;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.GestaoFinanceira.Infrastructure.Repositories;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E4;

// Cobre (E4-T05b): VAL-E1-01..07 · VAL-E4-01, 02, 04..09, 13, 14, 16, 24, 28, 29, 32, 33, 36 · OP-E4-08.
public class DocumentoPersistenciaTests : IDisposable
{
    private const string Prefixo = "Erro ao gerar documento financeiro:\r\n";

    private readonly CenarioE4 _cenario = new();
    private readonly CadastroFalso _cadastro = new();
    private readonly Mock<IParametroRepository> _parametros = new();
    private readonly Func<string, DateTime, string?> _semBloqueio = (_, _) => null;
    private Func<string, DateTime, string?> _bloqueio;
    private IRateioTributoPorta? _rateio;
    private IComissaoDocumentoPorta? _comissao;

    public DocumentoPersistenciaTests()
    {
        _bloqueio = _semBloqueio;
        _cenario.Contexto.SetupGet(c => c.IdEmpresa).Returns(1);
        Parametro("VerificarDocumentoExiste", "True");
        Parametro("PortadorPadrao", "1");
    }

    public void Dispose() => _cenario.Dispose();

    // ---- VAL-E1-01..07 ----------------------------------------------------------------------------

    [Fact]
    public async Task VAL_E1_01_OperacaoDeOutroTipo_Recusa()
    {
        _cadastro.Operacoes[4] = new OperacaoDocumentoInfo(4, (int)OperacaoTipo.Pagar, "Op pagar");

        var r = await Persistencia().ValidarAsync(DocumentoValido());

        Erro(r).Should().Be(Prefixo + "A operação '4' informada não é válida para este documento.");
    }

    [Fact]
    public async Task VAL_E1_01_OperacaoDoTipoDoDocumento_Passa()
    {
        _cadastro.Operacoes[4] = new OperacaoDocumentoInfo(4, (int)OperacaoTipo.MovimentoCartao, "Cartão");
        var documento = DocumentoValido(PagarReceberTipo.MovimentoCartao);

        (await Persistencia().ValidarAsync(documento)).Errors.Should().NotContain(e => e.Campo == "IdOperacao");
    }

    [Fact]
    public async Task VAL_E1_02_EntidadeInexistente_Recusa()
    {
        _cadastro.Entidades.Remove(99);

        Erro(await Persistencia().ValidarAsync(DocumentoValido())).Should().Be(Prefixo + "Entidade informada não existe na API principal.");
    }

    [Fact]
    public async Task VAL_E1_03_PagarSemFornecedor_Recusa()
    {
        _cadastro.Operacoes[4] = new OperacaoDocumentoInfo(4, (int)OperacaoTipo.Pagar, "Op pagar");
        _cadastro.Entidades[99] = new EntidadePapeis(Cliente: true, Fornecedor: false, InstituicaoFinanceira: false);

        Erro(await Persistencia().ValidarAsync(DocumentoValido(PagarReceberTipo.Pagar)))
            .Should().Be(Prefixo + "Para documento do tipo 'Pagar', a entidade deve ser do tipo 'Fornecedor'.");
    }

    [Fact]
    public async Task VAL_E1_04_ReceberSemCliente_Recusa()
    {
        _cadastro.Entidades[99] = new EntidadePapeis(Cliente: false, Fornecedor: true, InstituicaoFinanceira: false);

        Erro(await Persistencia().ValidarAsync(DocumentoValido()))
            .Should().Be(Prefixo + "Para documento do tipo 'Receber', a entidade deve ser do tipo 'Cliente'.");
    }

    [Fact]
    public async Task VAL_E1_05_CartaoSemInstituicaoFinanceira_Recusa()
    {
        _cadastro.Operacoes[4] = new OperacaoDocumentoInfo(4, (int)OperacaoTipo.MovimentoCartao, "Cartão");
        _cadastro.Entidades[99] = new EntidadePapeis(Cliente: true, Fornecedor: false, InstituicaoFinanceira: false);

        Erro(await Persistencia().ValidarAsync(DocumentoValido(PagarReceberTipo.MovimentoCartao)))
            .Should().Be(Prefixo + "Para documento do tipo 'Movimento cartão', a entidade deve ser do tipo 'Instituição financeira'.");
    }

    [Fact]
    public async Task VAL_E1_06_NumeroJaCadastrado_Recusa()
    {
        var existente = CenarioE4.Documento(500, numero: "NF-1");
        await _cenario.SemearAsync(existente);
        var documento = DocumentoValido();
        documento.NumeroDocumento = "NF-1";

        Erro(await Persistencia().ValidarAsync(documento))
            .Should().Be(Prefixo + "O número do documento informado '(NF-1)' já está cadastrado. Verifique.");
    }

    [Fact]
    public async Task VAL_E1_06_NumeroDeDocumentoCanceladoOuParametroDesligado_Passa()
    {
        await _cenario.SemearAsync(CenarioE4.Documento(500, numero: "NF-1", situacao: SituacaoDocumento.Cancelado),
            CenarioE4.Documento(501, numero: "NF-2"));
        var cancelado = DocumentoValido();
        cancelado.NumeroDocumento = "NF-1";
        (await Persistencia().ValidarAsync(cancelado)).IsValid.Should().BeTrue();

        Parametro("VerificarDocumentoExiste", "False");
        var outro = DocumentoValido();
        outro.NumeroDocumento = "NF-2";
        (await Persistencia().ValidarAsync(outro)).IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task VAL_E1_07_TipoDocumentoIndisponivel_Recusa()
    {
        _cadastro.TiposDocumento[3] = new TipoDocumentoInfo(3, "Duplicata", false, DisponibilidadeTipoDocumento.Pagar);

        Erro(await Persistencia().ValidarAsync(DocumentoValido()))
            .Should().Be(Prefixo + "O tipo de documento '3 - 'Duplicata' NÃO está disponível para (Receber)");
    }

    [Theory]
    [InlineData(DisponibilidadeTipoDocumento.Ambos, PagarReceberTipo.Pagar, true)]
    [InlineData(DisponibilidadeTipoDocumento.Pagar, PagarReceberTipo.Pagar, true)]
    [InlineData(DisponibilidadeTipoDocumento.Receber, PagarReceberTipo.Pagar, false)]
    [InlineData(DisponibilidadeTipoDocumento.MovimentoCartao, PagarReceberTipo.MovimentoCartao, true)]
    [InlineData(DisponibilidadeTipoDocumento.Receber, PagarReceberTipo.MovimentoCartao, false)]
    [InlineData(DisponibilidadeTipoDocumento.Receber, PagarReceberTipo.Receber, true)]
    [InlineData(DisponibilidadeTipoDocumento.MovimentoCartao, PagarReceberTipo.Receber, false)]
    public void VAL_E1_07_DisponibilidadeDoTipo(DisponibilidadeTipoDocumento disponibilidade, PagarReceberTipo tipo, bool esperado)
        => DocumentoPersistencia.TipoDocumentoDisponivel(disponibilidade, tipo).Should().Be(esperado);

    // ---- VAL-E4 (documento) ---------------------------------------------------------------------

    [Fact]
    public async Task VAL_E4_01_EmissaoBloqueada_Recusa()
    {
        _bloqueio = (rotulo, _) => rotulo == "emissão" ? "A data emissão informada bloqueada." : null;

        Erro(await Persistencia().ValidarAsync(DocumentoValido())).Should().Be(Prefixo + "A data emissão informada bloqueada.");
    }

    [Fact]
    public async Task VAL_E4_02_TipoNaoSequencialSemNumero_Recusa_SequencialPassa()
    {
        var documento = DocumentoValido();
        documento.NumeroDocumento = string.Empty;
        Erro(await Persistencia().ValidarAsync(documento)).Should().Be("O campo 'Número do documento' é obrigatório.");

        _cadastro.TiposDocumento[3] = _cadastro.TiposDocumento[3] with { Sequencial = true };
        (await Persistencia().ValidarAsync(documento)).IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task VAL_E4_04_a_07_CartaoIncompleto_AcumulaMensagens()
    {
        _cadastro.Operacoes[4] = new OperacaoDocumentoInfo(4, (int)OperacaoTipo.MovimentoCartao, "Cartão");
        var documento = DocumentoValido(PagarReceberTipo.MovimentoCartao);
        documento.Cartao = new DocumentoCartao { IdBandeiraCartao = 0, NumeroAutorizacao = "   ", TipoCartao = 0 };

        var r = await Persistencia().ValidarCartaoAsync(Com(documento, new EntidadePapeis(false, false, false)));

        Erro(r).Should().Be(Prefixo + "Para o movimento de cartão verificar o(s) seguinte(s) erro(s):\r\n"
            + "A entidade deve ser do tipo 'Instituição financeira'.\r\n"
            + "Deve ser informado a bandeira do cartão.\r\n"
            + "Deve ser informado o número de autorização do cartão.\r\n"
            + "Deve ser informado o tipo do cartão.\r\n");
        documento.Cartao.NumeroAutorizacao.Should().BeEmpty(); // "   " não é vazio: o legado apara e grava ""
    }

    [Fact]
    public async Task VAL_E4_06_NumeroAutorizacao_EhAparado()
    {
        var documento = CartaoValido();
        documento.Cartao!.NumeroAutorizacao = "  123  ";

        (await Persistencia().ValidarCartaoAsync(documento)).IsValid.Should().BeTrue();
        documento.Cartao.NumeroAutorizacao.Should().Be("123");
    }

    [Fact]
    public async Task VAL_E4_08_TaxaSemItem_TresMensagens()
    {
        var documento = CartaoValido();
        documento.Cartao!.Taxa = 2.5m;
        var esperado = Prefixo + "Para o movimento de cartão verificar o(s) seguinte(s) erro(s):\r\n";

        Erro(await Persistencia().ValidarCartaoAsync(documento))
            .Should().Be(esperado + "Deve ser informado item financeiro para a taxa do cartão na operação '4 - Cartão'.\r\n");

        _cadastro.ItensTaxaCartao[4] = Item(7, "Taxa", CalculoItemFinanceiro.Subtrair);
        Erro(await Persistencia().ValidarCartaoAsync(documento))
            .Should().Be(esperado + "O item financeiro para a taxa do cartão na operação '4 - Cartão', deve estar com cálculo (%-).\r\n");

        _cadastro.ItensTaxaCartao[4] = Item(7, "Taxa", CalculoItemFinanceiro.PercentualSubtrair);
        Erro(await Persistencia().ValidarCartaoAsync(documento))
            .Should().Be(esperado + "NÃO foi possível carregar o item financeiro '7 - Taxa' informado para a taxa do cartão na operação\r\n"
                + " (4 - Cartão). Verificar o cadastro do item financeiro.\r\n");
    }

    [Fact]
    public async Task VAL_E4_09_ItemSemTaxa_Recusa()
    {
        var documento = CartaoValido();
        documento.AdicionarItemFinanceiro(new DoctoItemFinanceiro { IdItemFinanceiro = 7 });

        Erro(await Persistencia().ValidarCartaoAsync(documento)).Should().Be(Prefixo
            + "Para o movimento de cartão verificar o(s) seguinte(s) erro(s):\r\n"
            + "O item financeiro e a taxa estão INCOMPATÍVEIS. Deve ser preenchido os 2 campos OU limpar ambos.");
    }

    [Fact]
    public async Task VAL_E4_04_a_09_ForaDoMovimentoDeCartao_NaoValida()
        => (await Persistencia().ValidarCartaoAsync(DocumentoValido())).IsValid.Should().BeTrue();

    [Fact]
    public async Task VAL_E4_13_16_UsaClasseComTributos_RecusaPendente()
    {
        Parametro("UsaClasse", "True");
        var documento = DocumentoValido();
        documento.AdicionarTributo(new DocumentoTributo { IdTributo = 1, IdClasse = 3 });
        _rateio = new RateioTributoPendente(_parametros.Object, _cenario.Contexto.Object);

        Erro(await Persistencia().ValidarAsync(documento)).Should().Be(RateioTributoPendente.Mensagem);
    }

    [Fact]
    public async Task VAL_E4_13_16_SemUsaClasseOuSemTributos_Passa()
    {
        var porta = new RateioTributoPendente(_parametros.Object, _cenario.Contexto.Object);
        var documento = DocumentoValido();
        Parametro("UsaClasse", "True");
        (await porta.ValidarClassesAsync(documento)).IsValid.Should().BeTrue();

        documento.AdicionarTributo(new DocumentoTributo { IdTributo = 1 });
        Parametro("UsaClasse", "False");
        (await porta.ValidarClassesAsync(documento)).IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task VAL_E4_14_ItemQueNaoAceitaAOperacao_Recusa()
    {
        var documento = DocumentoValido();
        documento.AdicionarItemFinanceiro(new DoctoItemFinanceiro { IdItemFinanceiro = 7 });
        documento.AdicionarItemFinanceiro(new DoctoItemFinanceiro { IdItemFinanceiro = 8 });
        _cadastro.OperacoesDoItem[7] = [];
        _cadastro.OperacoesDoItem[8] = [40, 41];

        Erro(await Persistencia().ValidarAsync(documento)).Should().Be("O Item Financeiro 8 não é válido para a Operação 4");

        _cadastro.OperacoesDoItem[8] = [4];
        (await Persistencia().ValidarAsync(documento)).IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task VAL_E4_24_PercentualDeComissionadoGravado_RecusaPendente()
    {
        var porta = new ComissaoDocumentoPendente();
        _comissao = porta;
        var gravado = CenarioE4.Documento(10);
        var comissionado = new DocumentoComissionado { IdComissionado = 5, IdDocumento = 10 };

        Erro(await Persistencia().ValidarAlteracaoPercentualComissionadoAsync(gravado, comissionado))
            .Should().Be(ComissaoDocumentoPendente.Mensagem);

        (await porta.ValidarAlteracaoPercentualAsync(DocumentoValido(), comissionado)).IsValid.Should().BeTrue();
    }

    // ---- VAL-E4 (parcelas / condição) -----------------------------------------------------------

    [Fact]
    public async Task VAL_E4_28_29_DataDeBloqueioDasParcelas_ViaPorta()
    {
        _bloqueio = (rotulo, _) => rotulo == "emissão" ? null : $"bloqueio {rotulo}";
        var documento = DocumentoValido();
        documento.Parcelas[0].DataCobranca = CenarioE4.Emissao.AddDays(40);

        Erro(await Persistencia().ValidarAsync(documento)).Should().Be(Prefixo
            + "Para a(s) parcela(s) abaixo, verificar o(s) seguinte(s) erro(s):\r\n\r\n"
            + "Parc.: 1   Erro data vencimento: bloqueio vencimento\r\n"
            + "Parc.: 1   Erro data cobrança: bloqueio cobrança\r\n");
    }

    [Fact]
    public async Task VAL_E4_32_ReceberSemClienteFilial_Recusa()
    {
        _cadastro.Clientes[99] = new ClienteFinanceiroInfo(false, PossuiClienteFilial: false, IdPortador: null);
        var documento = DocumentoValido();
        documento.Parcelas[0].IdPortador = 0;

        Erro(await Persistencia().ValidarAsync(documento))
            .Should().Be(Prefixo + "Não foi encontrado um objeto 'ClienteFilial' para a entidade 99.");
    }

    [Fact]
    public async Task VAL_E4_33_PortadorVazio_RecebeDoClienteOuDoParametro_ZeroRecusa()
    {
        var persistencia = Persistencia();
        var receber = DocumentoValido();
        var parcela = receber.Parcelas[0];

        parcela.IdPortador = 0;
        _cadastro.Clientes[99] = new ClienteFinanceiroInfo(false, true, IdPortador: 6);
        (await persistencia.ResolverPortadorAsync(receber, parcela)).IsValid.Should().BeTrue();
        parcela.IdPortador.Should().Be(6);

        parcela.IdPortador = 0;
        _cadastro.Clientes[99] = new ClienteFinanceiroInfo(false, true, IdPortador: null);
        (await persistencia.ResolverPortadorAsync(receber, parcela)).IsValid.Should().BeTrue();
        parcela.IdPortador.Should().Be(1);

        parcela.IdPortador = 0;
        Parametro("PortadorPadrao", "0");
        Erro(await persistencia.ResolverPortadorAsync(receber, parcela))
            .Should().Be("O portador não foi informado e não há um portador padrão configurado nos parâmetros.");
    }

    [Fact]
    public async Task VAL_E4_36_CondicaoIndisponivelParaOTipo_Recusa()
    {
        _cadastro.Condicoes[5] = new CondicaoPagamentoInfo(5, Disponibilidade.Pagamento);
        Erro(await Persistencia().ValidarAsync(DocumentoValido()))
            .Should().Be("Condição de pagamento não está disponível para 'Pagamento'.");

        _cadastro.Operacoes[4] = new OperacaoDocumentoInfo(4, (int)OperacaoTipo.Pagar, "Op pagar");
        _cadastro.Entidades[99] = new EntidadePapeis(false, true, false);
        _cadastro.Condicoes[5] = new CondicaoPagamentoInfo(5, Disponibilidade.Recebimento);
        Erro(await Persistencia().ValidarAsync(DocumentoValido(PagarReceberTipo.Pagar)))
            .Should().Be("Condição de pagamento não está disponível para 'Recebimento'.");

        _cadastro.Condicoes[5] = new CondicaoPagamentoInfo(5, Disponibilidade.Ambas);
        (await Persistencia().ValidarAsync(DocumentoValido(PagarReceberTipo.Pagar))).IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task DocumentoValido_PassaEmTodasAsEtapas()
        => (await Persistencia().ValidarAsync(DocumentoValido())).IsValid.Should().BeTrue();

    // ---- OP-E4-08 -------------------------------------------------------------------------------

    [Fact]
    public async Task OP_E4_08_ClienteComItemPadrao_CarregaItensQueAceitamAOperacao()
    {
        _cadastro.Clientes[99] = new ClienteFinanceiroInfo(ItemFinanceiroPadrao: true, true, 2);
        _cadastro.ItensPadrao.Add(Item(7, "Juros", CalculoItemFinanceiro.Somar) with { Dias = 3, Valor = 1.5m, AplicarComissao = true });
        _cadastro.ItensPadrao.Add(Item(8, "Multa", CalculoItemFinanceiro.Somar));
        _cadastro.OperacoesDoItem[8] = [40];
        var documento = DocumentoValido();

        await Persistencia().CarregarItensFinanceirosPadraoAsync(documento);

        documento.ItensFinanceiros.Should().ContainSingle();
        var item = documento.ItensFinanceiros[0];
        item.IdItemFinanceiro.Should().Be(7);
        item.Dias.Should().Be(3);
        item.Valor.Should().Be(1.5m);
        item.AplicarComissao.Should().BeTrue();
    }

    [Fact]
    public async Task OP_E4_08_SemPermissao_LimpaOsItens_ComItensJaInformados_NaoMexe()
    {
        var persistencia = Persistencia();
        _cadastro.ItensPadrao.Add(Item(7, "Juros", CalculoItemFinanceiro.Somar));
        var documento = DocumentoValido();
        documento.AdicionarItemFinanceiro(new DoctoItemFinanceiro { IdItemFinanceiro = 9 });

        await persistencia.CarregarItensFinanceirosPadraoAsync(documento);
        documento.ItensFinanceiros.Should().BeEmpty();

        _cadastro.Clientes[99] = new ClienteFinanceiroInfo(true, true, 2);
        documento.AdicionarItemFinanceiro(new DoctoItemFinanceiro { IdItemFinanceiro = 9 });
        await persistencia.CarregarItensFinanceirosPadraoAsync(documento);
        documento.ItensFinanceiros.Should().ContainSingle().Which.IdItemFinanceiro.Should().Be(9);
    }

    [Fact]
    public async Task OP_E4_08_PermiteItemPadrao_SoAReceberComEntidade()
    {
        var persistencia = Persistencia();
        _cadastro.Clientes[99] = new ClienteFinanceiroInfo(true, true, 2);

        (await persistencia.PermiteItemFinanceiroPadraoAsync(DocumentoValido())).Should().BeTrue();
        (await persistencia.PermiteItemFinanceiroPadraoAsync(DocumentoValido(PagarReceberTipo.Pagar))).Should().BeFalse();
        var semEntidade = DocumentoValido();
        semEntidade.IdEntidade = 0;
        (await persistencia.PermiteItemFinanceiroPadraoAsync(semEntidade)).Should().BeFalse();
    }

    [Fact]
    public async Task Pendentes_PersistirEExcluir_RecusamComMensagem()
    {
        var persistencia = Persistencia();
        (await persistencia.PersistirAsync(DocumentoValido(), default)).Errors.Single().Mensagem.Should().Be(DocumentoPersistencia.MsgPendenteE4T07);
        (await persistencia.ExcluirAsync(DocumentoValido(), default)).Errors.Single().Mensagem.Should().Be(DocumentoPersistencia.MsgPendenteE4T07);
    }

    // ---- Apoio ----------------------------------------------------------------------------------

    private DocumentoPersistencia Persistencia() => new(
        _cadastro,
        new BloqueioFalso(() => _bloqueio),
        _rateio ?? new RateioOk(),
        _comissao ?? new ComissaoDocumentoPendente(),
        new DocumentoRepository(_cenario.Context, _cenario.ReadContext),
        _parametros.Object,
        _cenario.Contexto.Object);

    private void Parametro(string nome, string? valor)
        => _parametros.Setup(p => p.GetParametroValorAsync(nome, 1, CenarioE4.Filial, It.IsAny<CancellationToken>())).ReturnsAsync(valor);

    /// <summary>Documento novo (IdDocumento 0) a receber, uma parcela de 300 vencendo em 30 dias.</summary>
    private static Documento DocumentoValido(PagarReceberTipo tipo = PagarReceberTipo.Receber)
    {
        var documento = CenarioE4.Documento(0, pagarReceber: tipo);
        documento.AdicionarParcela(CenarioE4.Parcela(0, 0, 1, 300m, CenarioE4.Emissao.AddDays(30)));
        if (tipo == PagarReceberTipo.MovimentoCartao)
            documento.Cartao = new DocumentoCartao { IdBandeiraCartao = 1, NumeroAutorizacao = "123", TipoCartao = TipoCartao.Credito };
        return documento;
    }

    private Documento CartaoValido()
    {
        _cadastro.Operacoes[4] = new OperacaoDocumentoInfo(4, (int)OperacaoTipo.MovimentoCartao, "Cartão");
        return Com(DocumentoValido(PagarReceberTipo.MovimentoCartao), new EntidadePapeis(false, false, true));
    }

    private Documento Com(Documento documento, EntidadePapeis entidade)
    {
        _cadastro.Entidades[documento.IdEntidade] = entidade;
        return documento;
    }

    private static ItemFinanceiroInfo Item(int id, string descricao, CalculoItemFinanceiro calculo)
        => new(id, descricao, calculo, ItemFinanceiroAplicar.NaoAplicar, ItemFinanceiroAplicacao.ValorCalculado, null, null, null);

    private static string Erro(ValidationResult resultado)
    {
        resultado.IsValid.Should().BeFalse();
        return resultado.Errors.Single().Mensagem;
    }

    private sealed class BloqueioFalso(Func<Func<string, DateTime, string?>> regra) : IDataBloqueioPorta
    {
        public Task<string?> ValidarAsync(string rotulo, DateTime data, CancellationToken cancellationToken = default)
            => Task.FromResult(regra()(rotulo, data));
    }

    private sealed class RateioOk : IRateioTributoPorta
    {
        public Task<ValidationResult> ValidarClassesAsync(Documento documento, CancellationToken cancellationToken = default)
            => Task.FromResult(ValidationResult.Ok());
    }

    /// <summary>Cadastros em memória: por padrão o documento de <see cref="DocumentoValido"/> passa em tudo.</summary>
    private sealed class CadastroFalso : ICadastroDocumentoConsulta
    {
        public Dictionary<int, OperacaoDocumentoInfo> Operacoes { get; } = new() { [4] = new(4, (int)OperacaoTipo.Receber, "Op receber") };
        public Dictionary<int, EntidadePapeis> Entidades { get; } = new() { [99] = new(true, false, false) };
        public Dictionary<int, TipoDocumentoInfo> TiposDocumento { get; } = new() { [3] = new(3, "Duplicata", false, DisponibilidadeTipoDocumento.Ambos) };
        public Dictionary<int, CondicaoPagamentoInfo> Condicoes { get; } = new() { [5] = new(5, Disponibilidade.Ambas) };
        public Dictionary<int, ClienteFinanceiroInfo> Clientes { get; } = new() { [99] = new(false, true, 2) };
        public Dictionary<int, ItemFinanceiroInfo> ItensTaxaCartao { get; } = [];
        public Dictionary<int, List<int>> OperacoesDoItem { get; } = [];
        public List<ItemFinanceiroInfo> ItensPadrao { get; } = [];

        private static readonly Dictionary<int, string> Rotulos = new()
        {
            [(int)PagarReceberTipo.Pagar] = "Pagar",
            [(int)PagarReceberTipo.Receber] = "Receber",
            [(int)PagarReceberTipo.MovimentoCartao] = "Movimento cartão",
            [(int)Disponibilidade.Pagamento] = "Pagamento",
            [(int)Disponibilidade.Recebimento] = "Recebimento",
        };

        public Task<OperacaoDocumentoInfo?> ObterOperacaoAsync(int idOperacao, CancellationToken cancellationToken = default)
            => Task.FromResult(Operacoes.GetValueOrDefault(idOperacao));

        public Task<EntidadePapeis?> ObterEntidadeAsync(int idEntidade, CancellationToken cancellationToken = default)
            => Task.FromResult(Entidades.GetValueOrDefault(idEntidade));

        public Task<TipoDocumentoInfo?> ObterTipoDocumentoAsync(int idTipoDocumento, CancellationToken cancellationToken = default)
            => Task.FromResult(TiposDocumento.GetValueOrDefault(idTipoDocumento));

        public Task<CondicaoPagamentoInfo?> ObterCondicaoPagamentoAsync(int idCondicaoPagamento, CancellationToken cancellationToken = default)
            => Task.FromResult(Condicoes.GetValueOrDefault(idCondicaoPagamento));

        public Task<ClienteFinanceiroInfo?> ObterClienteAsync(int idCliente, CancellationToken cancellationToken = default)
            => Task.FromResult(Clientes.GetValueOrDefault(idCliente));

        public Task<ItemFinanceiroInfo?> ObterItemTaxaCartaoAsync(int idOperacao, CancellationToken cancellationToken = default)
            => Task.FromResult(ItensTaxaCartao.GetValueOrDefault(idOperacao));

        public Task<ItemFinanceiroInfo?> ObterItemFinanceiroAsync(int idItemFinanceiro, CancellationToken cancellationToken = default)
            => Task.FromResult(ItensPadrao.FirstOrDefault(i => i.IdItemFinanceiro == idItemFinanceiro));

        public Task<IReadOnlyList<int>> ListarOperacoesDoItemAsync(int idItemFinanceiro, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<int>>(OperacoesDoItem.GetValueOrDefault(idItemFinanceiro) ?? []);

        public Task<IReadOnlyList<ItemFinanceiroInfo>> ListarItensFinanceirosPadraoAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<ItemFinanceiroInfo>>(ItensPadrao);

        public Task<string?> ObterRotuloEnumeradoAsync(int idEnumerado, CancellationToken cancellationToken = default)
            => Task.FromResult(Rotulos.GetValueOrDefault(idEnumerado));
    }
}
