using FluentAssertions;
using Moq;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.GestaoFinanceira.Infrastructure.Repositories;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E4;

// Cobre (E4-T07a2): OP-E1-07 · OP-E4-03..05, 07, 09, 14, 15 — os setters do legado como métodos da edição.
// Referência: Documento.cs e DocumentoFinanceiroBase.cs originais do projeto_tag_1906.rar (decisão 2026-12-24).
public class ValoresPadraoEdicaoTests : IDisposable
{
    private const int OperacaoReceber = 4;
    private const int OperacaoPagar = 3;
    private const int OperacaoCartao = 58;
    private const int Fornecedor = 77;

    private readonly CenarioE4 _cenario = new();
    private readonly CadastroDocumentoFalso _cadastro = new();
    private readonly Mock<IParametroRepository> _parametros = new();
    private readonly RateioTributoFalso _rateioTributo = new();

    public ValoresPadraoEdicaoTests()
    {
        _cenario.Contexto.SetupGet(c => c.IdEmpresa).Returns(1);
        Parametro(DocumentoPersistencia.ParametroPortadorPadrao, "1");
        Parametro(DocumentoPersistencia.ParametroOperacaoReceber, OperacaoReceber.ToString());
        Parametro(DocumentoPersistencia.ParametroOperacaoPagar, OperacaoPagar.ToString());
        Parametro(DocumentoPersistencia.ParametroOperacaoMovimentoCartao, OperacaoCartao.ToString());
        Parametro(DocumentoPersistencia.ParametroFormaCobrancaMovCartao, "4");

        _cadastro.Operacoes[OperacaoPagar] = new(OperacaoPagar, (int)OperacaoTipo.Pagar, "Op pagar");
        _cadastro.Operacoes[OperacaoCartao] = new(OperacaoCartao, (int)OperacaoTipo.MovimentoCartao, "Op cartão");
        _cadastro.OperacoesPadrao[(OperacaoReceber, OperacaoTipo.Receber)] = new(11, "Texto padrão", 3);
        _cadastro.OperacoesPadrao[(OperacaoPagar, OperacaoTipo.Pagar)] = new(null, null, 3);
        _cadastro.OperacoesPadrao[(OperacaoCartao, OperacaoTipo.MovimentoCartao)] = new(null, null, 3, 70);
        _cadastro.TiposDocumento[30] = new(30, "Só pagamento", false, DisponibilidadeTipoDocumento.Pagar);
        _cadastro.Entidades[Fornecedor] = new(false, true, false);
        CondicaoDuasParcelas();
    }

    public void Dispose() => _cenario.Dispose();

    // ---- OP-E4-14 — ação padrão ------------------------------------------------------------------

    [Theory]
    [InlineData("A Receber", PagarReceberTipo.Receber)]   // rótulo gravado no banco de dev: não casa com o nome → Receber
    [InlineData("pagar", PagarReceberTipo.Pagar)]        // nome do membro, sem diferenciar maiúsculas
    [InlineData(null, PagarReceberTipo.Receber)]
    public void OP_E4_14_AcaoPadrao_PeloNomeDoEnum(string? valor, PagarReceberTipo esperado)
        => DocumentoPersistencia.AcaoPadrao(valor).Should().Be(esperado);

