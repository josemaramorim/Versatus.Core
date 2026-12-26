using System.Globalization;
using System.Text;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Application.Services;

// Origem: gestao.financeira/DocumentoFinanceiroBase.cs (ValidarOperacao:101-113, ValidarEntidade:293-334,
// ValidarNumeroDocumento:338-371, ValidarTipoDocumento:532-544, IdOperacao.set:650-676) + Documento.cs
// (Validate:128-153, ValidaDocumentoCartao:196-245, ValidarItensFinanceiros:658-677,
// PermiteItemFinanceiroPadrao:684-698, CarregarItemFinanceiro:709-724, CarregarItensFinanceiroPadrao:2572-2597)
// + DocumentoParcela.cs (GetPortadorDefault:189-207, Validate:253-267) + DocumentoParcelaLista.ValidateItems
// + ParcelaBaseLista.GetCondicaoPagamentoValida:655-672 + acesso.global/TipoDocumento.cs:194-219/512-528 +
// acesso.global/Operacao.cs:1234-1256 + acesso.global/CondicaoPagamento.cs:1564-1588.
// Cobre (E4-T05b): VAL-E1-01..07 · VAL-E4-01, 02, 04..09, 13, 14, 16, 24, 28, 29, 32, 33, 36 · OP-E4-08
// (matriz-rtv.md#E1 / #E4-documento / #E4-parcela; matriz-rot.md#E4-documento).
// Cobre (E4-T07a1): OP-E1-01, 08, 09 · OP-E4-01, 06, 17 — Documento.cs (OnBeforeExecutarPersistir:158-191,
// ExecutarPersistir:250-262, PermiteAplicarCondicaoPagto:807-820, SetParcelasCondicaoPagto:825-835) +
// DocumentoFinanceiroBase.cs (AplicarCondicaoPagamento:424-433, CalcularValorConvertido:438-457,
// GetPortadorDefault:510-527, SetComplementoCondicaoPagto:550-558, IdCondicaoPagamento.set:700-714) +
// DocumentoParcela.OnBeforeExecutarPersistir:231-247 + ObjectGenerator (IdOrigem/IdProcessoOrigem do gerador).
// Cobre (E4-T07a2): OP-E1-07 · OP-E4-03..05, 07, 09, 14, 15 — setters do legado (PagarReceber, IdEntidade,
// IdOperacao, Valor; DocumentoTributo.IdTributo/Percentual/Valor; DoctoItemFinanceiroLista) como métodos
// explícitos que a tela chama ao editar. DocumentoFinanceiroBase.cs e Documento.cs: a referência é o original do
// projeto_tag_1906.rar (decisão do usuário 2026-12-24) — a cópia do repositório foi alterada pelo commit 93fae25.
// Cobre (E4-T07b): OP-E1-02 · OP-E4-02, 10, 13 · VAL-E4-10..12 — Documento.cs (ExecutarExcluir:442-455,
// ValidarExclusao:460-484, PersistirCancelamentoDocumento:2600-2655, PersistirDoctoCancelado:2660-2683) +
// DoctoCancelado.cs (OnBeforeExecutarPersistir:74-81, IdProcessoOrigemGerador:288-292).
//
// Implementação concreta de PersistenciaDocumentoBase para o documento: validações (E4-T05b), a gravação
// (E4-T07a1), os valores padrão da edição (E4-T07a2), a exclusão e o cancelamento (E4-T07b).
// A comissão e o rateio (MOD-02, não migrados) passam pelas portas pendentes (decisão do usuário 2026-12-24).
//
// Sem estado entre chamadas (API), a alteração recebe o documento editado e mantém do gravado o que a tela
// não edita (valores liquidados/cancelados/revertidos, auditoria de inclusão, liberação, origem e, nas
// parcelas, aprovação e boleto [E14]) — no legado o objeto editado é o próprio objeto carregado do banco.
//
// No legado as validações de operação, tipo de documento e condição rodam nos setters; aqui rodam em
// ValidarAsync, antes da sequência do Documento.Validate. O legado lança no 1º erro: ValidarAsync devolve
// a 1ª falha, na ordem do legado.
public class DocumentoPersistencia(
    ICadastroDocumentoConsulta cadastro,
    IDataBloqueioPorta dataBloqueio,
    IRateioTributoPorta rateioTributo,
    IComissaoDocumentoPorta comissao,
    IDocumentoRepository documentoRepository,
    IParametroRepository parametroRepository,
    IContextoExecucao contexto,
    IConversorIndiceService conversor,
    DocumentoGeracaoParcelasService parcelas,
    IGeradorSequencial geradorSequencial,
    IRateioDocumentoPorta rateioDocumento,
    IComissaoGravacaoPorta comissaoGravacao) : PersistenciaDocumentoBase<Documento>
{
    public const string ParametroVerificarDocumentoExiste = "VerificarDocumentoExiste";
    public const string ParametroPortadorPadrao = "PortadorPadrao";
    public const string ParametroRequerLiberacaoDoctoPagar = "RequerLiberacaoDoctoPagar";
    public const string ParametroAcaoPadrao = "AcaoPadraoDoctoFinanceiro";
    public const string ParametroFormaCobrancaMovCartao = "FormaCobrancaGeracaoDoctoMovCartao";
    public const string ParametroOperacaoPagar = "OperacaoPadraoDocumentoPagar";
    public const string ParametroOperacaoReceber = "OperacaoPadraoDocumentoReceber";
    public const string ParametroOperacaoMovimentoCartao = "OperacaoPadraoDocumentoMovimentoCartao";

    // Sequenciais por filial: o nome é o da classe do legado (AutoSequencial), como no E2/E3; o número do
    // tipo de documento sequencial é "Documento" + IdTipoDocumento (TipoDocumento.NomeSequencial:186-189).
    public const string NomeSequencial = "Documento";
    public const string NomeSequencialParcela = "DocumentoParcela";
    public const string NomeSequencialItemFinanceiro = "DoctoItemFinanceiro";
    public static string NomeSequencialTipoDocumento(int idTipoDocumento) => "Documento" + idTipoDocumento;

    public const string Prefixo = DocumentoValidador.PrefixoDocumentoFinanceiro;

    // DocumentoFinanceiroBase
    public const string MsgOperacaoInvalida = "A operação '{0}' informada não é válida para este documento.";                     // VAL-E1-01
    public const string MsgEntidadeNaoExiste = "Entidade informada não existe na API principal.";                                 // VAL-E1-02
    public const string MsgEntidadeFornecedor = "Para documento do tipo '{0}', a entidade deve ser do tipo 'Fornecedor'.";         // VAL-E1-03
    public const string MsgEntidadeCliente = "Para documento do tipo '{0}', a entidade deve ser do tipo 'Cliente'.";               // VAL-E1-04
    public const string MsgEntidadeInstituicao = "Para documento do tipo '{0}', a entidade deve ser do tipo 'Instiuição financeira'."; // VAL-E1-05 (texto do original, com o erro)
    public const string MsgNumeroDuplicado = "O número do documento informado '({0})' já está cadastrado. Verifique.";          // VAL-E1-06
    public const string MsgTipoDocumentoIndisponivel = "O tipo de documento '{0} - '{1}' NÃO está disponível para ({2})";        // VAL-E1-07

    // Documento
    public const string MsgNumeroObrigatorio = "O campo 'Número do documento' é obrigatório.";                                   // VAL-E4-02
    public const string MsgItemOperacao = ItemFinanceiroValidador.MsgItemOperacao; // VAL-E1-11
    // Sem texto no legado (Factory.Retornar lançava erro de infraestrutura) — mensagem da API (E4-T09a2).
    public const string MsgItemFinanceiroInexistente = "O item financeiro {0} não existe.";                              // VAL-E4-14
    public const string MsgCartao = "Para o movimento de cartão verificar o(s) seguinte(s) erro(s):\r\n{0}";                     // VAL-E4-04..09
    public const string MsgCartaoEntidade = "A entidade deve ser do tipo 'Instituição financeira'.\r\n";                         // VAL-E4-04
    public const string MsgCartaoBandeira = "Deve ser informado a bandeira do cartão.\r\n";                                      // VAL-E4-05
    public const string MsgCartaoAutorizacao = "Deve ser informado o número de autorização do cartão.\r\n";                      // VAL-E4-06
    public const string MsgCartaoTipo = "Deve ser informado o tipo do cartão.\r\n";                                              // VAL-E4-07
    public const string MsgCartaoSemItem = "Deve ser informado item financeiro para a taxa do cartão na operação '{0} - {1}'.\r\n"; // VAL-E4-08
    public const string MsgCartaoItemCalculo = "O item financeiro para a taxa do cartão na operação '{0} - {1}', deve estar com cálculo (%-).\r\n"; // VAL-E4-08
    public const string MsgCartaoItemNaoCarregado = "NÃO foi possível carregar o item financeiro '{0} - {1}' informado para a taxa do cartão na operação\r\n"
        + " ({2} - {3}). Verificar o cadastro do item financeiro.\r\n";                                                            // VAL-E4-08
    public const string MsgCartaoIncompativel = "O item financeiro e a taxa estão INCOMPATÍVEIS. Deve ser preenchido os 2 campos OU limpar ambos."; // VAL-E4-09

    // Parcela / condição
    public const string MsgClienteFilial = "Não foi encontrado um objeto 'ClienteFilial' para a entidade {0}.";                  // VAL-E4-32
    public const string MsgPortadorNaoInformado = "O portador não foi informado e não há um portador padrão configurado nos parâmetros."; // VAL-E4-33
    public const string MsgCondicaoIndisponivel = "Condição de pagamento não está disponível para '{0}'.";                       // VAL-E4-36

    // Sequenciais do cancelamento (AutoSequencial por filial de DoctoCancelado / DoctoCanceladoParcela).
    public const string NomeSequencialCancelamento = "DoctoCancelado";
    public const string NomeSequencialCancelamentoParcela = "DoctoCanceladoParcela";

    // Verificações da API, sem texto no legado (a tela de cancelamento só deixava marcar parcelas do documento).
    public const string MsgCancelamentoSemParcelas = "Informe as parcelas a cancelar.";
    public const string MsgParcelaNaoEncontrada = "A parcela {0} não pertence a este documento.";

    /// <summary>DÚVIDA-E4-5 (decisão do usuário 2026-12-24): sem condição a FK da coluna NOT NULL recusaria.</summary>
    public const string MsgCondicaoObrigatoria = "Informe a condição de pagamento.";
    public const string MsgNaoEncontrado = "Documento não encontrado.";

    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    // ---- Orquestração das validações -----------------------------------------------------------------

    /// <summary>
    /// Validações do documento na ordem do legado: setters (operação, itens × operação, tipo de documento,
    /// condição, classe dos tributos) e depois Documento.Validate (entidade, emissão, parcelas, número,
    /// comissionados, número duplicado, cartão). Resolve o portador vazio das parcelas (VAL-E4-33), como
    /// o DocumentoParcela.Validate do legado.
    /// </summary>
    public async Task<ValidationResult> ValidarAsync(Documento documento, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documento);

        var etapas = new Func<Task<ValidationResult>>[]
        {
            () => ValidarOperacaoAsync(documento, cancellationToken),                         // VAL-E1-01
            () => ValidarItensFinanceirosOperacaoAsync(documento, cancellationToken),         // VAL-E4-14
            () => ValidarTipoDocumentoAsync(documento, cancellationToken),                    // VAL-E1-07
            () => ValidarCondicaoPagamentoAsync(documento, cancellationToken),                // VAL-E4-36
            () => rateioTributo.ValidarClassesAsync(documento, cancellationToken),            // VAL-E4-13/16
            () => ValidarEntidadeAsync(documento, cancellationToken),                         // VAL-E1-02..05
            () => ValidarDataEmissaoAsync(documento, cancellationToken),                      // VAL-E4-01
            () => ValidarParcelasAsync(documento, cancellationToken),                         // VAL-E4-32/33, 27..31
            () => ValidarNumeroObrigatorioAsync(documento, cancellationToken),                // VAL-E4-02
            () => Task.FromResult(DocumentoValidador.ValidarPercentualComissionados(documento)), // VAL-E4-03
            () => ValidarNumeroDocumentoAsync(documento, cancellationToken),                  // VAL-E1-06
            () => ValidarCartaoAsync(documento, cancellationToken),                           // VAL-E4-04..09
        };

        foreach (var etapa in etapas)
        {
            var resultado = await etapa();
            if (!resultado.IsValid)
                return resultado;
        }

        return ValidationResult.Ok();
    }

    // ---- VAL-E1-01..07 (PersistenciaDocumentoBase) ---------------------------------------------------

    /// <summary>VAL-E1-01 — Operacao.ValidarTipoOperacao: o tipo da operação casa com PagarReceber.</summary>
    protected override async Task<ValidationResult> ValidarOperacaoAsync(Documento documento, CancellationToken cancellationToken)
    {
        if (documento.IdOperacao == 0 || documento.PagarReceber == 0)
            return ValidationResult.Ok();

        var tipo = documento.PagarReceber switch
        {
            PagarReceberTipo.Pagar => OperacaoTipo.Pagar,
            PagarReceberTipo.MovimentoCartao => OperacaoTipo.MovimentoCartao,
            _ => OperacaoTipo.Receber,
        };

        // Operação inexistente: Operacao.Retornar falha e o legado (AcessoGlobalFactory:741-752) devolve inválida.
        var operacao = await cadastro.ObterOperacaoAsync(documento.IdOperacao, cancellationToken);
        return operacao is not null && operacao.IdTipoOperacao == (int)tipo
            ? ValidationResult.Ok()
            : Falha("IdOperacao", Prefixo + string.Format(PtBr, MsgOperacaoInvalida, documento.IdOperacao));
    }

    /// <summary>VAL-E1-02..05 — a entidade existe e tem o papel do tipo do documento.</summary>
    protected override async Task<ValidationResult> ValidarEntidadeAsync(Documento documento, CancellationToken cancellationToken)
    {
        if (documento.IdEntidade == 0)
            return ValidationResult.Ok();

        var entidade = await cadastro.ObterEntidadeAsync(documento.IdEntidade, cancellationToken);
        if (entidade is null)
            return Falha("IdEntidade", Prefixo + MsgEntidadeNaoExiste);

        var mensagem = documento.PagarReceber switch
        {
            PagarReceberTipo.Pagar when !entidade.Fornecedor => MsgEntidadeFornecedor,
            PagarReceberTipo.Receber when !entidade.Cliente => MsgEntidadeCliente,
            PagarReceberTipo.MovimentoCartao when !entidade.InstituicaoFinanceira => MsgEntidadeInstituicao,
            _ => null,
        };

        if (mensagem is null)
            return ValidationResult.Ok();

        var rotulo = await cadastro.ObterRotuloEnumeradoAsync((int)documento.PagarReceber, cancellationToken);
        return Falha("IdEntidade", Prefixo + string.Format(PtBr, mensagem, rotulo));
    }

    /// <summary>VAL-E1-06 — número único (origem Documento, não gravado, parâmetro ligado, tipo não sequencial).</summary>
    protected override async Task<ValidationResult> ValidarNumeroDocumentoAsync(Documento documento, CancellationToken cancellationToken)
    {
        if (documento.IdProcessoOrigem != ProcessoOrigem.Documento || Persistido(documento))
            return ValidationResult.Ok();

        if (!await ParametroLigadoAsync(ParametroVerificarDocumentoExiste, cancellationToken))
            return ValidationResult.Ok();

        if (documento.IdTipoDocumento == 0 || documento.IdEntidade == 0 || string.IsNullOrEmpty(documento.NumeroDocumento))
            return ValidationResult.Ok();

        var tipo = await cadastro.ObterTipoDocumentoAsync(documento.IdTipoDocumento, cancellationToken);
        if (tipo is null || tipo.Sequencial)
            return ValidationResult.Ok();

        var existe = await documentoRepository.ExisteNumeroDocumentoAsync(contexto.IdFilial, documento.IdEntidade,
            documento.IdTipoDocumento, documento.NumeroDocumento, documento.PagarReceber, documento.IdDocumento, cancellationToken);

        return existe
            ? Falha("NumeroDocumento", Prefixo + string.Format(PtBr, MsgNumeroDuplicado, documento.NumeroDocumento))
            : ValidationResult.Ok();
    }

    /// <summary>
    /// VAL-E1-07 — TipoDocumento.ValidarTipoDocumento: disponibilidade do tipo para PagarReceber.
    /// Tipo inexistente passa, como no legado (TipoDocumento == null → return); a FK do banco recusa.
    /// </summary>
    protected override async Task<ValidationResult> ValidarTipoDocumentoAsync(Documento documento, CancellationToken cancellationToken)
    {
        if (documento.IdTipoDocumento == 0)
            return ValidationResult.Ok();

        var tipo = await cadastro.ObterTipoDocumentoAsync(documento.IdTipoDocumento, cancellationToken);
        if (tipo is null || TipoDocumentoDisponivel(tipo.Disponibilidade, documento.PagarReceber))
            return ValidationResult.Ok();

        var rotulo = await cadastro.ObterRotuloEnumeradoAsync((int)documento.PagarReceber, cancellationToken);
        return Falha("IdTipoDocumento", Prefixo + string.Format(PtBr, MsgTipoDocumentoIndisponivel, tipo.IdTipoDocumento, tipo.Descricao, rotulo));
    }

    /// <summary>TipoDocumento.ValidarDisponibilidadeTipoDocumento:202-212.</summary>
    public static bool TipoDocumentoDisponivel(DisponibilidadeTipoDocumento disponibilidade, PagarReceberTipo tipo) => disponibilidade switch
    {
        DisponibilidadeTipoDocumento.Ambos => true,
        _ when tipo == PagarReceberTipo.Pagar => disponibilidade == DisponibilidadeTipoDocumento.Pagar,
        _ when tipo == PagarReceberTipo.MovimentoCartao => disponibilidade == DisponibilidadeTipoDocumento.MovimentoCartao,
        _ => disponibilidade == DisponibilidadeTipoDocumento.Receber,
    };

    // ---- VAL-E4 (Documento) ---------------------------------------------------------------------------

    /// <summary>VAL-E4-01 — data de emissão fora do período bloqueado.</summary>
    public async Task<ValidationResult> ValidarDataEmissaoAsync(Documento documento, CancellationToken cancellationToken = default)
    {
        var erro = await dataBloqueio.ValidarAsync("emissão", documento.DataEmissao, cancellationToken);
        return string.IsNullOrEmpty(erro) ? ValidationResult.Ok() : Falha("DataEmissao", Prefixo + erro);
    }

    /// <summary>VAL-E4-02 — tipo não sequencial exige número. Tipo inexistente: não valida (o legado quebrava).</summary>
    public async Task<ValidationResult> ValidarNumeroObrigatorioAsync(Documento documento, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(documento.NumeroDocumento) || documento.IdTipoDocumento == 0)
            return ValidationResult.Ok();

        var tipo = await cadastro.ObterTipoDocumentoAsync(documento.IdTipoDocumento, cancellationToken);
        return tipo is not null && !tipo.Sequencial ? Falha("NumeroDocumento", MsgNumeroObrigatorio) : ValidationResult.Ok();
    }

    /// <summary>
    /// VAL-E4-14 — só Receber: cada item financeiro com operações vinculadas deve aceitar a operação do documento
    /// (Documento.ValidarItensFinanceiros, chamado na troca de operação).
    /// </summary>
    public async Task<ValidationResult> ValidarItensFinanceirosOperacaoAsync(Documento documento, CancellationToken cancellationToken = default)
    {
        if (documento.PagarReceber != PagarReceberTipo.Receber || documento.IdOperacao == 0)
            return ValidationResult.Ok();

        foreach (var item in documento.ItensFinanceiros)
        {
            if (!await ItemAceitaOperacaoAsync(item.IdItemFinanceiro, documento.IdOperacao, cancellationToken))
                return Falha("ItensFinanceiros", string.Format(PtBr, MsgItemOperacao, item.IdItemFinanceiro, documento.IdOperacao));
        }

        return ValidationResult.Ok();
    }

    /// <summary>VAL-E4-04..09 — Documento.ValidaDocumentoCartao: erros acumulados numa mensagem.</summary>
    public async Task<ValidationResult> ValidarCartaoAsync(Documento documento, CancellationToken cancellationToken = default)
    {
        if (documento.PagarReceber != PagarReceberTipo.MovimentoCartao)
            return ValidationResult.Ok();

        var cartao = documento.Cartao ??= new DocumentoCartao { IdDocumento = documento.IdDocumento, IdFilial = documento.IdFilial };
        var msg = new StringBuilder();

        // VAL-E4-04
        var entidade = documento.IdEntidade == 0 ? null : await cadastro.ObterEntidadeAsync(documento.IdEntidade, cancellationToken);
        if (entidade is null || !entidade.InstituicaoFinanceira)
            msg.Append(MsgCartaoEntidade);

        // VAL-E4-05
        if (cartao.IdBandeiraCartao == 0)
            msg.Append(MsgCartaoBandeira);

        // VAL-E4-06 — o legado grava o número aparado (null quando vazio).
        cartao.NumeroAutorizacao = string.IsNullOrEmpty(cartao.NumeroAutorizacao) ? null : cartao.NumeroAutorizacao.Trim();
        if (string.IsNullOrEmpty(cartao.NumeroAutorizacao))
            msg.Append(MsgCartaoAutorizacao);

        // VAL-E4-07
        if (cartao.TipoCartao == 0)
            msg.Append(MsgCartaoTipo);

        // VAL-E4-08 — taxa sem item: sempre erro (Q4).
        var taxa = cartao.Taxa ?? 0m;
        var quantidade = documento.ItensFinanceiros.Count;
        if (taxa > 0m && quantidade == 0)
        {
            var operacao = await cadastro.ObterOperacaoAsync(documento.IdOperacao, cancellationToken);
            var descricaoOperacao = operacao?.Descricao ?? string.Empty;
            var item = await cadastro.ObterItemTaxaCartaoAsync(documento.IdOperacao, cancellationToken);
            if (item is null)
                msg.Append(string.Format(PtBr, MsgCartaoSemItem, documento.IdOperacao, descricaoOperacao));
            else if (item.IdCalculo != CalculoItemFinanceiro.PercentualSubtrair)
                msg.Append(string.Format(PtBr, MsgCartaoItemCalculo, documento.IdOperacao, descricaoOperacao));
            else
                msg.Append(string.Format(PtBr, MsgCartaoItemNaoCarregado, item.IdItemFinanceiro, item.Descricao, documento.IdOperacao, descricaoOperacao));
        }

        // VAL-E4-09
        if (quantidade > 0 && taxa == 0m)
            msg.Append(MsgCartaoIncompativel);

        return msg.Length == 0
            ? ValidationResult.Ok()
            : Falha("Cartao", Prefixo + string.Format(PtBr, MsgCartao, msg));
    }

    /// <summary>VAL-E4-24 — alterar o percentual de comissionado de documento gravado (porta da comissão).</summary>
    public Task<ValidationResult> ValidarAlteracaoPercentualComissionadoAsync(Documento documento, DocumentoComissionado comissionado,
        CancellationToken cancellationToken = default)
        => comissao.ValidarAlteracaoPercentualAsync(documento, comissionado, cancellationToken);

    // ---- VAL-E4 (Parcela / condição) ------------------------------------------------------------------

    /// <summary>
    /// DocumentoParcelaLista.ValidateItems: primeiro o Validate de cada parcela (portador — VAL-E4-32/33),
    /// depois total e datas (VAL-E4-27..31, com a data de bloqueio — VAL-E4-28/29).
    /// </summary>
    public async Task<ValidationResult> ValidarParcelasAsync(Documento documento, CancellationToken cancellationToken = default)
    {
        foreach (var parcela in documento.Parcelas)
        {
            var portador = await ResolverPortadorAsync(documento, parcela, cancellationToken);
            if (!portador.IsValid)
                return portador;
        }

        if (documento.Parcelas.Count == 0)
            return ValidationResult.Ok();

        var parcelas = documento.Parcelas.ToList();
        var bloqueios = new Dictionary<(string, DateTime), string?>();
        foreach (var parcela in parcelas)
        {
            await Bloqueio("vencimento", parcela.DataVencimento);
            if (parcela.DataCobranca is { } cobranca && cobranca > DateTime.MinValue)
                await Bloqueio("cobrança", cobranca);
        }

        return DocumentoValidador.ValidarParcelas(documento, parcelas, (rotulo, data) => bloqueios[(rotulo, data)]);

        async Task Bloqueio(string rotulo, DateTime data)
        {
            if (!bloqueios.ContainsKey((rotulo, data)))
                bloqueios[(rotulo, data)] = await dataBloqueio.ValidarAsync(rotulo, data, cancellationToken);
        }
    }

    /// <summary>
    /// VAL-E4-32/33 — DocumentoParcela.Validate:260-267: portador vazio recebe o default (portador do
    /// ClienteFilial, se a receber; senão o parâmetro PortadorPadrao); default 0 é erro.
    /// </summary>
    public async Task<ValidationResult> ResolverPortadorAsync(Documento documento, DocumentoParcela parcela, CancellationToken cancellationToken = default)
    {
        if (parcela.IdPortador > 0)
            return ValidationResult.Ok();

        int? portador = null;
        if (documento.PagarReceber == PagarReceberTipo.Receber)
        {
            var cliente = await cadastro.ObterClienteAsync(documento.IdEntidade, cancellationToken);
            if (cliente is null || !cliente.PossuiClienteFilial)
                return Falha("IdPortador", Prefixo + string.Format(PtBr, MsgClienteFilial, documento.IdEntidade));

            portador = cliente.IdPortador;
        }

        portador ??= await ParametroIntAsync(ParametroPortadorPadrao, cancellationToken);
        if (portador is not > 0)
            return Falha("IdPortador", MsgPortadorNaoInformado);

        parcela.IdPortador = portador.Value;
        return ValidationResult.Ok();
    }

    /// <summary>
    /// VAL-E4-36 — CondicaoPagamento.ValidarDisponibilidadeCondicao: Pagar não aceita condição só de recebimento;
    /// os demais tipos não aceitam condição só de pagamento. Condição inexistente: não valida (a FK recusa).
    /// </summary>
    public async Task<ValidationResult> ValidarCondicaoPagamentoAsync(Documento documento, CancellationToken cancellationToken = default)
    {
        if (documento.IdCondicaoPagamento == 0)
            return ValidationResult.Ok();

        var condicao = await cadastro.ObterCondicaoPagamentoAsync(documento.IdCondicaoPagamento, cancellationToken);
        if (condicao is null)
            return ValidationResult.Ok();

        var disponivel = documento.PagarReceber == PagarReceberTipo.Pagar
            ? condicao.Disponibilidade != Disponibilidade.Recebimento
            : condicao.Disponibilidade != Disponibilidade.Pagamento;
        if (disponivel)
            return ValidationResult.Ok();

        var rotulo = await cadastro.ObterRotuloEnumeradoAsync((int)condicao.Disponibilidade!.Value, cancellationToken);
        return Falha("IdCondicaoPagamento", string.Format(PtBr, MsgCondicaoIndisponivel, rotulo));
    }

    // ---- OP-E4-08 -------------------------------------------------------------------------------------

    /// <summary>
    /// OP-E4-08 — Documento.CarregarItensFinanceiroPadrao (origem Documento, ao informar a entidade): sem
    /// permissão (e fora do movimento de cartão) limpa os itens; com itens já informados não faz nada; senão
    /// carrega os itens com PADRAO = 1. Item que não aceita a operação é descartado em silêncio
    /// (CarregarItemFinanceiro:717-723).
    /// </summary>
    public async Task CarregarItensFinanceirosPadraoAsync(Documento documento, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documento);

        if (!await PermiteItemFinanceiroPadraoAsync(documento, cancellationToken) && documento.PagarReceber != PagarReceberTipo.MovimentoCartao)
        {
            documento.LimparItensFinanceiros();
            return;
        }

        if (documento.ItensFinanceiros.Count > 0)
            return;

        foreach (var item in await cadastro.ListarItensFinanceirosPadraoAsync(cancellationToken))
            await CarregarItemFinanceiroAsync(documento, item, cancellationToken);
    }

    /// <summary>
    /// Documento.CarregarItemFinanceiro:709-724: o item repetido ou que não aceita a operação (ObjetoNegocioException
    /// do IdItemFinanceiro.set) é descartado em silêncio.
    /// </summary>
    private async Task CarregarItemFinanceiroAsync(Documento documento, ItemFinanceiroInfo item, CancellationToken cancellationToken)
    {
        if (documento.ItensFinanceiros.Any(i => i.IdItemFinanceiro == item.IdItemFinanceiro))
            return;
        if (documento.IdOperacao != 0 && !await ItemAceitaOperacaoAsync(item.IdItemFinanceiro, documento.IdOperacao, cancellationToken))
            return;

        documento.AdicionarItemFinanceiro(new DoctoItemFinanceiro
        {
            IdFilial = documento.IdFilial,
            IdDocumento = documento.IdDocumento,
            IdItemFinanceiro = item.IdItemFinanceiro,
            IdCalculo = item.IdCalculo,
            IdAplicar = item.IdAplicar,
            IdAplicacao = item.IdAplicacao,
            Dias = item.Dias,
            Valor = item.Valor ?? 0m,
            AplicarComissao = documento.PagarReceber == PagarReceberTipo.Receber ? item.AplicarComissao : false,
        });
    }

    /// <summary>
    /// DocumentoPermiteItemFinanceiroPadrao (DÚVIDA-E4-1, resolvida em 2026-12-23): documento a receber,
    /// com entidade, e o cliente marcado para usar item financeiro padrão.
    /// </summary>
    public async Task<bool> PermiteItemFinanceiroPadraoAsync(Documento documento, CancellationToken cancellationToken = default)
    {
        if (documento.PagarReceber != PagarReceberTipo.Receber || documento.IdEntidade == 0)
            return false;

        var cliente = await cadastro.ObterClienteAsync(documento.IdEntidade, cancellationToken);
        return cliente?.ItemFinanceiroPadrao == true;
    }

    // ---- OP-E1-08 / OP-E1-09 / OP-E4-06 — condição de pagamento e valor convertido -------------------------

    /// <summary>
    /// IdCondicaoPagamento.set: condição indisponível para o tipo do documento fica 0 e a mensagem volta
    /// (GetCondicaoPagamentoValida → ControleErro.TratarErro); senão, se a condição pode ser aplicada, gera as
    /// parcelas (AplicarCondicaoPagamento(true)) e aplica a forma de cobrança da condição e o portador padrão
    /// às parcelas (SetComplementoCondicaoPagto).
    /// </summary>
    /// <param name="reaplicar">Reaplica mesmo sem troca de condição (o documento recebido pela API já traz o id).</param>
    public async Task<Result<Documento>> DefinirCondicaoPagamentoAsync(Documento documento, int idCondicaoPagamento,
        bool reaplicar = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documento);
        if (!reaplicar && documento.IdCondicaoPagamento == idCondicaoPagamento)
            return Result<Documento>.Ok(documento);

        documento.IdCondicaoPagamento = idCondicaoPagamento;
        var disponibilidade = await ValidarCondicaoPagamentoAsync(documento, cancellationToken);
        if (!disponibilidade.IsValid)
        {
            documento.IdCondicaoPagamento = 0;
            return Result<Documento>.Fail([.. disponibilidade.Errors]);
        }

        if (!PermiteAplicarCondicaoPagto(documento))
            return Result<Documento>.Ok(documento);

        var aplicada = await AplicarCondicaoPagamentoAsync(documento, true, cancellationToken);
        if (!aplicada.IsSuccess)
            return aplicada;

        var condicao = await cadastro.ObterCondicaoPagamentoAsync(documento.IdCondicaoPagamento, cancellationToken);
        documento.IdFormaCobranca = condicao?.IdFormaCobranca ?? 0;
        await parcelas.PropagarFormaCobrancaAsync(documento, documento.IdFormaCobranca, cancellationToken);
        DefinirPortador(documento, await PortadorPadraoAsync(documento, cancellationToken));
        return Result<Documento>.Ok(documento);
    }

    /// <summary>
    /// DocumentoFinanceiroBase.GetPortadorDefault (original do .rar): o parâmetro PortadorPadrao; a receber, com
    /// entidade, o portador do ClienteFilial (Entidade.GetPortadorEntidade — sem portador no ClienteFilial, ou sem
    /// cliente / ClienteFilial, que no legado lançam e caem no catch, vale o parâmetro).
    /// </summary>
    public async Task<int> PortadorPadraoAsync(Documento documento, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documento);
        var padrao = await ParametroIntAsync(ParametroPortadorPadrao, cancellationToken);
        if (documento.IdEntidade == 0 || documento.PagarReceber != PagarReceberTipo.Receber)
            return padrao;

        var cliente = await cadastro.ObterClienteAsync(documento.IdEntidade, cancellationToken);
        return cliente is { PossuiClienteFilial: true, IdPortador: int portador } ? portador : padrao;
    }

    /// <summary>IdPortador.set — o documento e as parcelas (SetPortadorParcela).</summary>
    private static void DefinirPortador(Documento documento, int idPortador)
    {
        documento.IdPortador = idPortador;
        DocumentoGeracaoParcelasService.PropagarPortador(documento, idPortador);
    }

    /// <summary>
    /// Documento.PermiteAplicarCondicaoPagto: sem condição, ou sem data de emissão havendo parcelas, limpa as
    /// parcelas (e zera a condição quando falta a emissão) e não aplica.
    /// </summary>
    public static bool PermiteAplicarCondicaoPagto(Documento documento)
    {
        ArgumentNullException.ThrowIfNull(documento);
        var idCondicaoPagto = documento.IdCondicaoPagamento;
        if (idCondicaoPagto == 0 || (documento.DataEmissao == DateTime.MinValue && documento.Parcelas.Count > 0))
        {
            documento.LimparParcelas();

            if (idCondicaoPagto > 0 && documento.DataEmissao == DateTime.MinValue)
                documento.IdCondicaoPagamento = 0;

            return false;
        }

        return true;
    }

    /// <summary>
    /// AplicarCondicaoPagamento(refazer = false) — o que o legado faz ao trocar valor, emissão ou índice:
    /// recalcula o valor convertido e os valores das parcelas (CALC-E4-19).
    /// </summary>
    public Task<Result<Documento>> RecalcularCondicaoPagamentoAsync(Documento documento, CancellationToken cancellationToken = default)
        => AplicarCondicaoPagamentoAsync(documento, false, cancellationToken);

    /// <summary>
    /// OP-E1-08 — DocumentoFinanceiroBase.AplicarCondicaoPagamento: valor convertido; sem data de emissão para;
    /// senão Documento.SetParcelasCondicaoPagto — refazer gera as parcelas pela condição (OP-E4-18), senão
    /// recalcula os valores (OP-E4-20). O valor parcelado (CALC-E4-01) é o que as parcelas dividem.
    /// </summary>
    protected override async Task<Result<Documento>> AplicarCondicaoPagamentoAsync(Documento documento, bool refazer, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(documento);

        var convertido = await ConverterValorAsync(documento, cancellationToken);
        if (!convertido.IsSuccess)
            return Result<Documento>.Fail([.. convertido.Errors]);
        documento.ValorConvertido = convertido.Value;

        if (documento.DataEmissao == DateTime.MinValue)
            return Result<Documento>.Ok(documento);

        documento.ValorParcelado = ValorParcelado(documento);
        var resultado = refazer
            ? await parcelas.GerarPelaCondicaoAsync(documento, cancellationToken)
            : await parcelas.RecalcularAsync(documento, cancellationToken);

        return resultado.IsValid ? Result<Documento>.Ok(documento) : Result<Documento>.Fail([.. resultado.Errors]);
    }

    /// <summary>
    /// OP-E1-09 — DocumentoFinanceiroBase.CalcularValorConvertido: sem índice econômico mantém o valor convertido
    /// (0 no documento novo); senão converte o valor do índice do documento para o de conversão (0 = índice padrão
    /// do sistema — IdIndiceConversao.get) na data de emissão (IndiceConversor.ConverterIndice — CALC-E3-05).
    /// </summary>
    public async Task<Result<decimal?>> ConverterValorAsync(Documento documento, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documento);

        if (documento.IdIndiceEconomico == 0)
            return Result<decimal?>.Ok(documento.ValorConvertido ?? 0m);

        var conversao = documento.IdIndiceConversao == 0
            ? await conversor.ConverterParaPadraoAsync(documento.IdIndiceEconomico, documento.Valor, documento.DataEmissao, cancellationToken)
            : await conversor.ConverterAsync(documento.IdIndiceEconomico, documento.IdIndiceConversao, documento.Valor, documento.DataEmissao,
                2, cancellationToken);

        return conversao.IsSuccess
            ? Result<decimal?>.Ok(conversao.Value!.ValorConvertido)
            : Result<decimal?>.Fail([.. conversao.Errors]);
    }

    /// <summary>Contrato da base sem Result: o fluxo usa <see cref="ConverterValorAsync"/>; aqui a falha vira exceção.</summary>
    protected override async Task<decimal> CalcularValorConvertidoAsync(Documento documento, CancellationToken cancellationToken)
    {
        var r = await ConverterValorAsync(documento, cancellationToken);
        return r.IsSuccess ? r.Value ?? 0m : throw new InvalidOperationException(r.Errors[0].Mensagem);
    }

    // ---- OP-E1-01 / OP-E4-01 / OP-E4-17 — gravação ------------------------------------------------------------

    /// <summary>
    /// OP-E4-01 — Documento.ExecutarPersistir dentro da transação aberta pelo handler: Validate → (DÚVIDA-E4-5)
    /// → OnBeforeExecutarPersistir (usuário de inclusão e liberação automática, sequencial e auditoria de
    /// inclusão, número pelo tipo sequencial, situação CALC-E4-03, histórico padrão, auditoria de alteração)
    /// → parcelas (OP-E4-17) e demais filhos → gravação (base.ExecutarPersistir; uma parcela por comando).
    /// Comissão e rateio: portas pendentes, verificadas antes de qualquer gravação.
    /// </summary>
    public override async Task<Result<Documento>> PersistirAsync(Documento documento, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(documento);

        Documento? persistido = null;
        if (Persistido(documento))
        {
            persistido = await documentoRepository.ObterCompletoAsync(documento.IdDocumento, contexto.IdFilial, cancellationToken);
            if (persistido is null)
                return Result<Documento>.Fail(new ValidationError("IdDocumento", MsgNaoEncontrado));

            PreservarCamposGravados(documento, persistido);
        }
        else
        {
            documento.IdFilial = contexto.IdFilial;
        }

        // ObjectGenerator: o documento da tela é gerado por ele mesmo (processo Documento).
        documento.IdProcessoOrigem ??= ProcessoOrigem.Documento;
        documento.ValorParcelado = ValorParcelado(documento);

        var validacao = await ValidarAsync(documento, cancellationToken);
        if (!validacao.IsValid)
            return Result<Documento>.Fail([.. validacao.Errors]);

        // Validate:150 — CalcularValorConvertido.
        var convertido = await ConverterValorAsync(documento, cancellationToken);
        if (!convertido.IsSuccess)
            return Result<Documento>.Fail([.. convertido.Errors]);
        documento.ValorConvertido = convertido.Value;
        ZerarValoresNaoInformados(documento);

        if (documento.IdCondicaoPagamento == 0)
            return Result<Documento>.Fail(new ValidationError("IdCondicaoPagamento", MsgCondicaoObrigatoria));

        // OnBefore:184 — CALC-E4-03 (a comissão depende da situação).
        documento.IdSituacao = CalculoDocumentoFinanceiro.Situacao(documento.IdSituacao, documento.ValorParcelado ?? 0m,
            documento.ValorLiquidado ?? 0m, documento.ValorCancelado ?? 0m, documento.ValorRevertido ?? 0m);

        foreach (var pendencia in new[]
        {
            await comissaoGravacao.ValidarGravacaoAsync(documento, persistido, cancellationToken),
            await rateioDocumento.ValidarGravacaoAsync(documento, persistido, cancellationToken),
        })
        {
            if (!pendencia.IsValid)
                return Result<Documento>.Fail([.. pendencia.Errors]);
        }

        if (persistido is null)
        {
            documento.IdUsuarioInclusao = contexto.IdUsuario;
            await LiberarAutomaticamenteAsync(documento, cancellationToken);

            documento.IdDocumento = await geradorSequencial.ProximoAsync(NomeSequencial, SequencialTipo.Filial, cancellationToken);
            documento.DataInclusao = DateTime.Today;
            documento.HoraInclusao = DateTime.Now;
            if (documento.IdProcessoOrigem == ProcessoOrigem.Documento && documento.IdOrigem is null or 0)
                documento.IdOrigem = documento.IdDocumento;
        }

        // OnBefore:181-182 — número pelo tipo de documento sequencial.
        if (string.IsNullOrEmpty(documento.NumeroDocumento) && documento.IdTipoDocumento != 0
            && (await cadastro.ObterTipoDocumentoAsync(documento.IdTipoDocumento, cancellationToken))?.Sequencial == true)
        {
            var numero = await geradorSequencial.ProximoAsync(NomeSequencialTipoDocumento(documento.IdTipoDocumento), SequencialTipo.Filial,
                cancellationToken);
            documento.NumeroDocumento = numero.ToString(CultureInfo.InvariantCulture);
        }

        documento.Historico = await GerarHistoricoAsync(documento, cancellationToken);
        documento.IdUsuarioAlteracao = contexto.IdUsuario;
        documento.DataAlteracao = DateTime.Today;
        documento.HoraAlteracao = DateTime.Now;

        await PrepararFilhosAsync(documento, persistido, cancellationToken);
        await documentoRepository.GravarAsync(documento, persistido, cancellationToken);
        return Result<Documento>.Ok(documento);
    }

    /// <summary>Passo concreto da base: a gravação do agregado (o fluxo completo é <see cref="PersistirAsync"/>).</summary>
    protected override Task GravarAsync(Documento documento, CancellationToken cancellationToken)
        => documentoRepository.GravarAsync(documento, null, cancellationToken);

    /// <summary>
    /// OnBefore:160-177 — liberação automática: com o parâmetro RequerLiberacaoDoctoPagar ligado e o usuário que
    /// NÃO requer liberação, o documento já nasce liberado (Q1: o legado não testa se é a pagar).
    /// </summary>
    private async Task LiberarAutomaticamenteAsync(Documento documento, CancellationToken cancellationToken)
    {
        if (!await ParametroLigadoAsync(ParametroRequerLiberacaoDoctoPagar, cancellationToken))
            return;

        if (await cadastro.UsuarioRequerLiberacaoAsync(contexto.IdUsuario, cancellationToken) != false)
            return;

        documento.DocumentoLiberado = true;
        documento.DataLiberacao = DateTime.Today;
        documento.HoraLiberacao = DateTime.Now;
        documento.IdUsuarioLiberacao = contexto.IdUsuario;
    }

    /// <summary>OnBefore:185 — HistoricoPadrao.GerarHistorico(historico, this).</summary>
    private async Task<string> GerarHistoricoAsync(Documento documento, CancellationToken cancellationToken)
    {
        var texto = documento.Historico;
        if (string.IsNullOrEmpty(texto) || !texto.Contains('{', StringComparison.Ordinal))
            return HistoricoPadraoCalculo.GerarHistorico(texto, _ => null);

        var entidade = documento.IdEntidade == 0 ? null : await cadastro.ObterEntidadeHistoricoAsync(documento.IdEntidade, cancellationToken);
        var tipo = documento.IdTipoDocumento == 0 ? null : await cadastro.ObterTipoDocumentoAsync(documento.IdTipoDocumento, cancellationToken);
        var dados = new HistoricoPadraoCalculo.DadosHistoricoDocumento(documento.IdEntidade, entidade, tipo?.Descricao,
            documento.NumeroDocumento, documento.DataEmissao, documento.Valor);
        return HistoricoPadraoCalculo.GerarHistorico(texto, p => HistoricoPadraoCalculo.HistoricoValorDocumento(p, dados));
    }

    /// <summary>
    /// OP-E4-17 — DocumentoParcela.OnBeforeExecutarPersistir de cada parcela (sequencial se nova; cobrança vazia =
    /// vencimento; situação CALC-E4-16; valor convertido CALC-E4-15; as imagens do código de barras são do E14) e
    /// as chaves dos demais filhos (sequencial do item financeiro novo).
    /// </summary>
    private async Task PrepararFilhosAsync(Documento documento, Documento? persistido, CancellationToken cancellationToken)
    {
        foreach (var parcela in documento.Parcelas)
        {
            var gravada = parcela.IdDocumentoParcela == 0 ? null
                : persistido?.Parcelas.FirstOrDefault(p => p.IdDocumentoParcela == parcela.IdDocumentoParcela);
            if (gravada is null)
                parcela.IdDocumentoParcela = await geradorSequencial.ProximoAsync(NomeSequencialParcela, SequencialTipo.Filial, cancellationToken);
            else
                PreservarCamposGravados(parcela, gravada);

            parcela.IdDocumento = documento.IdDocumento;
            parcela.IdFilial = documento.IdFilial;
            ZerarValoresNaoInformados(parcela);

            if (parcela.DataCobranca is null || parcela.DataCobranca == DateTime.MinValue)
                parcela.DataCobranca = parcela.DataVencimento;

            parcela.IdSituacao = CalculoDocumentoFinanceiro.Situacao(parcela.IdSituacao, parcela.Valor,
                parcela.ValorLiquidado ?? 0m, parcela.ValorCancelado ?? 0m, parcela.ValorRevertido ?? 0m);
            parcela.ValorConvertido = CalculoDocumentoFinanceiro.ValorConvertidoParcela(parcela.Valor, semDocumento: false,
                documento.ValorParcelado ?? 0m, documento.ValorConvertido ?? 0m);
        }

        foreach (var item in documento.ItensFinanceiros)
        {
            var gravado = item.IdDoctoItemFinanceiro != 0
                && persistido?.ItensFinanceiros.Any(i => i.IdDoctoItemFinanceiro == item.IdDoctoItemFinanceiro) == true;
            if (!gravado)
                item.IdDoctoItemFinanceiro = await geradorSequencial.ProximoAsync(NomeSequencialItemFinanceiro, SequencialTipo.Filial, cancellationToken);

            item.IdDocumento = documento.IdDocumento;
            item.IdFilial = documento.IdFilial;
        }

        foreach (var tributo in documento.Tributos)
        {
            tributo.IdDocumento = documento.IdDocumento;
            tributo.IdFilial = documento.IdFilial;
        }

        foreach (var comissionado in documento.Comissionados)
        {
            comissionado.IdDocumento = documento.IdDocumento;
            comissionado.IdFilial = documento.IdFilial;
        }

        if (documento.Cartao is { } cartao)
        {
            cartao.IdDocumento = documento.IdDocumento;
            cartao.IdFilial = documento.IdFilial;
        }
    }

    /// <summary>O que a tela não edita vem do documento gravado.</summary>
    private static void PreservarCamposGravados(Documento documento, Documento gravado)
    {
        documento.IdFilial = gravado.IdFilial;
        documento.IdOrigem = gravado.IdOrigem;
        documento.IdProcessoOrigem = gravado.IdProcessoOrigem;
        documento.IdSituacao = gravado.IdSituacao;
        documento.ValorLiquidado = gravado.ValorLiquidado;
        documento.ValorRevertido = gravado.ValorRevertido;
        documento.ValorCancelado = gravado.ValorCancelado;
        documento.IdUsuarioInclusao = gravado.IdUsuarioInclusao;
        documento.DataInclusao = gravado.DataInclusao;
        documento.HoraInclusao = gravado.HoraInclusao;
        documento.DocumentoLiberado = gravado.DocumentoLiberado;
        documento.IdUsuarioLiberacao = gravado.IdUsuarioLiberacao;
        documento.DataLiberacao = gravado.DataLiberacao;
        documento.HoraLiberacao = gravado.HoraLiberacao;
    }

    /// <summary>Na parcela gravada: valores do movimento, aprovação (E14-T06) e boleto/remessa [E14].</summary>
    private static void PreservarCamposGravados(DocumentoParcela parcela, DocumentoParcela gravada)
    {
        parcela.IdSituacao = gravada.IdSituacao;
        parcela.Ativo = gravada.Ativo;
        parcela.TipoRegistro = gravada.TipoRegistro;
        parcela.ValorLiquidado = gravada.ValorLiquidado;
        parcela.ValorRevertido = gravada.ValorRevertido;
        parcela.ValorCancelado = gravada.ValorCancelado;
        parcela.DataUltimaLiquidacao = gravada.DataUltimaLiquidacao;
        parcela.ItemFinanceiro = gravada.ItemFinanceiro;
        parcela.ItemFinanceiroConvertido = gravada.ItemFinanceiroConvertido;
        parcela.IdProgramacaoCobrancaUltimo = gravada.IdProgramacaoCobrancaUltimo;
        parcela.IdUsuarioAprovacao = gravada.IdUsuarioAprovacao;
        parcela.DataAprovacao = gravada.DataAprovacao;
        parcela.HoraAprovacao = gravada.HoraAprovacao;
        parcela.DocumentoAprovado = gravada.DocumentoAprovado;
        parcela.Boleto = gravada.Boleto;
        parcela.NossoNumero = gravada.NossoNumero;
        parcela.NossoNumeroDigito = gravada.NossoNumeroDigito;
        parcela.CodigoBarras = gravada.CodigoBarras;
        parcela.LinhaDigitavel = gravada.LinhaDigitavel;
        parcela.CodigoBarraFormatado = gravada.CodigoBarraFormatado;
        parcela.NossoNumeroFormatado = gravada.NossoNumeroFormatado;
        parcela.AgenciaCodigoCedenteFormatado = gravada.AgenciaCodigoCedenteFormatado;
        parcela.NomeArquivoRemessa = gravada.NomeArquivoRemessa;
        parcela.DataArquivoRemessa = gravada.DataArquivoRemessa;
        parcela.HoraArquivoRemessa = gravada.HoraArquivoRemessa;
        parcela.DataProcessamentoBoleto = gravada.DataProcessamentoBoleto;
        parcela.InstrucaoComplementar = gravada.InstrucaoComplementar;
        parcela.MensagemErroEnvioEmailBoleto = gravada.MensagemErroEnvioEmailBoleto;
        parcela.StatusEnvioEmailBoleto = gravada.StatusEnvioEmailBoleto;
        parcela.NossoNumeroSequencial = gravada.NossoNumeroSequencial;
        parcela.Remessa = gravada.Remessa;
    }

    /// <summary>CALC-E4-01 — Documento.ValorParcelado: valor menos os tributos.</summary>
    /// <summary>
    /// Fidelidade de gravação (E4-T08b): no legado essas colunas são <c>double</c> no Gentle, então um valor não
    /// informado — ou lido NULL — é gravado como 0, nunca NULL. A trigger TRGFINDOCUMENTOPARCELA depende disso:
    /// com VALORLIQUIDADO/REVERTIDO/CANCELADO nulos a estatística do cliente recebe valor NULL.
    /// </summary>
    internal static void ZerarValoresNaoInformados(Documento documento)
    {
        documento.ValorLiquidado ??= 0m;
        documento.ValorRevertido ??= 0m;
        documento.ValorCancelado ??= 0m;
        documento.ValorParcelado ??= 0m;
        documento.ValorConvertido ??= 0m;
    }

    /// <inheritdoc cref="ZerarValoresNaoInformados(Documento)"/>
    internal static void ZerarValoresNaoInformados(DocumentoParcela parcela)
    {
        parcela.ValorLiquidado ??= 0m;
        parcela.ValorRevertido ??= 0m;
        parcela.ValorCancelado ??= 0m;
        parcela.ItemFinanceiro ??= 0m;
        parcela.ItemFinanceiroConvertido ??= 0m;
    }

    private static decimal ValorParcelado(Documento documento)
        => CalculoDocumentoFinanceiro.ValorParcelado(documento.Valor, documento.Tributos.Select(t => t.Valor));

    // ---- E4-T07a2 — valores padrão da edição (os setters do legado, chamados pela tela) ----------------

    /// <summary>API: operação sem o registro do tipo do documento (no legado, OperacaoPadrao nulo → erro genérico).</summary>
    public const string MsgOperacaoSemConfiguracao = "A operação '{0}' não tem a configuração do tipo do documento.";

    /// <summary>
    /// OP-E4-14 — Documento.SetDefaultAcao: parâmetro AcaoPadraoDoctoFinanceiro (ValorEnumerado); sem valor, Receber.
    /// ParametroValor.GetEnumerator compara o texto gravado com os NOMES do enum, sem diferenciar maiúsculas; o que
    /// não casa vale 0 (o banco de dev guarda o rótulo "A Receber", que não casa → Receber).
    /// <para>
    /// O parâmetro é do nível Perfil (GLOPARAMETRO.IDTIPOPARAMETRO = 161), que o ParametroRepository ainda não suporta
    /// (adiado em 2026-10-21; o contexto não tem o perfil). Decisão do usuário (2026-12-25, E4-T08a): até o nível
    /// Perfil existir, não lê o parâmetro e aplica Receber — o padrão do legado sem valor. Pendência registrada.
    /// </para>
    /// </summary>
    public Task<Result<Documento>> AplicarAcaoPadraoAsync(Documento documento, CancellationToken cancellationToken = default)
        => DefinirPagarReceberAsync(documento, AcaoPadrao(valorParametro: null), cancellationToken);

    /// <summary>A ação pelo valor do parâmetro (quando o nível Perfil existir): pelo nome do enum; senão Receber.</summary>
    public static PagarReceberTipo AcaoPadrao(string? valorParametro)
    {
        var padrao = ValorEnumerado<PagarReceberTipo>(valorParametro);
        return padrao != 0 ? padrao : PagarReceberTipo.Receber;
    }

    /// <summary>ParametroValor.GetEnumerator — pelo nome do membro (sem diferenciar maiúsculas); senão 0.</summary>
    public static TEnum ValorEnumerado<TEnum>(string? valor) where TEnum : struct, Enum
    {
        foreach (var nome in Enum.GetNames<TEnum>())
        {
            if (string.Equals(nome, valor, StringComparison.OrdinalIgnoreCase))
                return Enum.Parse<TEnum>(nome);
        }

        return default;
    }

    /// <summary>
    /// PagarReceber.set (DocumentoFinanceiroBase:889-908): limpa a entidade, aplica a operação padrão do tipo
    /// (CarregarOperacaoDefault:563-576 — operação do parâmetro, comissionado padrão e item da taxa do cartão,
    /// OP-E4-09) e revalida o número do documento (VAL-E1-06).
    /// </summary>
    public async Task<Result<Documento>> DefinirPagarReceberAsync(Documento documento, PagarReceberTipo tipo, CancellationToken cancellationToken = default)
    {
        PrepararEdicao(documento);
        if (documento.PagarReceber == tipo)
            return Result<Documento>.Ok(documento);

        documento.PagarReceber = tipo;
        if (documento.IdEntidade > 0)
        {
            var entidade = await DefinirEntidadeAsync(documento, 0, cancellationToken);
            if (!entidade.IsSuccess)
                return entidade;
        }

        var parametro = tipo switch
        {
            PagarReceberTipo.Receber => ParametroOperacaoReceber,
            PagarReceberTipo.Pagar => ParametroOperacaoPagar,
            _ when tipo > 0 => ParametroOperacaoMovimentoCartao,
            _ => ParametroOperacaoReceber,
        };

        var operacao = await DefinirOperacaoAsync(documento, await ParametroIntAsync(parametro, cancellationToken), cancellationToken);
        if (!operacao.IsSuccess)
            return operacao;

        await CarregarComissionadoPadraoAsync(documento, cancellationToken);
        await CarregaItemFinanceiroOperacaoAsync(documento, cancellationToken);
        return Resultado(documento, await ValidarNumeroDocumentoAsync(documento, cancellationToken));
    }

    /// <summary>
    /// IdEntidade.set → CarregarComplementoEntidade (OP-E4-07): documento novo e com entidade — condição de
    /// pagamento padrão da entidade (ou o portador padrão), VAL-E1-06, itens financeiros padrão (OP-E4-08, só
    /// origem Documento) e comissionado padrão do cliente.
    /// </summary>
    public async Task<Result<Documento>> DefinirEntidadeAsync(Documento documento, int idEntidade, CancellationToken cancellationToken = default)
    {
        PrepararEdicao(documento);
        if (documento.IdEntidade == idEntidade)
            return Result<Documento>.Ok(documento);

        documento.IdEntidade = idEntidade;
        if (Persistido(documento) || idEntidade == 0)
            return Result<Documento>.Ok(documento);

        await CarregarCondicaoPagamentoDefaultAsync(documento, cancellationToken);
        var numero = await ValidarNumeroDocumentoAsync(documento, cancellationToken);
        if (!numero.IsValid)
            return Result<Documento>.Fail([.. numero.Errors]);

        if (documento.IdProcessoOrigem == ProcessoOrigem.Documento)
            await CarregarItensFinanceirosPadraoAsync(documento, cancellationToken);

        await CarregarComissionadoPadraoAsync(documento, cancellationToken);
        return Result<Documento>.Ok(documento);
    }

    /// <summary>
    /// IdOperacao.set (DocumentoFinanceiroBase:650-676 + Documento:1160-1171): troca de operação — VAL-E1-01 (inválida
    /// fica 0), Documento.ValidarOperacao (limpa os itens financeiros; VAL-E4-14 sobre a lista já vazia não recusa),
    /// OP-E1-07 e, mesmo sem troca, os padrões da operação (OP-E4-05).
    /// </summary>
    public async Task<Result<Documento>> DefinirOperacaoAsync(Documento documento, int idOperacao, CancellationToken cancellationToken = default)
    {
        PrepararEdicao(documento);
        if (documento.IdOperacao != idOperacao)
        {
            documento.IdOperacao = idOperacao;
            var valida = await ValidarOperacaoAsync(documento, cancellationToken);
            if (!valida.IsValid)
            {
                documento.IdOperacao = 0;
                return Result<Documento>.Fail([.. valida.Errors]);
            }

            documento.LimparItensFinanceiros();
            var aplicada = await AplicarOperacaoAsync(documento, idOperacao, cancellationToken);
            if (!aplicada.IsSuccess)
                return aplicada;
        }

        return await CarregarDefaultOperacaoAsync(documento, cancellationToken);
    }

    /// <summary>
    /// OP-E1-07 — DocumentoFinanceiroBase.AplicarOperacao:388-418: histórico padrão da operação, forma de cobrança
    /// zerada (no movimento de cartão, a do parâmetro FormaCobrancaGeracaoDoctoMovCartao), tipo de documento da
    /// operação (IdTipoDocumento.set: VAL-E1-07 e VAL-E1-06). Em erro zera operação, histórico e tipo de
    /// documento, como o catch do legado. RateioMovto.Limpar: o rateio é do MOD-02 (a gravação recusa).
    /// </summary>
    protected override async Task<Result<Documento>> AplicarOperacaoAsync(Documento documento, int idOperacao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(documento);
        if (idOperacao == 0)
            return Result<Documento>.Ok(documento);

        var operacao = await cadastro.ObterOperacaoAsync(idOperacao, cancellationToken);
        var padrao = operacao is null ? null
            : await cadastro.ObterOperacaoPadraoAsync(idOperacao, (OperacaoTipo)operacao.IdTipoOperacao, cancellationToken);
        if (padrao is null)
            return DesfazerOperacao(documento, new ValidationError("IdOperacao", string.Format(PtBr, MsgOperacaoSemConfiguracao, idOperacao)));

        if (padrao.IdHistoricoPadrao is not null)
            documento.Historico = padrao.TextoHistoricoPadrao ?? string.Empty;

        documento.IdFormaCobranca = 0;
        await parcelas.PropagarFormaCobrancaAsync(documento, 0, cancellationToken);
        if (documento.PagarReceber == PagarReceberTipo.MovimentoCartao)
        {
            documento.IdFormaCobranca = await ParametroIntAsync(ParametroFormaCobrancaMovCartao, cancellationToken);
            await parcelas.PropagarFormaCobrancaAsync(documento, documento.IdFormaCobranca, cancellationToken);
        }

        if (padrao.IdTipoDocumento is int idTipoDocumento && documento.IdTipoDocumento != idTipoDocumento)
        {
            documento.IdTipoDocumento = idTipoDocumento;
            foreach (var validacao in new Func<Task<ValidationResult>>[]
                     {
                         () => ValidarTipoDocumentoAsync(documento, cancellationToken),
                         () => ValidarNumeroDocumentoAsync(documento, cancellationToken),
                     })
            {
                var r = await validacao();
                if (!r.IsValid)
                    return DesfazerOperacao(documento, [.. r.Errors]);
            }
        }

        return Result<Documento>.Ok(documento);
    }

    private static Result<Documento> DesfazerOperacao(Documento documento, params ValidationError[] erros)
    {
        documento.IdOperacao = 0;
        documento.Historico = string.Empty;
        documento.IdTipoDocumento = 0;
        return Result<Documento>.Fail(erros);
    }

    /// <summary>
    /// OP-E4-05 — Documento.CarregarDefaultOperacao:1051-1080: fora do movimento de cartão, os tributos da operação
    /// (se houver) substituem a lista — cada um com a base no valor do documento, a classe do tributo na filial e
    /// a alíquota vigente — e o documento é recalculado (TributosAlterados). A regra de rateio da operação é do
    /// rateio do MOD-02: a gravação recusa (RateioDocumentoPendente).
    /// </summary>
    private async Task<Result<Documento>> CarregarDefaultOperacaoAsync(Documento documento, CancellationToken cancellationToken)
    {
        if (documento.IdOperacao == 0 || documento.PagarReceber == PagarReceberTipo.MovimentoCartao)
            return Result<Documento>.Ok(documento);

        var tributos = await cadastro.ListarTributosOperacaoAsync(documento.IdOperacao, cancellationToken);
        if (tributos.Count == 0)
            return Result<Documento>.Ok(documento);

        foreach (var existente in documento.Tributos.ToList())
            documento.RemoverTributo(existente);

        foreach (var idTributo in tributos)
        {
            var tributo = NovoTributo(documento);
            documento.AdicionarTributo(tributo);
            var info = await cadastro.ObterTributoAsync(idTributo, DateTime.Today, cancellationToken);
            if (info is null)
                continue;

            var aplicado = AplicarTributo(tributo, info);
            if (!aplicado.IsValid)
                return Result<Documento>.Fail([.. aplicado.Errors]);
        }

        return await TributosAlteradosAsync(documento, cancellationToken);
    }

    /// <summary>
    /// OP-E4-15 — DocumentoTributoLista.Add (base = valor do documento) + DocumentoTributo.IdTributo.set (OP-E4-04).
    /// Tributo inexistente fica no documento sem percentual, como no legado (a FK recusa ao gravar).
    /// </summary>
    public async Task<Result<Documento>> AdicionarTributoAsync(Documento documento, int idTributo, CancellationToken cancellationToken = default)
    {
        PrepararEdicao(documento);
        var tributo = NovoTributo(documento);
        documento.AdicionarTributo(tributo);
        tributo.IdTributo = idTributo;

        var info = await cadastro.ObterTributoAsync(idTributo, DateTime.Today, cancellationToken);
        if (info is not null)
        {
            var aplicado = AplicarTributo(tributo, info);
            if (!aplicado.IsValid)
            {
                documento.RemoverTributo(tributo);
                return Result<Documento>.Fail([.. aplicado.Errors]);
            }
        }

        return await TributosAlteradosAsync(documento, cancellationToken);
    }

    /// <summary>
    /// E4-T09a2 — incluir um item financeiro na grade (gridItemFin do FDocumento): DoctoItemFinanceiro.IdItemFinanceiro.set
    /// valida o item único (ValidarItemUnico:118-127, VAL-E4-19) e a operação (ItemFinanceiroBase.ValidarItemFinanceiro:213-228,
    /// ItemFinanceiroOperacaoException) e copia os valores do cadastro (SetarInfoItemFinanceiro). Diferente da carga dos
    /// itens padrão, que descarta em silêncio, a inclusão pelo usuário recusa com a mensagem.
    /// </summary>
    public async Task<Result<Documento>> AdicionarItemFinanceiroAsync(Documento documento, int idItemFinanceiro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documento);
        if (documento.ItensFinanceiros.Any(i => i.IdItemFinanceiro == idItemFinanceiro))
            return Result<Documento>.Fail(new ValidationError("IdItemFinanceiro", DocumentoValidador.MsgItemFinanceiroJaInformado));

        var item = await cadastro.ObterItemFinanceiroAsync(idItemFinanceiro, cancellationToken);
        if (item is null)
            return Result<Documento>.Fail(new ValidationError("IdItemFinanceiro",
                string.Format(PtBr, MsgItemFinanceiroInexistente, idItemFinanceiro)));
        if (documento.IdOperacao != 0 && !await ItemAceitaOperacaoAsync(idItemFinanceiro, documento.IdOperacao, cancellationToken))
            return Result<Documento>.Fail(new ValidationError("IdItemFinanceiro",
                string.Format(PtBr, MsgItemOperacao, idItemFinanceiro, documento.IdOperacao)));

        await CarregarItemFinanceiroAsync(documento, item, cancellationToken);
        return Result<Documento>.Ok(documento);
    }

    /// <summary>E4-T09a2 — remover um item financeiro da grade.</summary>
    public Result<Documento> RemoverItemFinanceiro(Documento documento, DoctoItemFinanceiro item)
    {
        ArgumentNullException.ThrowIfNull(documento);
        documento.RemoverItemFinanceiro(item);
        return Result<Documento>.Ok(documento);
    }

    /// <summary>OP-E4-04 — remover um tributo (ListChanged ItemDeleted → TributosAlterados).</summary>
    public async Task<Result<Documento>> RemoverTributoAsync(Documento documento, DocumentoTributo tributo, CancellationToken cancellationToken = default)
    {
        PrepararEdicao(documento);
        documento.RemoverTributo(tributo);
        return await TributosAlteradosAsync(documento, cancellationToken);
    }

    /// <summary>OP-E4-04 — DocumentoTributo.Percentual.set: faixa 0..100, valor recalculado (CALC-E4-04).</summary>
    public async Task<Result<Documento>> DefinirPercentualTributoAsync(Documento documento, DocumentoTributo tributo, decimal percentual,
        CancellationToken cancellationToken = default)
    {
        PrepararEdicao(documento);
        if (tributo.Percentual == percentual)
            return Result<Documento>.Ok(documento);

        var definido = DefinirPercentual(tributo, percentual);
        return definido.IsValid ? await TributosAlteradosAsync(documento, cancellationToken) : Result<Documento>.Fail([.. definido.Errors]);
    }

    /// <summary>OP-E4-04 — DocumentoTributo.Valor.set: percentual recalculado (CALC-E4-04).</summary>
    public async Task<Result<Documento>> DefinirValorTributoAsync(Documento documento, DocumentoTributo tributo, decimal valor,
        CancellationToken cancellationToken = default)
    {
        PrepararEdicao(documento);
        if (tributo.Valor == valor)
            return Result<Documento>.Ok(documento);

        tributo.Valor = valor;
        tributo.Percentual = CalculoDocumentoFinanceiro.PercentualTributo(tributo.BaseCalculo, valor, tributo.Percentual);
        return await TributosAlteradosAsync(documento, cancellationToken);
    }

    /// <summary>
    /// OP-E4-15 — Valor.set (DocumentoFinanceiroBase:805-821): recalcula os tributos (RecalcularTributoRateio) e
    /// as parcelas (AplicarCondicaoPagamento(false)).
    /// </summary>
    public async Task<Result<Documento>> DefinirValorAsync(Documento documento, decimal valor, CancellationToken cancellationToken = default)
    {
        PrepararEdicao(documento);
        if (documento.Valor == valor)
            return Result<Documento>.Ok(documento);

        documento.Valor = valor;
        await RecalcularTributoRateioAsync(documento, cancellationToken);
        return await AplicarCondicaoPagamentoAsync(documento, false, cancellationToken);
    }

    /// <summary>
    /// OP-E4-15 — DoctoItemFinanceiroLista (AposAlterarValorItemFinanceiro): no movimento de cartão, o valor do
    /// item da taxa da operação vai para a taxa do cartão. A tela chama depois de alterar o valor do item.
    /// </summary>
    public async Task<Result<Documento>> SincronizarTaxaCartaoAsync(Documento documento, DoctoItemFinanceiro item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documento);
        ArgumentNullException.ThrowIfNull(item);
        if (documento.PagarReceber != PagarReceberTipo.MovimentoCartao || documento.Cartao is null || documento.IdOperacao == 0)
            return Result<Documento>.Ok(documento);

        var padrao = await cadastro.ObterOperacaoPadraoAsync(documento.IdOperacao, OperacaoTipo.MovimentoCartao, cancellationToken);
        if (padrao?.IdItemFinanceiro == item.IdItemFinanceiro)
            documento.Cartao.Taxa = item.Valor;

        return Result<Documento>.Ok(documento);
    }

    /// <summary>
    /// OP-E4-04 — Documento.TributosAlterados:619-625: com condição, recalcula as parcelas; depois o rateio dos
    /// tributos (AplicarRateioTributos:526-614): sem rateio por classe, RecalcularTributoRateio; com classe, a regra
    /// é do rateio do MOD-02 (porta pendente — recusa quando há tributos, VAL-E4-13/16).
    /// </summary>
    private async Task<Result<Documento>> TributosAlteradosAsync(Documento documento, CancellationToken cancellationToken)
    {
        if (documento.IdCondicaoPagamento != 0)
        {
            var aplicada = await AplicarCondicaoPagamentoAsync(documento, false, cancellationToken);
            if (!aplicada.IsSuccess)
                return aplicada;
        }

        var classes = await rateioTributo.ValidarClassesAsync(documento, cancellationToken);
        if (!classes.IsValid)
            return Result<Documento>.Fail([.. classes.Errors]);

        await RecalcularTributoRateioAsync(documento, cancellationToken);
        return Result<Documento>.Ok(documento);
    }

    /// <summary>
    /// Documento.RecalcularTributoRateio:840-847: cada tributo com a base no valor do documento (SetBaseCalculo,
    /// CALC-E4-04). ReaplicarPercentuaisRateio: o rateio é do MOD-02.
    /// </summary>
    protected override Task RecalcularTributoRateioAsync(Documento documento, CancellationToken cancellationToken)
    {
        foreach (var tributo in documento.Tributos)
        {
            tributo.BaseCalculo = documento.Valor;
            tributo.Valor = CalculoDocumentoFinanceiro.ValorTributo(tributo.BaseCalculo, tributo.Percentual);
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Documento.CarregarComissionadoPadrao:852-871: limpa os comissionados; documento novo, a receber e com
    /// entidade recebe o comissionado do cliente na filial com o percentual do cadastro. Sem comissionado (ou sem o
    /// cadastro dele na filial, que no legado cai no catch) não carrega nada.
    /// </summary>
    protected override async Task CarregarComissionadoPadraoAsync(Documento documento, CancellationToken cancellationToken)
    {
        foreach (var existente in documento.Comissionados.ToList())
            documento.RemoverComissionado(existente);

        if (Persistido(documento) || documento.IdEntidade == 0 || documento.PagarReceber != PagarReceberTipo.Receber)
            return;

        var padrao = await cadastro.ObterComissionadoPadraoAsync(documento.IdEntidade, cancellationToken);
        if (padrao is null)
            return;

        documento.AdicionarComissionado(new DocumentoComissionado
        {
            IdDocumento = documento.IdDocumento,
            IdFilial = documento.IdFilial,
            IdComissionado = padrao.IdComissionado,
            Percentual = padrao.Percentual ?? 0m,
        });
    }

    /// <summary>OP-E4-09 — Documento.CarregaItemFinanceiroOperacao:876-889: o item da taxa do cartão da operação.</summary>
    protected override async Task CarregaItemFinanceiroOperacaoAsync(Documento documento, CancellationToken cancellationToken)
    {
        if (documento.PagarReceber != PagarReceberTipo.MovimentoCartao || documento.IdOperacao == 0)
            return;

        var item = await cadastro.ObterItemTaxaCartaoAsync(documento.IdOperacao, cancellationToken);
        if (item is not null)
            await CarregarItemFinanceiroAsync(documento, item, cancellationToken);
    }

    /// <summary>
    /// DocumentoFinanceiroBase.CarregarCondicaoPagamentoDefault (original do .rar, 450-495): a pagar, a condição do
    /// fornecedor; a receber, a do ClienteEmpresa da empresa. Com condição, aplica-a (IdCondicaoPagamento.set —
    /// erro não sobe: TratarErro sem relançar); sem condição, o portador padrão; registro inexistente (no legado o
    /// Factory.Retornar lança e cai no catch) não aplica nada. Movimento de cartão só recebe o portador padrão.
    /// </summary>
    private async Task CarregarCondicaoPagamentoDefaultAsync(Documento documento, CancellationToken cancellationToken)
    {
        var aplicarPortador = true;
        if (documento.PagarReceber != PagarReceberTipo.MovimentoCartao)
        {
            var padrao = await cadastro.ObterCondicaoPagamentoPadraoAsync(documento.IdEntidade, documento.PagarReceber, cancellationToken);
            if (padrao is null)
            {
                aplicarPortador = false;
            }
            else if (padrao.IdCondicaoPagamento is int idCondicao)
            {
                await DefinirCondicaoPagamentoAsync(documento, idCondicao, cancellationToken: cancellationToken);
                aplicarPortador = false;
            }
        }

        if (aplicarPortador)
            DefinirPortador(documento, await PortadorPadraoAsync(documento, cancellationToken));
    }

    /// <summary>
    /// DocumentoTributo.IdTributo.set → ValidarTributo:78-105: percentual zerado, classe do tributo na filial; sem
    /// regra, a alíquota vigente (Percentual.set). VAL-E4-16 fica na porta do rateio (TributosAlterados).
    /// </summary>
    private static ValidationResult AplicarTributo(DocumentoTributo tributo, TributoInfo info)
    {
        tributo.IdTributo = info.IdTributo;
        tributo.Percentual = 0m;
        tributo.IdClasse = info.IdClasse;
        if (info.PossuiRegra || info.Aliquota is not decimal aliquota)
            return ValidationResult.Ok();

        return DefinirPercentual(tributo, aliquota);
    }

    /// <summary>DocumentoTributo.Percentual.set:234-245 — mesma faixa e o valor pela base (CALC-E4-04).</summary>
    private static ValidationResult DefinirPercentual(DocumentoTributo tributo, decimal percentual)
    {
        if (tributo.Percentual == percentual)
            return ValidationResult.Ok();
        if (!CalculoDocumentoFinanceiro.PercentualTributoNaFaixa(percentual))
            return Falha("Percentual", DocumentoValidador.MsgValorForaFaixa);

        tributo.Percentual = percentual;
        tributo.Valor = CalculoDocumentoFinanceiro.ValorTributo(tributo.BaseCalculo, percentual);
        return ValidationResult.Ok();
    }

    /// <summary>DocumentoTributoLista.AddTributo/Add: a base do tributo novo é o valor do documento.</summary>
    private static DocumentoTributo NovoTributo(Documento documento) => new()
    {
        IdDocumento = documento.IdDocumento,
        IdFilial = documento.IdFilial,
        BaseCalculo = documento.Valor,
        Valor = CalculoDocumentoFinanceiro.ValorTributo(documento.Valor, 0m),
    };

    /// <summary>O documento da tela é gerado por ele mesmo (ObjectGenerator — processo Documento), como na gravação.</summary>
    private static void PrepararEdicao(Documento documento)
    {
        ArgumentNullException.ThrowIfNull(documento);
        documento.IdProcessoOrigem ??= ProcessoOrigem.Documento;
    }

    private static Result<Documento> Resultado(Documento documento, ValidationResult validacao)
        => validacao.IsValid ? Result<Documento>.Ok(documento) : Result<Documento>.Fail([.. validacao.Errors]);

    // ---- Exclusão e cancelamento (E4-T07b) -------------------------------------------------------------

    /// <summary>OP-E1-02 / OP-E4-02 — exclusão pela tela (ValidarProcessoOrigem ligado, o padrão do legado).</summary>
    public override Task<Result<Documento>> ExcluirAsync(Documento documento, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(documento);
        return ExcluirAsync(documento.IdDocumento, validarProcessoOrigem: true, cancellationToken);
    }

    /// <summary>
    /// OP-E4-02 — Documento.ExecutarExcluir dentro da transação aberta pelo handler: ValidarExclusao (VAL-E4-10..12,
    /// mais o cancelamento gravado — decisão do usuário 2026-12-24) → comissão (OP-E4-13) e rateio: portas
    /// pendentes → base.ExecutarExcluir (listas + FINDOCUMENTO; uma parcela por comando).
    /// </summary>
    /// <param name="validarProcessoOrigem">Documento.ValidarProcessoOrigem — o RemoverDocumento (E7) desliga.</param>
    public async Task<Result<Documento>> ExcluirAsync(int idDocumento, bool validarProcessoOrigem, CancellationToken cancellationToken = default)
    {
        var persistido = await documentoRepository.ObterCompletoAsync(idDocumento, contexto.IdFilial, cancellationToken);
        if (persistido is null)
            return Result<Documento>.Fail(new ValidationError("IdDocumento", MsgNaoEncontrado));

        var possuiMovimento = await documentoRepository.PossuiMovimentoAsync(idDocumento, contexto.IdFilial, cancellationToken);
        var possuiCancelamento = await documentoRepository.PossuiCancelamentoAsync(idDocumento, contexto.IdFilial, cancellationToken);
        var rotulo = persistido.IdSituacao == SituacaoDocumento.Aberto
            ? null
            : await cadastro.ObterRotuloEnumeradoAsync((int)persistido.IdSituacao, cancellationToken);

        var validacao = DocumentoValidador.ValidarExclusao(persistido, possuiMovimento, rotulo, validarProcessoOrigem,
            possuiCancelamento: possuiCancelamento);
        if (!validacao.IsValid)
            return Result<Documento>.Fail([.. validacao.Errors]);

        foreach (var pendencia in new[]
        {
            await comissaoGravacao.ValidarExclusaoAsync(persistido, cancellationToken),
            await rateioDocumento.ValidarExclusaoAsync(persistido, cancellationToken),
        })
        {
            if (!pendencia.IsValid)
                return Result<Documento>.Fail([.. pendencia.Errors]);
        }

        await documentoRepository.ExcluirAsync(persistido, cancellationToken);
        return Result<Documento>.Ok(persistido);
    }

    /// <summary>
    /// OP-E4-10 — Documento.PersistirCancelamentoDocumento dentro da transação aberta pelo handler, sem gerador
    /// (a tela de cancelamento): por parcela marcada, situação Cancelado (Liquidado se já tinha liquidação) e
    /// cancelado += pendente (CALC-E4-09); no documento, cancelado += total e a situação pelo pendente DEPOIS do
    /// cancelamento (DÚVIDA-E4-11 — decisão do usuário 2026-12-24); FINDOCTOCANCELADO com origem = o próprio
    /// cancelamento e processo CancelamentoDocumentoFinanceiro (DÚVIDA-E4-3) e as parcelas com o pendente
    /// cancelado. Contrapartida do rateio e comissão cancelada (CancelarComissaoRateio): portas pendentes.
    /// </summary>
    /// <param name="idParcelas">As parcelas marcadas (IdDocumentoParcela).</param>
    public async Task<Result<DoctoCancelado>> CancelarAsync(int idDocumento, IReadOnlyCollection<int> idParcelas, string motivo,
        DateTime dataMovimento, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(idParcelas);

        var persistido = await documentoRepository.ObterCompletoAsync(idDocumento, contexto.IdFilial, cancellationToken);
        if (persistido is null)
            return Result<DoctoCancelado>.Fail(new ValidationError("IdDocumento", MsgNaoEncontrado));

        if (idParcelas.Count == 0)
            return Result<DoctoCancelado>.Fail(new ValidationError("Parcelas", MsgCancelamentoSemParcelas));

        var estranha = idParcelas.FirstOrDefault(id => persistido.Parcelas.All(p => p.IdDocumentoParcela != id), -1);
        if (estranha != -1)
            return Result<DoctoCancelado>.Fail(new ValidationError("Parcelas", string.Format(PtBr, MsgParcelaNaoEncontrada, estranha)));

        foreach (var pendencia in new[]
        {
            await rateioDocumento.ValidarCancelamentoAsync(persistido, cancellationToken),
            await comissaoGravacao.ValidarCancelamentoAsync(persistido, cancellationToken),
        })
        {
            if (!pendencia.IsValid)
                return Result<DoctoCancelado>.Fail([.. pendencia.Errors]);
        }

        var marcadas = persistido.Parcelas.Where(p => idParcelas.Contains(p.IdDocumentoParcela)).ToList();
        var calculo = CalculoDocumentoFinanceiro.Cancelamento(
            marcadas.Select(p => new CalculoDocumentoFinanceiro.ParcelaCancelamento(p.Valor, p.ValorLiquidado ?? 0m,
                p.ValorCancelado ?? 0m, p.ValorRevertido ?? 0m)),
            persistido.ValorCancelado ?? 0m);

        for (var i = 0; i < marcadas.Count; i++)
        {
            marcadas[i].IdSituacao = calculo.Parcelas[i].Situacao;
            marcadas[i].ValorCancelado = calculo.Parcelas[i].ValorCancelado;
        }

        persistido.ValorCancelado = calculo.ValorCanceladoDocumento;
        var pendente = CalculoDocumentoFinanceiro.ValorPendente(persistido.ValorParcelado ?? 0m, persistido.ValorLiquidado ?? 0m,
            persistido.ValorCancelado ?? 0m, persistido.ValorRevertido ?? 0m);
        persistido.IdSituacao = CalculoDocumentoFinanceiro.SituacaoAposCancelamento(persistido.IdSituacao, pendente);

        // PersistirDoctoCancelado + DoctoCancelado.OnBeforeExecutarPersistir (usuário, data e hora de inclusão).
        var cancelamento = new DoctoCancelado
        {
            IdDoctoCancelado = await geradorSequencial.ProximoAsync(NomeSequencialCancelamento, SequencialTipo.Filial, cancellationToken),
            IdFilial = contexto.IdFilial,
            IdDocumento = persistido.IdDocumento,
            IdUsuario = contexto.IdUsuario,
            Motivo = motivo,
            DataMovto = dataMovimento,
            DataInclusao = DateTime.Today,
            HoraInclusao = DateTime.Now,
            IdProcessoOrigem = ProcessoOrigem.CancelamentoDocumentoFinanceiro,
        };
        cancelamento.IdOrigem = cancelamento.IdDoctoCancelado;   // ObjectGenerator sem gerador: ele mesmo

        for (var i = 0; i < marcadas.Count; i++)
        {
            cancelamento.AdicionarParcela(new DoctoCanceladoParcela
            {
                IdDoctoCanceladoParcela = await geradorSequencial.ProximoAsync(NomeSequencialCancelamentoParcela, SequencialTipo.Filial,
                    cancellationToken),
                IdFilial = contexto.IdFilial,
                IdDoctoCancelado = cancelamento.IdDoctoCancelado,
                IdDocumentoParcela = marcadas[i].IdDocumentoParcela,
                ValorPendente = calculo.Parcelas[i].ValorPendente,   // ValorRateioCancelado = ValorPendente
            });
        }

        await documentoRepository.GravarCancelamentoAsync(persistido, marcadas, cancelamento, cancellationToken);
        return Result<DoctoCancelado>.Ok(cancelamento);
    }

    // ---- Apoio ----------------------------------------------------------------------------------------

    /// <summary>ItemFinanceiroBase.ValidarItemFinanceiro:213-228 — sem operações vinculadas aceita qualquer uma.</summary>
    private async Task<bool> ItemAceitaOperacaoAsync(int idItemFinanceiro, int idOperacao, CancellationToken cancellationToken)
    {
        var operacoes = await cadastro.ListarOperacoesDoItemAsync(idItemFinanceiro, cancellationToken);
        return ItemFinanceiroValidador.AceitaOperacao(operacoes, idOperacao);
    }

    /// <summary>IsPersisted — o IdDocumento só existe depois de gravado (GeradorSequencialService).</summary>
    private static bool Persistido(Documento documento) => documento.IdDocumento != 0;

    private async Task<bool> ParametroLigadoAsync(string nome, CancellationToken cancellationToken)
    {
        var valor = await parametroRepository.GetParametroValorAsync(nome, contexto.IdEmpresa, contexto.IdFilial, cancellationToken);
        return bool.TryParse(valor, out var ligado) && ligado;
    }

    private async Task<int> ParametroIntAsync(string nome, CancellationToken cancellationToken)
    {
        var valor = await parametroRepository.GetParametroValorAsync(nome, contexto.IdEmpresa, contexto.IdFilial, cancellationToken);
        return int.TryParse(valor, out var numero) ? numero : 0;
    }

    private static ValidationResult Falha(string campo, string mensagem) => ValidationResult.Fail(new ValidationError(campo, mensagem));
}
