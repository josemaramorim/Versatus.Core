using System.Globalization;
using Versatus.Framework.Context;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Application.Services;

/// <summary>
/// O pedido de transferência entre contas (FTransferenciaContas): a ação, a data e o valor do movimento de origem,
/// a conta e a operação de cada lado e o histórico. O destino copia a data, o valor e o histórico da origem
/// (OP-E5-07), por isso só a origem os traz.
/// </summary>
public sealed record PedidoTransferencia(
    AcaoTransferencia? Acao,
    DateTime? Data,
    decimal Valor,
    int IdCaixaBancoOrigem,
    int IdOperacaoOrigem,
    int IdCaixaBancoDestino,
    int IdOperacaoDestino,
    string? Historico);

/// <summary>
/// Validações de servidor da transferência entre contas (E5-T04d1) — transcrição sem refatorar (Regra 5) das regras
/// que a tela do legado impunha: ExecutarTransferencia (297-402: VAL-E5-63..66, 68), ValidarCaixaBanco (407-604:
/// VAL-E5-71..77, com VAL-E3-10 nas contas de caixa), ValidarOperacao (733-819: VAL-E5-78..83) e ValidarTransferencia
/// (230-292: VAL-E5-69, 70). Na tela, cada uma parava na primeira falha; aqui também. O aviso de data futura nas ações
/// de banco (VAL-E5-67) e a confirmação do saldo (VAL-E5-26) são da tela (E5-T09); rateio, saldo e a validação de cada
/// movimento ficam com o handler da transferência (E5-T06).
/// </summary>
public class TransferenciaContasService(
    ICaixaBancoRepository caixaBancoRepository,
    IContaBancariaRepository contaBancariaRepository,
    ICaixaBancoService caixaBancoService,
    IMovimentoCadastroConsulta cadastro,
    IPeriodosAbertosService periodosAbertos,
    IContextoExecucao contexto)
{
    public const string MsgAcao = "Deve ser selecionado a ação da transferência.";                                      // VAL-E5-63
    public const string MsgEntreCaixasDominio =
        "Para a 'transferência entre caixas' que trabalha com domínio financeiro, este processo não é permitido.";       // VAL-E5-64
    public const string MsgData = "Deve ser informado a data para transferência.";                                     // VAL-E5-65
    public const string MsgDataFutura = "A data movimento '{0}' deve ser menor ou igual a data atual ({1}).";           // VAL-E5-66
    public const string MsgValor = "Deve ser informado o valor para transferência.";                                   // VAL-E5-68
    public const string MsgOrigemDestinoIguais = "Para a ação {0} da origem e destino devem ser diferentes.";          // VAL-E5-69
    public const string TextoEntreCaixas = "'Transferência entre caixas', o caixa";
    public const string TextoEntreContas = "'Transferência entre contas', o banco";
    public const string MsgHistorico = "Para o processo de transferência, deve ser informado o histórico.";            // VAL-E5-70
    public const string MsgContaCaixa = "Deve ser informada uma conta do tipo 'Caixa'.";                               // VAL-E5-71
    public const string MsgCaixaCofre = "Deve ser informada uma conta caixa do tipo 'Cofre'.";                         // VAL-E5-72
    public const string MsgCaixaNormal = "Deve ser informada uma conta caixa do tipo 'Normal'.";                       // VAL-E5-73
    public const string MsgContaBanco = "Deve ser informada uma conta do tipo 'Banco'.";                               // VAL-E5-74
    public const string MsgBancoInvestimento = "Deve ser informada uma conta bancária do tipo 'Investimento'.";        // VAL-E5-75
    public const string MsgBancoContaCorrente = "Deve ser informada uma conta bancária do tipo 'Conta corrente'.";     // VAL-E5-76
    public const string MsgBancoSemInvestimentoVinculado = "Deve ser informada uma conta bancária com conta investimento vinculada."; // VAL-E5-77
    public const string MsgOperacaoOrigemBanco = "Para a operação origem '{0}', deve ser do tipo 'Banco'.";            // VAL-E5-78
    public const string MsgOperacaoOrigemInvestimentoDesmarcada =
        "Para a operação bancária da origem, deve ser informado operação com a opção 'Conta investimento' DESMARCADA."; // VAL-E5-79
    public const string MsgOperacaoOrigemInvestimentoMarcada =
        "Para a operação bancária da origem, deve ser informado operação com a opção 'Conta investimento' MARCADA.";    // VAL-E5-80
    public const string MsgOperacaoDestinoBanco = "Para a operação destino '{0}', deve ser do tipo 'Banco'.";          // VAL-E5-81
    public const string MsgOperacaoDestinoInvestimentoDesmarcada =
        "Para a operação bancária do destino, deve ser informado operação com a opção 'Conta investimento' DESMARCADA."; // VAL-E5-82
    public const string MsgOperacaoDestinoInvestimentoMarcada =
        "Para a operação bancária do destino, deve ser informado operação com a opção 'Conta investimento' MARCADA.";   // VAL-E5-83

    public const string CampoAcao = "Acao";
    public const string CampoData = "Data";
    public const string CampoValor = "Valor";
    public const string CampoCaixaBancoOrigem = "IdCaixaBancoOrigem";
    public const string CampoCaixaBancoDestino = "IdCaixaBancoDestino";
    public const string CampoOperacaoOrigem = "IdOperacaoOrigem";
    public const string CampoOperacaoDestino = "IdOperacaoDestino";
    public const string CampoHistorico = "Historico";

    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>
    /// O pedido inteiro, na ordem da tela: executar (ação, domínio, data, valor), a conta e a operação de cada lado
    /// (validadas pela tela ao informar cada campo) e, ao confirmar, origem ≠ destino e histórico.
    /// </summary>
    public async Task<ValidationResult> ValidarAsync(PedidoTransferencia pedido, CancellationToken cancellationToken = default)
    {
        var r = await ValidarExecucaoAsync(pedido.Acao, pedido.Data, pedido.Valor, cancellationToken);
        if (!r.IsValid)
            return r;

        var acao = pedido.Acao!.Value;
        r = await ValidarContaAsync(acao, TransferenciaTipo.Origem, pedido.IdCaixaBancoOrigem, cancellationToken);
        if (!r.IsValid)
            return r;

        r = await ValidarOperacaoAsync(acao, TransferenciaTipo.Origem, pedido.IdOperacaoOrigem, cancellationToken);
        if (!r.IsValid)
            return r;

        r = await ValidarContaAsync(acao, TransferenciaTipo.Destino, pedido.IdCaixaBancoDestino, cancellationToken);
        if (!r.IsValid)
            return r;

        r = await ValidarOperacaoAsync(acao, TransferenciaTipo.Destino, pedido.IdOperacaoDestino, cancellationToken);
        if (!r.IsValid)
            return r;

        return ValidarConfirmacao(acao, pedido.IdCaixaBancoOrigem, pedido.IdCaixaBancoDestino, pedido.Historico);
    }

    /// <summary>
    /// ExecutarTransferencia (297-353): ação obrigatória (VAL-E5-63); entre caixas recusada com o período do domínio
    /// Aberto (VAL-E5-64); data obrigatória (VAL-E5-65); data futura recusada nas ações de caixa (VAL-E5-66, Q21);
    /// valor obrigatório (VAL-E5-68).
    /// </summary>
    public async Task<ValidationResult> ValidarExecucaoAsync(AcaoTransferencia? acao, DateTime? data, decimal valor,
        CancellationToken cancellationToken = default)
    {
        if (acao is null || acao == 0)
            return Falha(CampoAcao, MsgAcao);

        if (acao == AcaoTransferencia.Caixas)
        {
            if (await periodosAbertos.ValidarPeriodoAbertoAsync(cancellationToken) == PeriodoStatus.Aberto)
                return Falha(CampoAcao, MsgEntreCaixasDominio);
        }

        if (data is not DateTime dataMovimento || dataMovimento == DateTime.MinValue)
            return Falha(CampoData, MsgData);

        var dAtual = DateTime.Today;
        if (dataMovimento > dAtual)
        {
            if (acao == AcaoTransferencia.Caixas || acao == AcaoTransferencia.Saque || acao == AcaoTransferencia.Deposito ||
                acao == AcaoTransferencia.CaixaCofre || acao == AcaoTransferencia.CofreCaixa)
                return Falha(CampoData, string.Format(PtBr, MsgDataFutura, dataMovimento.ToString("d", PtBr), dAtual.ToString("d", PtBr)));
        }

        if (valor == 0)
            return Falha(CampoValor, MsgValor);

        return ValidationResult.Ok();
    }

    /// <summary>
    /// ValidarCaixaBanco (407-604): o tipo da conta que a ação exige em cada lado (VAL-E5-71..77). As contas de caixa
    /// passam também por CaixaBanco.ValidarCaixaPeriodo (VAL-E3-10). Conta 0 ou inexistente: "Caixa ou Banco não
    /// informados." (VAL-E5-04), porque na tela o lookup só aceitava conta cadastrada.
    /// </summary>
    public async Task<ValidationResult> ValidarContaAsync(AcaoTransferencia acao, TransferenciaTipo lado, int idCaixaBanco,
        CancellationToken cancellationToken = default)
    {
        var campo = lado == TransferenciaTipo.Origem ? CampoCaixaBancoOrigem : CampoCaixaBancoDestino;
        var cb = idCaixaBanco == 0 ? null : await caixaBancoRepository.ObterAsync(idCaixaBanco, contexto.IdFilial, cancellationToken);
        if (cb is null)
            return Falha(campo, MovimentoFinanceiroService.MsgCaixaBancoNaoInformado);

        var origem = lado == TransferenciaTipo.Origem;
        var ladoCaixa = origem
            ? acao is AcaoTransferencia.Deposito or AcaoTransferencia.Caixas or AcaoTransferencia.CaixaCofre or AcaoTransferencia.CofreCaixa
            : acao is AcaoTransferencia.Saque or AcaoTransferencia.Caixas or AcaoTransferencia.CaixaCofre or AcaoTransferencia.CofreCaixa;

        if (ladoCaixa)
        {
            if (cb.TipoConta != ContaTipo.Caixa)
                return Falha(campo, MsgContaCaixa);                                                      // VAL-E5-71

            var periodo = await caixaBancoService.ValidarCaixaPeriodoAsync(cb, cancellationToken);   // VAL-E3-10
            if (!periodo.IsValid)
                return periodo;

            var cofre = origem ? acao == AcaoTransferencia.CofreCaixa : acao == AcaoTransferencia.CaixaCofre;
            if (cofre)
                return cb.TipoContaCaixa != TipoContaCaixa.Cofre ? Falha(campo, MsgCaixaCofre) : ValidationResult.Ok(); // VAL-E5-72

            return cb.TipoContaCaixa != TipoContaCaixa.Normal ? Falha(campo, MsgCaixaNormal) : ValidationResult.Ok();   // VAL-E5-73
        }

        // As demais ações têm banco nesse lado (§2.1).
        if (cb.TipoConta != ContaTipo.Banco)
            return Falha(campo, MsgContaBanco);                                                          // VAL-E5-74

        var conta = await contaBancariaRepository.ObterAsync(cb.IdCaixaBanco, cb.IdFilial, cancellationToken);
        var tipoBanco = conta?.ContaBancariaTipo;

        var investimento = origem ? acao == AcaoTransferencia.ResgateContaInvestimento : acao == AcaoTransferencia.AplicacaoContaInvestimento;
        if (investimento)
            return tipoBanco != TipoContaBancaria.Investimento ? Falha(campo, MsgBancoInvestimento) : ValidationResult.Ok(); // VAL-E5-75

        if (tipoBanco != TipoContaBancaria.ContaCorrente)
            return Falha(campo, MsgBancoContaCorrente);                                                  // VAL-E5-76

        if (origem && acao == AcaoTransferencia.AplicacaoContaInvestimento)
        {
            if (!await contaBancariaRepository.PossuiContaVinculadaAsync(cb.IdCaixaBanco, cb.IdFilial, cancellationToken))
                return Falha(campo, MsgBancoSemInvestimentoVinculado);                                   // VAL-E5-77
        }

        return ValidationResult.Ok();
    }

    /// <summary>
    /// ValidarOperacao (733-819): nos lados de banco, operação do tipo Banco (VAL-E5-78, 81) e a opção "Conta
    /// investimento" conforme a ação (VAL-E5-79, 80, 82, 83). Nos lados de caixa a tela não conferia nada: o tipo da
    /// operação já é garantido pela validação do movimento (VAL-E5-08). Operação 0 ou inexistente: "Operação não
    /// informada." / "Operação não encontrada." (VAL-E5-05).
    /// </summary>
    public async Task<ValidationResult> ValidarOperacaoAsync(AcaoTransferencia acao, TransferenciaTipo lado, int idOperacao,
        CancellationToken cancellationToken = default)
    {
        var campo = lado == TransferenciaTipo.Origem ? CampoOperacaoOrigem : CampoOperacaoDestino;
        if (idOperacao == 0)
            return Falha(campo, MovimentoFinanceiroService.MsgOperacaoNaoInformada);

        var op = await cadastro.ObterOperacaoAsync(idOperacao, cancellationToken);
        if (op is null)
            return Falha(campo, MovimentoFinanceiroService.MsgOperacaoNaoEncontrada);

        if (lado == TransferenciaTipo.Origem)
        {
            if (acao is AcaoTransferencia.Contas or AcaoTransferencia.Saque or AcaoTransferencia.AplicacaoContaInvestimento
                or AcaoTransferencia.ResgateContaInvestimento)
            {
                if (op.IdTipoOperacao != (int)OperacaoTipo.Banco)
                    return Falha(campo, string.Format(PtBr, MsgOperacaoOrigemBanco, op.IdOperacao));    // VAL-E5-78

                var contaInvestimento = op.ContaInvestimento;
                if (acao is AcaoTransferencia.Contas or AcaoTransferencia.Saque or AcaoTransferencia.AplicacaoContaInvestimento)
                {
                    if (contaInvestimento)
                        return Falha(campo, MsgOperacaoOrigemInvestimentoDesmarcada);                    // VAL-E5-79
                }

                if (acao == AcaoTransferencia.ResgateContaInvestimento && !contaInvestimento)
                    return Falha(campo, MsgOperacaoOrigemInvestimentoMarcada);                           // VAL-E5-80
            }

            return ValidationResult.Ok();
        }

        if (acao is AcaoTransferencia.Contas or AcaoTransferencia.Deposito or AcaoTransferencia.AplicacaoContaInvestimento
            or AcaoTransferencia.ResgateContaInvestimento)
        {
            if (op.IdTipoOperacao != (int)OperacaoTipo.Banco)
                return Falha(campo, string.Format(PtBr, MsgOperacaoDestinoBanco, op.IdOperacao));       // VAL-E5-81

            var contaInvestimento = op.ContaInvestimento;
            if (acao is AcaoTransferencia.Contas or AcaoTransferencia.Deposito or AcaoTransferencia.ResgateContaInvestimento)
            {
                if (contaInvestimento)
                    return Falha(campo, MsgOperacaoDestinoInvestimentoDesmarcada);                       // VAL-E5-82
            }

            if (acao == AcaoTransferencia.AplicacaoContaInvestimento && !contaInvestimento)
                return Falha(campo, MsgOperacaoDestinoInvestimentoMarcada);                              // VAL-E5-83
        }

        return ValidationResult.Ok();
    }

    /// <summary>ValidarTransferencia (242-263): origem ≠ destino entre caixas / entre contas (VAL-E5-69); histórico obrigatório (VAL-E5-70).</summary>
    public static ValidationResult ValidarConfirmacao(AcaoTransferencia acao, int idCaixaBancoOrigem, int idCaixaBancoDestino, string? historico)
    {
        if (acao == AcaoTransferencia.Caixas || acao == AcaoTransferencia.Contas)
        {
            if (idCaixaBancoOrigem == idCaixaBancoDestino)
            {
                var s = acao == AcaoTransferencia.Caixas ? TextoEntreCaixas : TextoEntreContas;
                return Falha(CampoCaixaBancoOrigem, string.Format(PtBr, MsgOrigemDestinoIguais, s));
            }
        }

        if (string.IsNullOrEmpty(historico))
            return Falha(CampoHistorico, MsgHistorico);

        return ValidationResult.Ok();
    }

    private static ValidationResult Falha(string campo, string mensagem) => ValidationResult.Fail(new ValidationError(campo, mensagem));
}