    [Fact]
    public async Task OP_E4_14_AcaoPadrao_NivelPerfilSemSuporte_AplicaReceberSemLerOParametro()
    {
        Parametro(DocumentoPersistencia.ParametroAcaoPadrao, "Pagar");
        var documento = new Documento();

        var r = await Persistencia().AplicarAcaoPadraoAsync(documento);

        r.IsSuccess.Should().BeTrue(Erros(r));
        documento.PagarReceber.Should().Be(PagarReceberTipo.Receber);
        _parametros.Verify(p => p.GetParametroValorAsync(DocumentoPersistencia.ParametroAcaoPadrao, It.IsAny<int>(), It.IsAny<int>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("Receber", PagarReceberTipo.Receber)]
    [InlineData("MOVIMENTOCARTAO", PagarReceberTipo.MovimentoCartao)]
    [InlineData("173", (PagarReceberTipo)0)]             // número não é nome: GetEnumerator devolve 0
    [InlineData("", (PagarReceberTipo)0)]
    public void OP_E4_14_ValorEnumerado_SoCasaPeloNome(string valor, PagarReceberTipo esperado)
        => DocumentoPersistencia.ValorEnumerado<PagarReceberTipo>(valor).Should().Be(esperado);

    [Fact]
    public async Task OP_E4_14_TrocaDoTipo_LimpaEntidadeEAplicaAOperacaoPadrao()
    {
        var documento = Novo();
        documento.AdicionarComissionado(new DocumentoComissionado { IdComissionado = 3 });

        var r = await Persistencia().DefinirPagarReceberAsync(documento, PagarReceberTipo.Pagar);

        r.IsSuccess.Should().BeTrue(Erros(r));
        documento.IdEntidade.Should().Be(0);
        documento.IdOperacao.Should().Be(OperacaoPagar);           // parâmetro OperacaoPadraoDocumentoPagar
        documento.Comissionados.Should().BeEmpty();                // CarregarComissionadoPadrao limpa
    }

    // ---- OP-E1-07 — aplicar a operação -------------------------------------------------------------

    [Fact]
    public async Task OP_E1_07_AplicaHistoricoTipoDeDocumentoEZeraAFormaDeCobranca()
    {
        var documento = Novo(operacao: 0);
        documento.IdTipoDocumento = 0;
        documento.IdFormaCobranca = 8;
        documento.Parcelas.ToList().ForEach(p => p.IdFormaCobrancaParcela = 8);
        documento.AdicionarItemFinanceiro(new DoctoItemFinanceiro { IdItemFinanceiro = 40 });

        var r = await Persistencia().DefinirOperacaoAsync(documento, OperacaoReceber);

        r.IsSuccess.Should().BeTrue(Erros(r));
        documento.IdOperacao.Should().Be(OperacaoReceber);
        documento.Historico.Should().Be("Texto padrão");
        documento.IdTipoDocumento.Should().Be(3);
        documento.IdFormaCobranca.Should().Be(0);
        documento.Parcelas.Should().OnlyContain(p => p.IdFormaCobrancaParcela == 8);   // SetCobrancaParcela(null) não mexe nas parcelas
        documento.ItensFinanceiros.Should().BeEmpty();             // Documento.ValidarOperacao limpa os itens
    }

    [Fact]
    public async Task OP_E1_07_MovimentoCartao_FormaDeCobrancaDoParametro()
    {
        var documento = Novo(operacao: 0, tipo: PagarReceberTipo.MovimentoCartao);

        var r = await Persistencia().DefinirOperacaoAsync(documento, OperacaoCartao);

        r.IsSuccess.Should().BeTrue(Erros(r));
        documento.IdFormaCobranca.Should().Be(4);                  // FormaCobrancaGeracaoDoctoMovCartao
    }

    [Fact]
    public async Task OP_E1_07_TipoDeDocumentoIndisponivel_ZeraOperacaoHistoricoETipo()
    {
        _cadastro.OperacoesPadrao[(OperacaoReceber, OperacaoTipo.Receber)] = new(11, "Texto padrão", 30);
        var documento = Novo(operacao: 0);

        var r = await Persistencia().DefinirOperacaoAsync(documento, OperacaoReceber);

        r.IsSuccess.Should().BeFalse();
        r.Errors[0].Mensagem.Should().StartWith(DocumentoPersistencia.Prefixo + "O tipo de documento '30");   // VAL-E1-07
        documento.IdOperacao.Should().Be(0);
        documento.Historico.Should().BeEmpty();
        documento.IdTipoDocumento.Should().Be(0);
    }

    [Fact]
    public async Task VAL_E1_01_OperacaoInvalidaParaOTipo_FicaZero()
    {
        var documento = Novo(operacao: 0);

        var r = await Persistencia().DefinirOperacaoAsync(documento, OperacaoPagar);

        r.IsSuccess.Should().BeFalse();
        r.Errors[0].Mensagem.Should().Be(DocumentoPersistencia.Prefixo + string.Format(DocumentoPersistencia.MsgOperacaoInvalida, OperacaoPagar));
        documento.IdOperacao.Should().Be(0);
    }

    [Fact]
    public async Task OP_E1_07_OperacaoSemConfiguracaoDoTipo_Recusa()
    {
        _cadastro.OperacoesPadrao.Remove((OperacaoReceber, OperacaoTipo.Receber));
        var documento = Novo(operacao: 0);

        var r = await Persistencia().DefinirOperacaoAsync(documento, OperacaoReceber);

        r.Errors.Single().Mensagem.Should().Be(string.Format(DocumentoPersistencia.MsgOperacaoSemConfiguracao, OperacaoReceber));
        documento.IdOperacao.Should().Be(0);
    }

    // ---- OP-E4-05 — tributos da operação ---------------------------------------------------------

    [Fact]
    public async Task OP_E4_05_TributosDaOperacao_SubstituemAListaERecalculamAsParcelas()
    {
        _cadastro.TributosOperacao[OperacaoReceber] = [20, 21];
        _cadastro.Tributos[20] = new(20, false, 5, 10m);
        _cadastro.Tributos[21] = new(21, true, null, 99m);       // com regra: não busca a alíquota
        var documento = Novo(operacao: 0);
        documento.AdicionarTributo(new DocumentoTributo { IdTributo = 9, BaseCalculo = 300m, Percentual = 1m, Valor = 3m });

        var r = await Persistencia().DefinirOperacaoAsync(documento, OperacaoReceber);

        r.IsSuccess.Should().BeTrue(Erros(r));
        documento.Tributos.Select(t => t.IdTributo).Should().Equal(20, 21);
        var t20 = documento.Tributos[0];
        (t20.BaseCalculo, t20.Percentual, t20.Valor, t20.IdClasse).Should().Be((300m, 10m, 30m, 5));
        documento.Tributos[1].Percentual.Should().Be(0m);
        documento.Parcelas.Sum(p => p.Valor).Should().Be(270m);   // valor parcelado = 300 − 30 (TributosAlterados)
    }

    [Fact]
    public async Task OP_E4_05_MesmaOperacao_ReaplicaOsTributos()
    {
        _cadastro.TributosOperacao[OperacaoReceber] = [20];
        _cadastro.Tributos[20] = new(20, false, null, 10m);
        var documento = Novo();                                     // já com a operação 4

        var r = await Persistencia().DefinirOperacaoAsync(documento, OperacaoReceber);

        r.IsSuccess.Should().BeTrue(Erros(r));
        documento.Tributos.Should().ContainSingle(t => t.IdTributo == 20);   // Documento.IdOperacao.set reaplica sempre
    }

    [Theory]
    [InlineData(PagarReceberTipo.Receber, false)]               // operação sem tributos: a lista fica
    [InlineData(PagarReceberTipo.MovimentoCartao, true)]        // cartão: nunca carrega os tributos da operação
    public async Task OP_E4_05_SemTributosOuCartao_MantemALista(PagarReceberTipo tipo, bool operacaoComTributos)
    {
        if (operacaoComTributos)
        {
            _cadastro.TributosOperacao[OperacaoCartao] = [20];
            _cadastro.Tributos[20] = new(20, false, null, 10m);
        }

        var documento = Novo(operacao: 0, tipo: tipo);
        documento.AdicionarTributo(new DocumentoTributo { IdTributo = 9 });

        var r = await Persistencia().DefinirOperacaoAsync(documento, tipo == PagarReceberTipo.MovimentoCartao ? OperacaoCartao : OperacaoReceber);

        r.IsSuccess.Should().BeTrue(Erros(r));
        documento.Tributos.Should().ContainSingle(t => t.IdTributo == 9);
    }

    // ---- OP-E4-04 / OP-E4-03 — edição dos tributos -----------------------------------------------

    [Fact]
    public async Task OP_E4_04_AdicionarTributo_BaseNoValorAliquotaVigenteERecalculo()
    {
        _cadastro.Tributos[20] = new(20, false, 5, 10m);
        var documento = Novo();

        var r = await Persistencia().AdicionarTributoAsync(documento, 20);

        r.IsSuccess.Should().BeTrue(Erros(r));
        var tributo = documento.Tributos.Single();
        (tributo.BaseCalculo, tributo.Percentual, tributo.Valor, tributo.IdClasse).Should().Be((300m, 10m, 30m, 5));
        documento.Parcelas.Sum(p => p.Valor).Should().Be(270m);
    }

    [Fact]
    public async Task OP_E4_04_TributoInexistente_FicaSemPercentual()
    {
        var documento = Novo();

        var r = await Persistencia().AdicionarTributoAsync(documento, 404);

        r.IsSuccess.Should().BeTrue(Erros(r));
        documento.Tributos.Single().Should().Match<DocumentoTributo>(t => t.IdTributo == 404 && t.Percentual == 0m && t.Valor == 0m);
    }

    [Fact]
    public async Task OP_E4_04_RemoverTributo_RecalculaAsParcelas()
    {
        _cadastro.Tributos[20] = new(20, false, null, 10m);
        var persistencia = Persistencia();
        var documento = Novo();
        await persistencia.AdicionarTributoAsync(documento, 20);

        var r = await persistencia.RemoverTributoAsync(documento, documento.Tributos.Single());

        r.IsSuccess.Should().BeTrue(Erros(r));
        documento.Tributos.Should().BeEmpty();
        documento.Parcelas.Sum(p => p.Valor).Should().Be(300m);
    }

    [Fact]
    public async Task OP_E4_04_PercentualEValorDoTributo_RecalculamUmAOutro()
    {
        var persistencia = Persistencia();
        var documento = Novo();
        var tributo = new DocumentoTributo { IdTributo = 20, BaseCalculo = 300m };
        documento.AdicionarTributo(tributo);

        (await persistencia.DefinirPercentualTributoAsync(documento, tributo, 5m)).IsSuccess.Should().BeTrue();
        tributo.Valor.Should().Be(15m);                             // CALC-E4-04

        (await persistencia.DefinirValorTributoAsync(documento, tributo, 30m)).IsSuccess.Should().BeTrue();
        tributo.Percentual.Should().Be(10m);
        documento.Parcelas.Sum(p => p.Valor).Should().Be(270m);
    }

    [Fact]
    public async Task OP_E4_04_PercentualForaDaFaixa_Recusa()
    {
        var documento = Novo();
        var tributo = new DocumentoTributo { IdTributo = 20, BaseCalculo = 300m };
        documento.AdicionarTributo(tributo);

        var r = await Persistencia().DefinirPercentualTributoAsync(documento, tributo, 101m);

        r.Errors.Single().Mensagem.Should().Be(DocumentoValidador.MsgValorForaFaixa);
        tributo.Percentual.Should().Be(0m);
    }

    [Fact]
    public async Task OP_E4_03_RateioPorClasse_RecusaPelaPortaPendente()
    {
        _cadastro.Tributos[20] = new(20, false, 5, 10m);
        _rateioTributo.Recusa = true;
        var documento = Novo();

        var r = await Persistencia().AdicionarTributoAsync(documento, 20);

        r.Errors.Single().Mensagem.Should().Be(RateioTributoFalso.Mensagem);
    }

    // ---- OP-E4-15 — valor do documento e taxa do cartão -----------------------------------------------

    [Fact]
    public async Task OP_E4_15_NovoValor_RecalculaTributosEParcelas()
    {
        var documento = Novo();
        documento.AdicionarTributo(new DocumentoTributo { IdTributo = 20, BaseCalculo = 300m, Percentual = 10m, Valor = 30m });
        documento.ValorParcelado = 270m;

        var r = await Persistencia().DefinirValorAsync(documento, 500m);

        r.IsSuccess.Should().BeTrue(Erros(r));
        documento.Tributos.Single().Should().Match<DocumentoTributo>(t => t.BaseCalculo == 500m && t.Valor == 50m);
        documento.Parcelas.Sum(p => p.Valor).Should().Be(450m);
    }

    [Theory]
    [InlineData(70, 2.5)]     // item da taxa da operação: vai para a taxa do cartão
    [InlineData(71, null)]    // outro item: não mexe
    public async Task OP_E4_15_ValorDoItemDaTaxa_VaiParaOCartao(int idItem, double? taxaEsperada)
    {
        var documento = Novo(operacao: OperacaoCartao, tipo: PagarReceberTipo.MovimentoCartao);
        documento.Cartao = new DocumentoCartao();
        var item = new DoctoItemFinanceiro { IdItemFinanceiro = idItem, Valor = 2.5m };

        var r = await Persistencia().SincronizarTaxaCartaoAsync(documento, item);

        r.IsSuccess.Should().BeTrue();
        documento.Cartao.Taxa.Should().Be((decimal?)taxaEsperada);
    }

    // ---- OP-E4-07 — complemento da entidade --------------------------------------------------------

    [Fact]
    public async Task OP_E4_07_Fornecedor_AplicaACondicaoDoFornecedor()
    {
        _cadastro.CondicoesPadrao[(Fornecedor, PagarReceberTipo.Pagar)] = new(5);
        var documento = Novo(entidade: 0, tipo: PagarReceberTipo.Pagar, operacao: OperacaoPagar);
        documento.IdCondicaoPagamento = 0;
        documento.LimparParcelas();

        var r = await Persistencia().DefinirEntidadeAsync(documento, Fornecedor);

        r.IsSuccess.Should().BeTrue(Erros(r));
        documento.IdCondicaoPagamento.Should().Be(5);
        documento.Parcelas.Should().HaveCount(2);                   // CALC-E4-26 pela condição
        documento.IdFormaCobranca.Should().Be(8);                   // forma da condição
        documento.IdPortador.Should().Be(1);                        // a pagar: o parâmetro PortadorPadrao
    }

    [Theory]
    [InlineData(2, 2)]        // ClienteFilial com portador
    [InlineData(null, 1)]     // ClienteFilial sem portador → parâmetro
    public async Task OP_E4_07_ClienteSemCondicao_RecebeOPortadorPadrao(int? portadorCliente, int esperado)
    {
        _cadastro.Clientes[99] = new(false, true, portadorCliente);
        _cadastro.CondicoesPadrao[(99, PagarReceberTipo.Receber)] = new(null);
        var documento = Novo(entidade: 0);

        var r = await Persistencia().DefinirEntidadeAsync(documento, 99);

        r.IsSuccess.Should().BeTrue(Erros(r));
        documento.IdPortador.Should().Be(esperado);
        documento.Parcelas.Should().OnlyContain(p => p.IdPortador == esperado);
    }

    [Fact]
    public async Task OP_E4_07_SemRegistroDoClienteEmpresa_NaoAplicaPortador()
    {
        var documento = Novo(entidade: 0);
        documento.IdPortador = 6;

        var r = await Persistencia().DefinirEntidadeAsync(documento, 99);

        r.IsSuccess.Should().BeTrue(Erros(r));
        documento.IdPortador.Should().Be(6);                        // Factory.Retornar lança → catch: sem portador
    }

    [Fact]
    public async Task OP_E4_07_ItensFinanceirosEComissionadoPadraoDoCliente()
    {
        _cadastro.Clientes[99] = new(true, true, 2);
        _cadastro.ItensPadrao.Add(new ItemFinanceiroInfo(40, "Juros", CalculoItemFinanceiro.PercentualSomar,
            (ItemFinanceiroAplicar)1, (ItemFinanceiroAplicacao)1, 0, 1m, true));
        _cadastro.ComissionadosPadrao[99] = new(3, 5m);
        var documento = Novo(entidade: 0);

        var r = await Persistencia().DefinirEntidadeAsync(documento, 99);

        r.IsSuccess.Should().BeTrue(Erros(r));
        documento.ItensFinanceiros.Should().ContainSingle(i => i.IdItemFinanceiro == 40);    // OP-E4-08
        documento.Comissionados.Should().ContainSingle(c => c.IdComissionado == 3 && c.Percentual == 5m);
    }

    [Fact]
    public async Task OP_E4_07_DocumentoGravado_NaoCarregaNada()
    {
        _cadastro.ComissionadosPadrao[99] = new(3, 5m);
        _cadastro.CondicoesPadrao[(99, PagarReceberTipo.Receber)] = new(null);
        var documento = Novo(id: 50, entidade: 0);
        documento.IdPortador = 6;

        var r = await Persistencia().DefinirEntidadeAsync(documento, 99);

        r.IsSuccess.Should().BeTrue(Erros(r));
        documento.IdEntidade.Should().Be(99);
        documento.IdPortador.Should().Be(6);
        documento.Comissionados.Should().BeEmpty();
    }

    // ---- OP-E4-09 — item da taxa do cartão ---------------------------------------------------------

    [Fact]
    public async Task OP_E4_09_MovimentoCartao_CarregaOItemDaTaxaDaOperacao()
    {
        _cadastro.ItensTaxaCartao[OperacaoCartao] = new ItemFinanceiroInfo(70, "Taxa", CalculoItemFinanceiro.PercentualSubtrair,
            (ItemFinanceiroAplicar)1, (ItemFinanceiroAplicacao)1, 0, 2m, null);
        var documento = Novo(operacao: 0);

        var r = await Persistencia().DefinirPagarReceberAsync(documento, PagarReceberTipo.MovimentoCartao);

        r.IsSuccess.Should().BeTrue(Erros(r));
        documento.IdOperacao.Should().Be(OperacaoCartao);
        documento.ItensFinanceiros.Should().ContainSingle(i => i.IdItemFinanceiro == 70);
    }

    // ---- Portador padrão (GetPortadorDefault, original do .rar) -------------------------------------

    [Theory]
    [InlineData(PagarReceberTipo.Receber, true, 2, 2)]
    [InlineData(PagarReceberTipo.Receber, true, null, 1)]
    [InlineData(PagarReceberTipo.Receber, false, null, 1)]     // sem ClienteFilial: no legado lança e cai no catch
    [InlineData(PagarReceberTipo.Pagar, true, 2, 1)]
    public async Task PortadorPadrao_ClienteFilialOuParametro(PagarReceberTipo tipo, bool possuiClienteFilial, int? portadorCliente, int esperado)
    {
        _cadastro.Clientes[99] = new(false, possuiClienteFilial, portadorCliente);

        (await Persistencia().PortadorPadraoAsync(Novo(tipo: tipo))).Should().Be(esperado);
    }

    // ---- Incluir / remover item financeiro na grade (E4-T09a2) --------------------------------------

    [Fact]
    public async Task ItemFinanceiro_Adicionar_CopiaOCadastroDoItem()
    {
        _cadastro.ItensPadrao.Add(new ItemFinanceiroInfo(40, "Juros", CalculoItemFinanceiro.PercentualSomar,
            (ItemFinanceiroAplicar)248, (ItemFinanceiroAplicacao)251, 5, 2m, true));
        var documento = Novo();

        var r = await Persistencia().AdicionarItemFinanceiroAsync(documento, 40);

        r.IsSuccess.Should().BeTrue(Erros(r));
        var item = documento.ItensFinanceiros.Should().ContainSingle().Subject;
        item.IdCalculo.Should().Be(CalculoItemFinanceiro.PercentualSomar);
        item.Dias.Should().Be(5);
        item.Valor.Should().Be(2m);
        item.AplicarComissao.Should().BeTrue();
    }

    [Fact]
    public async Task VAL_E4_19_ItemFinanceiro_Adicionar_Repetido_Recusa()
    {
        _cadastro.ItensPadrao.Add(new ItemFinanceiroInfo(40, "Juros", CalculoItemFinanceiro.PercentualSomar,
            (ItemFinanceiroAplicar)248, (ItemFinanceiroAplicacao)251, 0, 1m, false));
        var documento = Novo();
        await Persistencia().AdicionarItemFinanceiroAsync(documento, 40);

        var r = await Persistencia().AdicionarItemFinanceiroAsync(documento, 40);

        Erros(r).Should().Be("Este item financeiro já foi informado.");
        documento.ItensFinanceiros.Should().ContainSingle();
    }

    [Fact]
    public async Task VAL_E4_14_ItemFinanceiro_Adicionar_NaoAceitaAOperacao_Recusa()
    {
        _cadastro.ItensPadrao.Add(new ItemFinanceiroInfo(40, "Juros", CalculoItemFinanceiro.PercentualSomar,
            (ItemFinanceiroAplicar)248, (ItemFinanceiroAplicacao)251, 0, 1m, false));
        _cadastro.OperacoesDoItem[40] = [OperacaoPagar];
        var documento = Novo();

        var r = await Persistencia().AdicionarItemFinanceiroAsync(documento, 40);

        Erros(r).Should().Be($"O Item Financeiro 40 não é válido para a Operação {OperacaoReceber}");
        documento.ItensFinanceiros.Should().BeEmpty();
    }

    [Fact]
    public async Task ItemFinanceiro_Adicionar_Inexistente_Recusa()
        => Erros(await Persistencia().AdicionarItemFinanceiroAsync(Novo(), 404)).Should().Be("O item financeiro 404 não existe.");

    [Fact]
    public async Task ItemFinanceiro_Remover_TiraDaGrade()
    {
        _cadastro.ItensPadrao.Add(new ItemFinanceiroInfo(40, "Juros", CalculoItemFinanceiro.PercentualSomar,
            (ItemFinanceiroAplicar)248, (ItemFinanceiroAplicacao)251, 0, 1m, false));
        var documento = Novo();
        await Persistencia().AdicionarItemFinanceiroAsync(documento, 40);

        Persistencia().RemoverItemFinanceiro(documento, documento.ItensFinanceiros[0]).IsSuccess.Should().BeTrue();

        documento.ItensFinanceiros.Should().BeEmpty();
    }

    // ---- Apoio ------------------------------------------------------------------------------------

    private DocumentoPersistencia Persistencia() => new(
        _cadastro,
        new SemBloqueio(),
        _rateioTributo,
        new ComissaoDocumentoPendente(),
        new DocumentoRepository(_cenario.Context, _cenario.ReadContext),
        _parametros.Object,
        _cenario.Contexto.Object,
        new ConversorFalso(),
        new DocumentoGeracaoParcelasService(_cadastro, new CalendarioFalso(), _parametros.Object, _cenario.Contexto.Object),
        new SequencialFalso(),
        new PortaGravacaoFalsa(),
        new PortaGravacaoFalsa());

    /// <summary>Documento em edição: 300 em duas parcelas de 150, condição 5 (2 × 50%).</summary>
    private static Documento Novo(int id = 0, int entidade = 99, PagarReceberTipo tipo = PagarReceberTipo.Receber, int operacao = OperacaoReceber)
    {
        var documento = CenarioE4.Documento(id, entidade: entidade, pagarReceber: tipo);
        documento.IdOperacao = operacao;
        documento.AdicionarParcela(CenarioE4.Parcela(0, id, 1, 150m, CenarioE4.Emissao.AddDays(30)));
        documento.AdicionarParcela(CenarioE4.Parcela(0, id, 2, 150m, CenarioE4.Emissao.AddDays(60)));
        return documento;
    }

    private void CondicaoDuasParcelas()
    {
        _cadastro.Condicoes[5] = new CondicaoPagamentoInfo(5, Disponibilidade.Ambas, 8);
        _cadastro.CondicoesParcelamento[5] = new CondicaoParcelamento(5, CondicaoPagtoTipo.Parcelada, false, true, false,
            ParcelamentoArredondamento.Ultima, [new RegraParcelada(1, 0, 50m, 0m), new RegraParcelada(2, 0, 50m, 0m)]);
        _cadastro.CondicoesGeracao[5] = new CondicaoGeracao(5, CondicaoPagtoTipo.Parcelada, VencimentoTipo.Normal, ParcelamentoTipo.DiasEntreParcela,
            DivisaoParcelamentoTipo.Percentual, 30, 2, 0, false, ParcelamentoArredondamento.Ultima, null,
            [new RegraGeracao(30, 50m), new RegraGeracao(60, 50m)], []);
    }

    private void Parametro(string nome, string? valor)
        => _parametros.Setup(p => p.GetParametroValorAsync(nome, 1, CenarioE4.Filial, It.IsAny<CancellationToken>())).ReturnsAsync(valor);

    private static string Erros<T>(Result<T> r) => string.Join(" | ", r.Errors.Select(e => e.Mensagem));

    private sealed class SemBloqueio : IDataBloqueioPorta
    {
        public Task<string?> ValidarAsync(string rotulo, DateTime data, CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
    }

    private sealed class RateioTributoFalso : IRateioTributoPorta
    {
        public const string Mensagem = "rateio por classe pendente";
        public bool Recusa { get; set; }

        public Task<ValidationResult> ValidarClassesAsync(Documento documento, CancellationToken cancellationToken = default)
            => Task.FromResult(Recusa && documento.Tributos.Count > 0
                ? ValidationResult.Fail(new ValidationError("Tributos", Mensagem))
                : ValidationResult.Ok());
    }
}
