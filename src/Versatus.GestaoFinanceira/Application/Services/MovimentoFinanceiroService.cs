using System.Globalization;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.Framework.Context;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Domain.Bancos;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Application.Services;

/// <summary>Como o movimento chega para validar (o que no legado é estado do objeto, não coluna).</summary>
/// <param name="Persistido">IsPersisted — o movimento já está gravado (alteração).</param>
/// <param name="TipoTransferencia">MovimentoFinanceiro.TipoTransferencia (só na transferência entre contas, E5-T01c).</param>
/// <param name="RateioInformado">Se o rateio do movimento veio preenchido (VAL-E5-20, porta pendente).</param>
public sealed record OpcoesValidacaoMovimento(bool Persistido = false, TransferenciaTipo? TipoTransferencia = null, bool RateioInformado = false);

/// <summary>VAL-E5-26 — resultado de ValidarValorMovto: <c>Permite</c> falso pede confirmação na tela, com o saldo.</summary>
public sealed record VerificacaoSaldoDinheiro(bool Permite, decimal? SaldoDinheiro);

/// <summary>
/// Núcleo do movimento do caixa/banco (E5-T04b1). Origem (legado): <c>gestao.financeira/MovimentoFinanceiro.cs</c> —
/// <c>Validate</c> (528-566) e os setters que validam (<c>Valor</c> 1205-1220, <c>IdOperacao</c> 1002-1018,
/// <c>IdNatureza</c> 1359-1372, <c>IdNaturezaEntidade</c> 1395-1407), <c>ValidarExclusaoMovtoFinanceiro</c> (375-440),
/// <c>ValidarValorMovto</c> (2005-2021), os valores padrão (<c>LimparOperacao</c> 913-942, <c>CarregarComplementoOperacao</c>
/// 844-858, <c>LimparEntidadeMovto</c> 886-893, <c>AmbienteAssimilado</c> 139-152), <c>OnBeforeExecutarPersistir</c>
/// (157-181) com <c>HistoricoValor</c> (2070-2102) e <c>MovimentoFinanceiroUpdate</c> (OP-E5-08).
/// Matriz: VAL-E5-01..26, OP-E5-05, 06, 08. A gravação, a exclusão e a conciliação em si são os handlers da E5-T06.
/// </summary>
public class MovimentoFinanceiroService(
    IMovimentoFinanceiroRepository repository,
    ICaixaBancoRepository caixaBancoRepository,
    IContaBancariaRepository contaBancariaRepository,
    ICaixaBancoService caixaBancoService,
    IPeriodosAbertosService periodosAbertos,
    IDominioRepository dominioRepository,
    IDataBloqueioPorta dataBloqueio,
    IMovimentoCadastroConsulta cadastro,
    ICadastroDocumentoConsulta cadastroDocumento,
    IRateioMovimentoPorta rateio,
    IParametroRepository parametroRepository,
    IContextoExecucao contexto)
{
    public const string ParametroSugerirDataAtual = "SugerirDataAtual";
    public const string ParametroPermiteAlterarCaixaConferido = "PermiteAlterarCaixaConferido";
    public const string ParametroVinculaCaixaBancoUsuario = "VinculaCaixaBancoUsuario";
    public const string ParametroValidarNaturezaMovtoEntidade = "ValidarNaturezaMovtoEntidade";
    public const string RotuloDataBloqueio = "movimento";

    // ObjetoNegocioMensagem (geral/ControleErro.cs) — DescricaoMensagem.
    public const string MsgCaixaBancoNaoInformado = "Caixa ou Banco não informados.";                                            // VAL-E5-04, 19
    public const string MsgOperacaoNaoInformada = "Operação não informada.";                                                      // VAL-E5-05
    public const string MsgOperacaoInvalida = "A operação '{0}' é inválida, deve ser informado operação do tipo '{1}'.";          // VAL-E5-19

    // MovimentoFinanceiroLanguage (2121-2131) e textos fixos do MovimentoFinanceiro.cs.
    public const string MsgSemFormaDinheiro =
        "Para trabalhar com domínio financeiro, o caixa '({0})' deve possuir uma forma de pagamento 'Dinheiro' cadastrado.";      // VAL-E5-02
    public const string MsgCaixaDoPeriodo =
        "Caixa inválido.\r\n\r\nDeve ser informado somente o caixa '({0})' configurado para o usuário logado '{1}' Verifique.";   // VAL-E5-03
    public const string MsgCaixaConferido = "O saldo do {0} para a data '{1}' já foi conferido.";                                 // VAL-E5-07
    public const string MsgTipoOperacao = "A operação informada deve ser do tipo '{0}' {1}";                                      // VAL-E5-08
    public const string MsgNaTransferencia = "na transferência de '{0}'.";
    public const string MsgChequeSoPelaOrigem =
        "Se a intenção é:\r\n\nLançar um cheque recebido, então utilizar no menu a opção: Cheque Recebido ou Movimento Cheque Recebido\r\n"
        + "Lançar um cheque emitido, então utilizar no menu a opção: Cheque Emitido ou Movimento Cheque Emitido\r\n"
        + "Caso contrário, rever a operação adequada ao lançamento.";                                                             // VAL-E5-09
    public const string MsgOperacaoDeInvestimento =
        "Para conta bancária do tipo '{0}', a operação ({1}) informada é inválida,\r\npois esta operação é específica para conta investimento."; // VAL-E5-10
    public const string MsgContaInvestimentoSemOperacao =
        "Para conta bancária do tipo '{0}', deve ser informada uma operação configurada para conta de investimento.";             // VAL-E5-11
    public const string MsgInvestimentoSemMovtoEntidade =
        "Para conta bancária do tipo '{0}', deve ser DESMARCADO a opção para gerar movimento de entidade.";                        // VAL-E5-12
    public const string MsgTipoEntidadeObrigatorio = "Para lançar movimento de entidade, deve ser informado o tipo da entidade.";       // VAL-E5-13
    public const string MsgNaturezaEntidadeObrigatoria = "Para lançar movimento de entidade, deve ser informado a natureza da entidade."; // VAL-E5-14
    public const string MsgEntidadeObrigatoria = "Para lançar movimento de entidade, deve ser informado a entidade";                   // VAL-E5-15 (sem ponto)
    public const string MsgTipoEntidadeNaoConfigurado =
        "Para lançar movimento de entidade, o tipo da entidade '{0}' selecionado\r\ndeve estar configurado para a entidade ({1}) informada."; // VAL-E5-16
    public const string MsgNaturezasIguais = "O tipo da natureza da operação e da entidade devem ser diferentes.";               // VAL-E5-18
    public const string MsgNaoExcluiConferido = "Este lançamento não pode ser excluído.\r\n{0}";                                  // VAL-E5-21
    public const string MsgNaoExcluiOrigem = "Este lançamento não pode ser excluído, pois a sua origem pertence a outro processo."; // VAL-E5-22
    public const string MsgNaoExcluiTransacaoFilial =
        "Este lançamento não pode ser excluído, pois pertence a uma transação entre filiais [ID: {0}].";                           // VAL-E5-23
    public const string MsgNaoExcluiPeriodoFechado = "Este lançamento não pode ser excluído, pois o período logado '{0}' está fechado."; // VAL-E5-24
    public const string MsgNaoExcluiOutroPeriodo = "Este lançamento não pode ser excluído, pois pertence a outro período '{0}'.";   // VAL-E5-25

    /// <summary>Sem texto no legado (Operacao.Retornar de id inexistente falha) — mensagem nova.</summary>
    public const string MsgOperacaoNaoEncontrada = "Operação não encontrada.";

    /// <summary>Sem texto no legado (MovimentoFinanceiroUpdate atualiza pelo id) — mensagem nova.</summary>
    public const string MsgNaoEncontrado = "Movimento financeiro não encontrado.";

    // Travas do lançamento manual (FMovimentoCaixaBanco.BinderEnableChanging 1548-1595): sem texto no legado (os campos
    // só ficavam bloqueados) — mensagens novas, decisão do usuário (DÚVIDA-E5-11).
    public const string MsgAlteracaoBloqueada =
        "Este movimento não pode ser alterado: origem diferente de caixa/banco ou transferência entre filiais.";                // VAL-E5-95
    public const string MsgAlteracaoSomenteCampos = "Somente histórico, documento e entidade podem ser alterados neste movimento."; // VAL-E5-95
    public const string MsgAlteracaoEntidadeMovtoEntidade =
        "A entidade não pode ser alterada em movimento que lança movimento de entidade.";                                       // VAL-E5-95
    public const string MsgCaixaBancoNaoEditavel = "O caixa/banco não pode ser alterado no período atual.";                      // VAL-E5-96
    /// <summary>VAL-E5-94 — FMovimentoCaixaBanco lang2 (texto da tela).</summary>
    public const string MsgCaixaBancoNaoVinculadoUsuario = "O caixa/banco informado ({0}) não está vinculado ao usuário logado ({1}).";
    public const string MsgNaturezaDiferenteOperacao = "A natureza do movimento não pode ser diferente da natureza da operação."; // VAL-E5-97

    /// <summary>
    /// Parâmetro do nível Perfil (GLOPARAMETRO.IDTIPOPARAMETRO = 161), que o ParametroRepository ainda não suporta: como o
    /// AcaoPadraoDoctoFinanceiro (E4-T08a), não é lido e vale o padrão do legado sem valor (desligado). Pendência registrada.
    /// </summary>
    public const string ParametroPermiteAlterarNaturezaMovtoCaixaBanco = "PermiteAlterarNaturezaMovtoCaixaBanco";

    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>DocumentoFinanceiroBase.HistoricoPropriedades do movimento (MovimentoFinanceiro.cs:2070-2073).</summary>
    public static readonly string[] PropriedadesHistorico = ["DataMovimento", "Documento", "Entidade", "EntidadeRazao", "EntidadeNomeRazao", "CaixaBanco"];

    // ---- Validação (VAL-E5-01..20) ------------------------------------------------------------------

    /// <summary>
    /// Os setters que validam sem equivalente no Validate (VAL-E5-17, 18) e o <c>Validate</c> (VAL-E5-01..16, 20), na ordem do legado; a primeira
    /// regra que falha interrompe.
    /// </summary>
    public async Task<ValidationResult> ValidarAsync(MovimentoFinanceiro movimento, OpcoesValidacaoMovimento? opcoes = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(movimento);
        opcoes ??= new OpcoesValidacaoMovimento();

        var caixa = movimento.IdCaixaBanco == 0 ? null
            : await caixaBancoRepository.ObterAsync(movimento.IdCaixaBanco, movimento.IdFilial, cancellationToken);
        var operacao = movimento.IdOperacao == 0 ? null : await cadastro.ObterOperacaoAsync(movimento.IdOperacao, cancellationToken);

        // Setters.
        if (movimento.Valor < 0m)
            return Falha(nameof(MovimentoFinanceiro.Valor), DocumentoValidador.MsgValorForaFaixa);                    // VAL-E5-17

        // VAL-E5-19 (setter IdOperacao) fica em AlterarOperacaoAsync: aqui o tipo da operação é a VAL-E5-08 do Validate,
        // como no legado ao validar um movimento carregado sem passar pelo setter.

        var naturezas = await ValidarTipoNaturezaAsync(movimento.LancaMovtoEntidade, movimento.IdNatureza, movimento.IdNaturezaEntidade,
            cancellationToken);                                                                                          // VAL-E5-18
        if (!naturezas.IsValid)
            return naturezas;

        // Validate (528-566).
        var status = await periodosAbertos.ValidarPeriodoAbertoAsync(cancellationToken);
        var vinculo = await caixaBancoService.ValidarControleCaixaBancoAsync(status, cancellationToken);              // VAL-E5-01 (VAL-E3-09)
        if (!vinculo.IsValid)
            return vinculo;

        var dominio = await ValidarDominioPeriodoAsync(movimento, caixa, status, opcoes, cancellationToken);           // VAL-E5-01..03
        if (!dominio.IsValid)
            return dominio;

        var rateioValido = await rateio.ValidarAsync(movimento, operacao, opcoes.RateioInformado, cancellationToken); // VAL-E5-20
        if (!rateioValido.IsValid)
            return rateioValido;

        if (movimento.IdCaixaBanco == 0 || caixa is null)
            return Falha(nameof(MovimentoFinanceiro.IdCaixaBanco), MsgCaixaBancoNaoInformado);                         // VAL-E5-04

        if (movimento.IdOperacao == 0)
            return Falha(nameof(MovimentoFinanceiro.IdOperacao), MsgOperacaoNaoInformada);                            // VAL-E5-05

        if (operacao is null)
            return Falha(nameof(MovimentoFinanceiro.IdOperacao), MsgOperacaoNaoEncontrada);

        if (!opcoes.Persistido)                                                                                          // Q4
        {
            var bloqueio = await dataBloqueio.ValidarAsync(RotuloDataBloqueio, movimento.DataMovimento, cancellationToken);
            if (!string.IsNullOrEmpty(bloqueio))
                return Falha(nameof(MovimentoFinanceiro.DataMovimento), bloqueio);                                     // VAL-E5-06

            var conferido = await ValidarCaixaBancoConferidoAsync(movimento, caixa, cancellationToken);
            if (conferido is not null)
                return Falha(nameof(MovimentoFinanceiro.DataMovimento), conferido);                                    // VAL-E5-07
        }

        var esperado = caixa.TipoConta == ContaTipo.Caixa ? OperacaoTipo.Caixa : OperacaoTipo.Banco;
        if (operacao.IdTipoOperacao != (int)esperado)
            return Falha(nameof(MovimentoFinanceiro.IdOperacao),
                string.Format(PtBr, MsgTipoOperacao, esperado.ToString(), MensagemTransferencia(opcoes.TipoTransferencia)));   // VAL-E5-08

        var bancario = await ValidarLancamentoBancarioAsync(movimento, caixa, operacao, cancellationToken);             // VAL-E5-09..12
        if (!bancario.IsValid)
            return bancario;

        return await ValidarMovtoEntidadeAsync(movimento, cancellationToken);                                         // VAL-E5-13..16
    }

    /// <summary>ValidarOperacao (753-765) + Operacao.ValidarTipoOperacao (acesso.global/Operacao.cs:1234-1256).</summary>
    private static ValidationResult ValidarOperacao(int idOperacao, CaixaBanco? caixa, OperacaoMovimentoInfo? operacao)
    {
        if (caixa is null)
            return Falha(nameof(MovimentoFinanceiro.IdCaixaBanco), MsgCaixaBancoNaoInformado);

        if (operacao is null)
            return Falha(nameof(MovimentoFinanceiro.IdOperacao), MsgOperacaoNaoEncontrada);

        var tipo = caixa.TipoConta == ContaTipo.Banco ? OperacaoTipo.Banco : OperacaoTipo.Caixa;
        return operacao.IdTipoOperacao == (int)tipo
            ? ValidationResult.Ok()
            : Falha(nameof(MovimentoFinanceiro.IdOperacao), string.Format(PtBr, MsgOperacaoInvalida, idOperacao, tipo.ToString()));
    }

    /// <summary>ValidarTipoNatureza (770-783).</summary>
    private async Task<ValidationResult> ValidarTipoNaturezaAsync(bool lancaMovtoEntidade, NaturezaTipo natureza, NaturezaTipo? naturezaEntidade,
        CancellationToken cancellationToken)
    {
        if (!lancaMovtoEntidade || natureza == 0 || naturezaEntidade is null or 0)
            return ValidationResult.Ok();

        if (!await ParametroLigadoAsync(ParametroValidarNaturezaMovtoEntidade, cancellationToken))
            return ValidationResult.Ok();

        return natureza != naturezaEntidade
            ? ValidationResult.Ok()
            : Falha(nameof(MovimentoFinanceiro.IdNaturezaEntidade), MsgNaturezasIguais);
    }

    /// <summary>ValidarDominioPeriodo (600-631) + PermiteValidarPeriodoCaixa (636-648).</summary>
    private async Task<ValidationResult> ValidarDominioPeriodoAsync(MovimentoFinanceiro movimento, CaixaBanco? caixa, PeriodoStatus status,
        OpcoesValidacaoMovimento opcoes, CancellationToken cancellationToken)
    {
        if (status != PeriodoStatus.Aberto || movimento.IdProcessoOrigem != ProcessoOrigem.CaixaBanco)
            return ValidationResult.Ok();

        // Sem conta o legado não chega aqui com sucesso; a VAL-E5-04 recusa adiante.
        if (caixa is null)
            return ValidationResult.Ok();

        var periodo = await caixaBancoService.ValidarCaixaPeriodoAsync(caixa, cancellationToken);                     // VAL-E3-10
        if (!periodo.IsValid)
            return periodo;

        if (caixa.TipoConta == ContaTipo.Banco)
            return ValidationResult.Ok();

        if (!await cadastro.ExisteFormaPagamentoDoTipoAsync(FormaPagtoTipo.Dinheiro, cancellationToken))
            return Falha(nameof(MovimentoFinanceiro.IdCaixaBanco), string.Format(PtBr, MsgSemFormaDinheiro, movimento.IdCaixaBanco)); // VAL-E5-02

        // PermiteValidarPeriodoCaixa: na transferência, o cofre não valida o caixa do período.
        if (opcoes.TipoTransferencia is not null && caixa.TipoContaCaixa == TipoContaCaixa.Cofre)
            return ValidationResult.Ok();

        var idCaixaLogado = await periodosAbertos.RetornarIdCaixaBancoDoPeriodoAsync(movimento.IdDominioPeriodo ?? 0, cancellationToken);
        if (idCaixaLogado == movimento.IdCaixaBanco)
            return ValidationResult.Ok();

        return Falha(nameof(MovimentoFinanceiro.IdCaixaBanco),
            string.Format(PtBr, MsgCaixaDoPeriodo, idCaixaLogado, MensagemTransferencia(opcoes.TipoTransferencia)));  // VAL-E5-03
    }

    /// <summary>
    /// RetornarMensagemTransferencia (653-664). Q1: fora da transferência devolve <c>"{IdUsuario}."</c>.
    /// </summary>
    private string MensagemTransferencia(TransferenciaTipo? tipo)
        => tipo switch
        {
            null => string.Format(PtBr, "{0}.", contexto.IdUsuario),
            TransferenciaTipo.Origem => string.Format(PtBr, MsgNaTransferencia, "Origem"),
            _ => string.Format(PtBr, MsgNaTransferencia, "Destino"),
        };

    /// <summary>ValidarCaixaBancoConferido (583-595): devolve a mensagem, ou null.</summary>
    private async Task<string?> ValidarCaixaBancoConferidoAsync(MovimentoFinanceiro movimento, CaixaBanco caixa, CancellationToken cancellationToken)
    {
        if (await ParametroLigadoAsync(ParametroPermiteAlterarCaixaConferido, cancellationToken))
            return null;

        if (movimento.DataMovimento > (caixa.UltimaDataConferida ?? DateTime.MinValue))
            return null;

        var rotulo = caixa.TipoConta == ContaTipo.Caixa ? "caixa" : "banco";
        return string.Format(PtBr, MsgCaixaConferido, rotulo, movimento.DataMovimento.ToString("d", PtBr));
    }

    /// <summary>ValidarLancamentoBancario (669-710).</summary>
    private async Task<ValidationResult> ValidarLancamentoBancarioAsync(MovimentoFinanceiro movimento, CaixaBanco caixa,
        OperacaoMovimentoInfo operacao, CancellationToken cancellationToken)
    {
        if (caixa.TipoConta != ContaTipo.Banco)
            return ValidationResult.Ok();

        if (operacao.Cheque && movimento.IdProcessoOrigem != ProcessoOrigem.MovimentoChequeEmitido)
            return Falha(nameof(MovimentoFinanceiro.IdOperacao), MsgChequeSoPelaOrigem);                               // VAL-E5-09

        var conta = await contaBancariaRepository.ObterAsync(caixa.IdCaixaBanco, caixa.IdFilial, cancellationToken);
        if (conta is null)
            return ValidationResult.Ok();

        var rotulo = await RotuloAsync((int)conta.ContaBancariaTipo, conta.ContaBancariaTipo.ToString(), cancellationToken);
        if (conta.ContaBancariaTipo != TipoContaBancaria.Investimento)
            return operacao.ContaInvestimento
                ? Falha(nameof(MovimentoFinanceiro.IdOperacao), string.Format(PtBr, MsgOperacaoDeInvestimento, rotulo, operacao.IdOperacao)) // VAL-E5-10
                : ValidationResult.Ok();

        if (!operacao.ContaInvestimento)
            return Falha(nameof(MovimentoFinanceiro.IdOperacao), string.Format(PtBr, MsgContaInvestimentoSemOperacao, rotulo));         // VAL-E5-11

        return movimento.LancaMovtoEntidade
            ? Falha(nameof(MovimentoFinanceiro.LancaMovtoEntidade), string.Format(PtBr, MsgInvestimentoSemMovtoEntidade, rotulo))      // VAL-E5-12
            : ValidationResult.Ok();
    }

    /// <summary>ValidarMovtoEntidade (716-747).</summary>
    private async Task<ValidationResult> ValidarMovtoEntidadeAsync(MovimentoFinanceiro movimento, CancellationToken cancellationToken)
    {
        if (!movimento.LancaMovtoEntidade)
            return ValidationResult.Ok();

        if (movimento.TipoEntidade is null or 0)
            return Falha(nameof(MovimentoFinanceiro.TipoEntidade), MsgTipoEntidadeObrigatorio);                        // VAL-E5-13

        if (movimento.IdNaturezaEntidade is null or 0)
            return Falha(nameof(MovimentoFinanceiro.IdNaturezaEntidade), MsgNaturezaEntidadeObrigatoria);              // VAL-E5-14

        if (movimento.IdEntidade is null)
            return Falha(nameof(MovimentoFinanceiro.IdEntidade), MsgEntidadeObrigatoria);                              // VAL-E5-15

        var tipos = await cadastro.ListarTiposDaEntidadeAsync(movimento.IdEntidade.Value, cancellationToken);
        if (tipos.Contains(movimento.TipoEntidade.Value))
            return ValidationResult.Ok();

        var rotulo = await RotuloAsync(movimento.TipoEntidade.Value, movimento.TipoEntidade.Value.ToString(PtBr), cancellationToken);
        return Falha(nameof(MovimentoFinanceiro.TipoEntidade),
            string.Format(PtBr, MsgTipoEntidadeNaoConfigurado, rotulo, movimento.IdEntidade));                         // VAL-E5-16
    }

    // ---- Exclusão (VAL-E5-21..25) --------------------------------------------------------------------

    /// <summary>
    /// ValidarExclusaoMovtoFinanceiro (375-440). <paramref name="permiteSempre"/>: <c>forcarExclusao</c> (Remove com
    /// allowRemove) ou o movimento de cheque emitido (MovtoFinanceiroCheque.PermiteExcluirMovto = true).
    /// Quando o movimento pertence ao período logado, apagar o lançamento do período (ExcluiDominioPeriodo) é do handler
    /// de exclusão (E5-T06).
    /// </summary>
    public async Task<ValidationResult> ValidarExclusaoAsync(MovimentoFinanceiro movimento, bool permiteSempre = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(movimento);

        var caixa = await caixaBancoRepository.ObterAsync(movimento.IdCaixaBanco, movimento.IdFilial, cancellationToken);
        if (caixa is not null && await ValidarCaixaBancoConferidoAsync(movimento, caixa, cancellationToken) is { } conferido)
            return Falha(nameof(MovimentoFinanceiro.DataMovimento), string.Format(PtBr, MsgNaoExcluiConferido, conferido));        // VAL-E5-21

        if (!PermiteExcluirMovto(movimento, permiteSempre))
            return Falha(nameof(MovimentoFinanceiro.IdProcessoOrigem),
                movimento.IdProcessoOrigemTransacao == ProcessoOrigem.TransacaoFilial
                    ? string.Format(PtBr, MsgNaoExcluiTransacaoFilial, movimento.IdOrigemTransacao)                     // VAL-E5-23
                    : MsgNaoExcluiOrigem);                                                                               // VAL-E5-22

        var status = await periodosAbertos.ValidarPeriodoAbertoAsync(cancellationToken);
        if (status == PeriodoStatus.NaoAplicavel)
            return ValidationResult.Ok();

        if (status == PeriodoStatus.Fechado)
            return Falha(nameof(MovimentoFinanceiro.IdDominioPeriodo),
                string.Format(PtBr, MsgNaoExcluiPeriodoFechado, movimento.IdDominioPeriodo));                            // VAL-E5-24

        if (status is PeriodoStatus.PerfilSemPermissao or PeriodoStatus.UsuarioSemPermissao)
            return movimento.IdDominioPeriodo is null
                ? ValidationResult.Ok()
                : Falha(nameof(MovimentoFinanceiro.IdDominioPeriodo), string.Format(PtBr, MsgNaoExcluiOutroPeriodo, movimento.IdDominioPeriodo)); // VAL-E5-25

        if (movimento.IdDominioPeriodo is null && status == PeriodoStatus.Aberto)
            return ValidationResult.Ok();

        // try/catch do legado: a falha ao obter o período vira a mensagem da recusa.
        var periodo = await periodosAbertos.RetornarIdPeriodoAsync(cancellationToken);
        if (!periodo.IsSuccess)
            return ValidationResult.Fail([.. periodo.Errors]);

        return movimento.IdDominioPeriodo == periodo.Value
            ? ValidationResult.Ok()
            : Falha(nameof(MovimentoFinanceiro.IdDominioPeriodo), string.Format(PtBr, MsgNaoExcluiOutroPeriodo, movimento.IdDominioPeriodo)); // VAL-E5-25
    }

    /// <summary>PermiteExcluirMovto (334-346).</summary>
    private static bool PermiteExcluirMovto(MovimentoFinanceiro movimento, bool permiteSempre)
    {
        if (permiteSempre)
            return true;

        if (movimento.IdProcessoOrigem != ProcessoOrigem.CaixaBanco)
            return false;

        return movimento.IdProcessoOrigemTransacao != ProcessoOrigem.TransacaoFilial;
    }

    // ---- VAL-E5-26 (aviso de saldo do dinheiro) -------------------------------------------------------

    /// <summary>
    /// ValidarValorMovto (2005-2021): período aberto, conta caixa e natureza devedora exigem valor até o saldo em dinheiro
    /// do domínio do usuário. Não bloqueia: a tela confirma com o saldo devolvido.
    /// </summary>
    public async Task<VerificacaoSaldoDinheiro> VerificarSaldoDinheiroAsync(MovimentoFinanceiro movimento, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(movimento);

        if (await periodosAbertos.ValidarPeriodoAbertoAsync(cancellationToken) != PeriodoStatus.Aberto)
            return new VerificacaoSaldoDinheiro(true, null);

        var caixa = await caixaBancoRepository.ObterAsync(movimento.IdCaixaBanco, movimento.IdFilial, cancellationToken);
        if (caixa?.TipoConta != ContaTipo.Caixa || movimento.IdNatureza != NaturezaTipo.Devedora)
            return new VerificacaoSaldoDinheiro(true, null);

        var dominio = await dominioRepository.ObterDominioDoUsuarioAsync(contexto.IdUsuario, contexto.IdFilial, cancellationToken);
        if (dominio is null)
            return new VerificacaoSaldoDinheiro(false, null);

        var saldo = dominio.SaldoDinheiro ?? 0m;
        return movimento.Valor <= saldo ? new VerificacaoSaldoDinheiro(true, null) : new VerificacaoSaldoDinheiro(false, saldo);
    }

    // ---- Conferência do caixa/banco escolhido na tela (E5-T09a, FM-B3) --------------------------------

    /// <summary>
    /// FMovimentoCaixaBanco.lookupCaixaBanco_BizObjectLoaded → ValidarCaixaBanco (1620-1647): a conta escolhida é
    /// recusada se não estiver vinculada ao usuário (GestaoFinanceiraFactory.ValidarCaixaBancoUsuario 500-526, texto
    /// lang2 — VAL-E5-94) ou se o período não permitir (CaixaBanco.ValidarCaixaPeriodo — VAL-E3-10). Conta 0 = sem conferência.
    /// </summary>
    public async Task<ValidationResult> ConferirCaixaBancoEscolhidoAsync(int idCaixaBanco, CancellationToken cancellationToken = default)
    {
        if (idCaixaBanco == 0)
            return ValidationResult.Ok();

        var caixa = await caixaBancoRepository.ObterAsync(idCaixaBanco, contexto.IdFilial, cancellationToken);
        if (caixa is null)
            return Falha(nameof(MovimentoFinanceiro.IdCaixaBanco), MsgCaixaBancoNaoInformado);

        if (!await CaixaBancoVinculadoUsuarioAsync(idCaixaBanco, cancellationToken))
            return Falha(nameof(MovimentoFinanceiro.IdCaixaBanco),
                string.Format(PtBr, MsgCaixaBancoNaoVinculadoUsuario, idCaixaBanco, contexto.IdUsuario));                // VAL-E5-94

        return await caixaBancoService.ValidarCaixaPeriodoAsync(caixa, cancellationToken);                              // VAL-E3-10
    }

    /// <summary>
    /// MovimentoFinanceiro.RetornarChequeEmitido (1928-1938): só o movimento de origem MovimentoChequeEmitido tem cheque (o
    /// IdOrigem é o FINCHEQUEEMITIDOMOVTO); vencimento e nominal vêm do talão. Movimento inexistente ou sem cheque = null.
    /// </summary>
    public async Task<ChequeEmitidoMovimentoInfo?> ObterChequeEmitidoAsync(int idMovimentoFinanceiro, CancellationToken cancellationToken = default)
    {
        var movimento = await repository.ObterAsync(idMovimentoFinanceiro, contexto.IdFilial, cancellationToken);
        if (movimento is not { IdProcessoOrigem: ProcessoOrigem.MovimentoChequeEmitido, IdOrigem: { } idOrigem })
            return null;

        return await cadastro.ObterChequeEmitidoAsync(idOrigem, cancellationToken);
    }

    private async Task<bool> CaixaBancoVinculadoUsuarioAsync(int idCaixaBanco, CancellationToken cancellationToken)
    {
        if (!await ParametroLigadoAsync(ParametroVinculaCaixaBancoUsuario, cancellationToken))
            return true;

        if (await cadastro.UsuarioLiberadoAsync(contexto.IdUsuario, cancellationToken))
            return true;

        return await cadastro.CaixaBancoVinculadoUsuarioAsync(idCaixaBanco, contexto.IdUsuario, cancellationToken);
    }

    // ---- Valores padrão da edição (OP-E5-05, OP-E5-06) ------------------------------------------------

    /// <summary>Movimento novo: AmbienteAssimilado (139-152) — com SugerirDataAtual, a data do movimento é a data do sistema.</summary>
    public async Task<MovimentoFinanceiro> NovoAsync(ProcessoOrigem origem, CancellationToken cancellationToken = default)
    {
        var movimento = new MovimentoFinanceiro { IdFilial = contexto.IdFilial, IdProcessoOrigem = origem };
        if (await ParametroLigadoAsync(ParametroSugerirDataAtual, cancellationToken))
            movimento.DataMovimento = DateTime.Today;
        return movimento;
    }

    /// <summary>
    /// Setter IdCaixaBanco → LimparOperacao (913-942): zera a operação quando ela não é do tipo da nova conta, e também
    /// quando a conta fica vazia (o <c>return</c> dentro do <c>try</c> mantém <c>limpar = true</c> no <c>finally</c>).
    /// </summary>
    public async Task<Result<MovimentoFinanceiro>> AlterarCaixaBancoAsync(MovimentoFinanceiro movimento, int idCaixaBanco,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(movimento);
        movimento.IdCaixaBanco = idCaixaBanco;

        if (movimento.IdOperacao == 0)
            return Result<MovimentoFinanceiro>.Ok(movimento);

        var limpar = true;
        if (idCaixaBanco != 0)
        {
            var caixa = await caixaBancoRepository.ObterAsync(idCaixaBanco, movimento.IdFilial, cancellationToken);
            var operacao = await cadastro.ObterOperacaoAsync(movimento.IdOperacao, cancellationToken);
            var tipoOperacao = operacao?.IdTipoOperacao ?? 0;
            limpar = caixa?.TipoConta == ContaTipo.Banco
                ? tipoOperacao == (int)OperacaoTipo.Caixa
                : tipoOperacao == (int)OperacaoTipo.Banco;
        }

        return limpar ? await AlterarOperacaoAsync(movimento, 0, cancellationToken) : Result<MovimentoFinanceiro>.Ok(movimento);
    }

    /// <summary>
    /// Setter IdOperacao (1002-1018): ValidarOperacao (VAL-E5-19) e CarregarComplementoOperacao (844-858) — conciliado da
    /// operação de banco, histórico padrão (só origem CaixaBanco) e natureza (AtualizarHistorico 818-828), movimento de
    /// entidade (CarregarMovtoEntidade 863-880). A regra de rateio da operação é a porta pendente na gravação (VAL-E5-20).
    /// </summary>
    public async Task<Result<MovimentoFinanceiro>> AlterarOperacaoAsync(MovimentoFinanceiro movimento, int idOperacao,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(movimento);

        if (movimento.IdOperacao == idOperacao)
            return Result<MovimentoFinanceiro>.Ok(movimento);

        var caixa = movimento.IdCaixaBanco == 0 ? null
            : await caixaBancoRepository.ObterAsync(movimento.IdCaixaBanco, movimento.IdFilial, cancellationToken);
        var operacao = idOperacao == 0 ? null : await cadastro.ObterOperacaoAsync(idOperacao, cancellationToken);

        if (idOperacao > 0)
        {
            var valida = ValidarOperacao(idOperacao, caixa, operacao);
            if (!valida.IsValid)
                return Result<MovimentoFinanceiro>.Fail([.. valida.Errors]);
        }

        movimento.IdOperacao = idOperacao;

        // OperacaoBancoConciliado (792-802).
        movimento.Conciliado = caixa?.TipoConta == ContaTipo.Banco && operacao is { LancaConciliado: true };

        if (operacao is null || !operacao.PossuiOperacaoCaixaBanco)
            return Result<MovimentoFinanceiro>.Ok(movimento);

        // AtualizarHistorico.
        if (movimento.IdProcessoOrigem == ProcessoOrigem.CaixaBanco)
            movimento.Historico = operacao.TextoHistoricoPadrao;
        var natureza = await AlterarNaturezaAsync(movimento, operacao.IdNatureza ?? 0, cancellationToken);
        if (!natureza.IsSuccess)
            return natureza;

        // CarregarMovtoEntidade (o campo é atribuído direto: não passa por LimparEntidadeMovto).
        if (operacao.IdTipoOperacao is not ((int)OperacaoTipo.Caixa or (int)OperacaoTipo.Banco))
            return Result<MovimentoFinanceiro>.Ok(movimento);

        movimento.LancaMovtoEntidade = operacao.LancaMovtoEntidade;
        movimento.TipoEntidade = operacao.TipoEntidade;
        return await AlterarNaturezaEntidadeAsync(movimento, operacao.IdNaturezaEntidade, cancellationToken);
    }

    /// <summary>Setter IdNatureza (1359-1372) — VAL-E5-18. O rateio (AlterarNaturezaRateio) é a porta pendente.</summary>
    public async Task<Result<MovimentoFinanceiro>> AlterarNaturezaAsync(MovimentoFinanceiro movimento, NaturezaTipo natureza,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(movimento);
        var valida = await ValidarTipoNaturezaAsync(movimento.LancaMovtoEntidade, natureza, movimento.IdNaturezaEntidade, cancellationToken);
        if (!valida.IsValid)
            return Result<MovimentoFinanceiro>.Fail([.. valida.Errors]);

        movimento.IdNatureza = natureza;
        return Result<MovimentoFinanceiro>.Ok(movimento);
    }

    /// <summary>Setter IdNaturezaEntidade (1395-1407) — VAL-E5-18.</summary>
    public async Task<Result<MovimentoFinanceiro>> AlterarNaturezaEntidadeAsync(MovimentoFinanceiro movimento, NaturezaTipo? natureza,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(movimento);
        var valida = await ValidarTipoNaturezaAsync(movimento.LancaMovtoEntidade, movimento.IdNatureza, natureza, cancellationToken);
        if (!valida.IsValid)
            return Result<MovimentoFinanceiro>.Fail([.. valida.Errors]);

        movimento.IdNaturezaEntidade = natureza;
        return Result<MovimentoFinanceiro>.Ok(movimento);
    }

    /// <summary>
    /// Setter LancaMovtoEntidade (1185-1199) → LimparEntidadeMovto (886-893): ao <b>ligar</b> o movimento de entidade, a
    /// entidade informada é limpa (o legado só sai cedo quando a opção fica desligada ou não há entidade).
    /// </summary>
    public static MovimentoFinanceiro AlterarLancaMovtoEntidade(MovimentoFinanceiro movimento, bool lancaMovtoEntidade)
    {
        ArgumentNullException.ThrowIfNull(movimento);
        if (movimento.LancaMovtoEntidade == lancaMovtoEntidade)
            return movimento;

        movimento.LancaMovtoEntidade = lancaMovtoEntidade;
        if (lancaMovtoEntidade && movimento.IdEntidade is not null)
            movimento.IdEntidade = null;
        return movimento;
    }

    /// <summary>
    /// OnBeforeExecutarPersistir (157-181): histórico padrão (HistoricoPadrao.GerarHistorico com o HistoricoValor do
    /// movimento) e, no novo, a auditoria de inclusão e — se já entra conciliado — a de efetivação da conciliação.
    /// </summary>
    public async Task PrepararGravacaoAsync(MovimentoFinanceiro movimento, bool persistido, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(movimento);

        movimento.Historico = await GerarHistoricoAsync(movimento, cancellationToken);
        if (persistido)
            return;

        movimento.DataInclusao = DateTime.Today;
        movimento.HoraInclusao = DateTime.Now;
        movimento.IdUsuarioInclusao = contexto.IdUsuario;

        if (!movimento.Conciliado)
            return;

        movimento.DataEfetivacaoConciliacao = DateTime.Today;
        movimento.HoraEfetivacaoConciliacao = DateTime.Now;
        movimento.IdUsuarioEfetivacaoConciliacao = contexto.IdUsuario;
        movimento.DataConciliacao ??= movimento.DataMovimento;
    }

    private async Task<string> GerarHistoricoAsync(MovimentoFinanceiro movimento, CancellationToken cancellationToken)
    {
        var texto = movimento.Historico;
        if (string.IsNullOrEmpty(texto) || !texto.Contains('{', StringComparison.Ordinal))
            return HistoricoPadraoCalculo.GerarHistorico(texto, _ => null);

        var entidade = movimento.IdEntidade is { } idEntidade ? await cadastroDocumento.ObterEntidadeHistoricoAsync(idEntidade, cancellationToken) : null;
        var caixa = movimento.IdCaixaBanco == 0 ? null
            : await caixaBancoRepository.ObterAsync(movimento.IdCaixaBanco, movimento.IdFilial, cancellationToken);

        return HistoricoPadraoCalculo.GerarHistorico(texto, p => HistoricoValor(p, movimento, entidade, caixa));
    }

    /// <summary>MovimentoFinanceiro.HistoricoValor (2078-2102).</summary>
    private static object? HistoricoValor(string propriedade, MovimentoFinanceiro movimento, EntidadeHistoricoInfo? entidade, CaixaBanco? caixa)
    {
        var idx = Array.FindIndex(PropriedadesHistorico, p => string.Equals(p, propriedade, StringComparison.OrdinalIgnoreCase));
        if (idx == 0)
            return movimento.DataMovimento;
        if (idx == 1)
            return movimento.Documento;
        if (idx is 2 or 3 or 4)
        {
            var tipo = idx == 2 ? HistoricoPadraoCalculo.TipoInfoEntidade.SomenteNome
                : idx == 3 ? HistoricoPadraoCalculo.TipoInfoEntidade.Nome : HistoricoPadraoCalculo.TipoInfoEntidade.NomeRazao;
            return HistoricoPadraoCalculo.GetHistoricoEntidade(tipo, movimento.IdEntidade ?? 0, entidade);
        }
        if (idx == 5)
            return caixa is null ? "" : caixa.Descricao;
        return HistoricoPadraoCalculo.NaoDefinido;
    }

    // ---- OP-E5-08 (MovimentoFinanceiroUpdate) ---------------------------------------------------------

    /// <summary>
    /// MovimentoFinanceiroUpdate (109): grava só a coluna DOCUMENTO, sem validação, saldo nem rateio, na transação do
    /// processo que chama.
    /// </summary>
    public async Task<ValidationResult> AtualizarDocumentoAsync(int idMovimentoFinanceiro, int idFilial, string? documento,
        CancellationToken cancellationToken = default)
    {
        var movimento = await repository.ObterParaEdicaoAsync(idMovimentoFinanceiro, idFilial, cancellationToken);
        if (movimento is null)
            return Falha(nameof(MovimentoFinanceiro.IdMovimentoFinanceiro), MsgNaoEncontrado);

        movimento.Documento = documento;
        await repository.SaveChangesAsync(cancellationToken);
        return ValidationResult.Ok();
    }

    // ---- Travas do lançamento manual (VAL-E5-95..97) -------------------------------------------------

    /// <summary>
    /// Inclusão (BinderEnableChanging 1578-1586). VAL-E5-96: o caixa/banco só pode ser outro que o do período logado se
    /// Dominio.EditarCaixaBancoDominioPeriodo(true) (OP-E2-14) permitir. VAL-E5-97: a natureza só pode diferir da natureza da
    /// operação com PermiteAlterarNaturezaMovtoCaixaBanco (nível Perfil: vale desligado, ver o parâmetro).
    /// </summary>
    public async Task<ValidationResult> ValidarTravasInclusaoAsync(MovimentoFinanceiro movimento, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(movimento);

        if (movimento.IdCaixaBanco != 0 && !await periodosAbertos.PodeEditarCaixaBancoAsync(true, cancellationToken)
            && movimento.IdCaixaBanco != await periodosAbertos.RetornarIdCaixaBancoAsync(cancellationToken))
            return Falha(nameof(MovimentoFinanceiro.IdCaixaBanco), MsgCaixaBancoNaoEditavel);                       // VAL-E5-96

        if (movimento.IdOperacao == 0)
            return ValidationResult.Ok();

        var operacao = await cadastro.ObterOperacaoAsync(movimento.IdOperacao, cancellationToken);
        if (operacao?.IdNatureza is { } naturezaOperacao && movimento.IdNatureza != naturezaOperacao && !PermiteAlterarNatureza)
            return Falha(nameof(MovimentoFinanceiro.IdNatureza), MsgNaturezaDiferenteOperacao);                     // VAL-E5-97

        return ValidationResult.Ok();
    }

    /// <summary>PermiteAlterarNaturezaMovtoCaixaBanco: nível Perfil ainda sem suporte — o padrão do legado sem valor.</summary>
    private static bool PermiteAlterarNatureza => false;

    /// <summary>
    /// Alteração (BinderEnableChanging 1563-1577) — VAL-E5-95. Origem diferente de CaixaBanco ou transação entre filiais:
    /// nenhum campo muda. Nos demais, só Historico, Documento e IdEntidade (esta só sem LancaMovtoEntidade); o rateio também
    /// fica bloqueado. Situação, conciliação, domínio e auditoria são do servidor e não são comparados.
    /// </summary>
    public static ValidationResult ValidarTravasAlteracao(MovimentoFinanceiro gravado, MovimentoFinanceiro alterado, bool rateioInformado = false)
    {
        ArgumentNullException.ThrowIfNull(gravado);
        ArgumentNullException.ThrowIfNull(alterado);

        var bloqueado = gravado.IdProcessoOrigem != ProcessoOrigem.CaixaBanco
            || gravado.IdProcessoOrigemTransacao == ProcessoOrigem.TransacaoFilial;

        var outrosCampos = alterado.IdCaixaBanco != gravado.IdCaixaBanco
            || alterado.IdOperacao != gravado.IdOperacao
            || alterado.DataMovimento != gravado.DataMovimento
            || alterado.IdNatureza != gravado.IdNatureza
            || alterado.Valor != gravado.Valor
            || alterado.LancaMovtoEntidade != gravado.LancaMovtoEntidade
            || alterado.IdNaturezaEntidade != gravado.IdNaturezaEntidade
            || alterado.TipoEntidade != gravado.TipoEntidade
            || rateioInformado;
        var historicoOuDocumento = !string.Equals(alterado.Historico, gravado.Historico, StringComparison.Ordinal)
            || !string.Equals(alterado.Documento, gravado.Documento, StringComparison.Ordinal);
        var entidade = alterado.IdEntidade != gravado.IdEntidade;

        if (bloqueado)
            return outrosCampos || historicoOuDocumento || entidade
                ? Falha(nameof(MovimentoFinanceiro.IdProcessoOrigem), MsgAlteracaoBloqueada)
                : ValidationResult.Ok();

        if (outrosCampos)
            return Falha(nameof(MovimentoFinanceiro.IdMovimentoFinanceiro), MsgAlteracaoSomenteCampos);

        return entidade && gravado.LancaMovtoEntidade
            ? Falha(nameof(MovimentoFinanceiro.IdEntidade), MsgAlteracaoEntidadeMovtoEntidade)
            : ValidationResult.Ok();
    }

    // ---- Apoio --------------------------------------------------------------------------------------

    private async Task<string> RotuloAsync(int idEnumerado, string padrao, CancellationToken cancellationToken)
        => await cadastroDocumento.ObterRotuloEnumeradoAsync(idEnumerado, cancellationToken) ?? padrao;

    private async Task<bool> ParametroLigadoAsync(string nome, CancellationToken cancellationToken)
    {
        var valor = await parametroRepository.GetParametroValorAsync(nome, contexto.IdEmpresa, contexto.IdFilial, cancellationToken);
        return bool.TryParse(valor, out var ligado) && ligado;
    }

    private static ValidationResult Falha(string campo, string mensagem) => ValidationResult.Fail(new ValidationError(campo, mensagem));
}
