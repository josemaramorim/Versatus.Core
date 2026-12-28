using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Application.Ports;

// Portas do movimento do caixa/banco (E5-T04b1). Mesma política do E4 (D2 da análise do E5): leitura simples do
// MOD-02 tem adapter SQL só leitura; o rateio do MOD-02, ainda não migrado, tem implementação pendente que só
// recusa quando a regra se aplica.

/// <summary>
/// Operação do movimento: GLOOPERACAO + a operação padrão do tipo (GLOOPERACAOCAIXA ou GLOOPERACAOBANCO —
/// Operacao.OperacaoPadrao como OperacaoCaixaBanco/OperacaoBanco) + a regra de rateio da filial (GLOOPERACAOFILIAL).
/// </summary>
/// <param name="IdTipoOperacao">GLOOPERACAO.IDGLOTIPOOPERACAO (OperacaoTipo: Caixa = 1, Banco = 2, …).</param>
/// <param name="PossuiOperacaoCaixaBanco">Se existe a linha da operação padrão de caixa/banco (OperacaoPadrao as IOperacaoCaixaBanco).</param>
/// <param name="Cheque">GLOOPERACAOBANCO.CHEQUE (falso fora do banco).</param>
/// <param name="ContaInvestimento">GLOOPERACAOBANCO.CONTAINVESTIMENTO (falso fora do banco).</param>
/// <param name="LancaConciliado">GLOOPERACAOBANCO.LANCACONCILIADO (falso fora do banco).</param>
/// <param name="TemRegraRateio">GLOOPERACAOFILIAL.IDGLOREGRARATEIO preenchido na filial do usuário.</param>
public sealed record OperacaoMovimentoInfo(
    int IdOperacao,
    int IdTipoOperacao,
    bool PossuiOperacaoCaixaBanco,
    NaturezaTipo? IdNatureza,
    string? TextoHistoricoPadrao,
    bool LancaMovtoEntidade,
    int? TipoEntidade,
    NaturezaTipo? IdNaturezaEntidade,
    bool Adiantamento,
    bool Cheque,
    bool ContaInvestimento,
    bool LancaConciliado,
    bool TemRegraRateio);

/// <summary>Cadastros do MOD-02 lidos pelo movimento (só leitura).</summary>
public interface IMovimentoCadastroConsulta
{
    Task<OperacaoMovimentoInfo?> ObterOperacaoAsync(int idOperacao, CancellationToken cancellationToken = default);

    /// <summary>Entidade.GetTipoEntidade (Entidade.cs:2306-2357): os EntidadeTipo dos papéis marcados em GLOENTIDADE.</summary>
    Task<IReadOnlyList<int>> ListarTiposDaEntidadeAsync(int idEntidade, CancellationToken cancellationToken = default);

    /// <summary>FormaPagamento.RetornarFormaTipo (FormaPagamento.cs:883-893): existe forma GLOFORMAPAGAMENTO do tipo.</summary>
    Task<bool> ExisteFormaPagamentoDoTipoAsync(FormaPagtoTipo tipo, CancellationToken cancellationToken = default);

    /// <summary>
    /// GestaoFinanceiraFactory.ValidarCaixaBancoUsuario (GestaoFinanceiraFactory.cs:500-526), parte da consulta: a coluna
    /// USUARIO da VWLCAIXABANCOUSUARIO (filial, conta) contém <c>|{idUsuario}|</c>. Sem linha ou USUARIO vazio = falso.
    /// </summary>
    Task<bool> CaixaBancoVinculadoUsuarioAsync(int idCaixaBanco, int idUsuario, CancellationToken cancellationToken = default);

    /// <summary>Usuario.UsuarioLiberado (Usuario.cs:1276-1283): usuário master (id 1) ou NOMEACESSO = 'SUPORTEVERSATUS' (sem caixa).</summary>
    Task<bool> UsuarioLiberadoAsync(int idUsuario, CancellationToken cancellationToken = default);

    /// <summary>
    /// MovimentoFinanceiro.RetornarChequeEmitido (1928-1938) → ChequeEmitidoMovto (FINCHEQUEEMITIDOMOVTO, IDORIGEM do
    /// movimento) com os dados do talão (CarregarDadosTalaoCheque 427-438: FINTALAOCHEQUE pela conta e pelo cheque).
    /// </summary>
    Task<ChequeEmitidoMovimentoInfo?> ObterChequeEmitidoAsync(int idChequeEmitidoMovto, CancellationToken cancellationToken = default);
}

/// <summary>Os dados do cheque emitido mostrados na aba Cheque do lançamento manual (FMovimentoCaixaBanco.AtivarChequeEmitido).</summary>
public sealed record ChequeEmitidoMovimentoInfo(int Cheque, DateTime? DataVencimento, string? Nominal);

/// <summary>
/// Rateio do movimento (RateioMovto, MOD-02 — CLR-01, ainda não migrado). VAL-E5-20: MovimentoFinanceiro.ValidarRateio
/// só com origem CaixaBanco. Decisão D2 (2026-12-25): recusa só quando a regra se aplica — a operação tem regra de
/// rateio na filial ou o rateio foi informado.
/// </summary>
public interface IRateioMovimentoPorta
{
    Task<ValidationResult> ValidarAsync(MovimentoFinanceiro movimento, OperacaoMovimentoInfo? operacao, bool rateioInformado,
        CancellationToken cancellationToken = default);
}
