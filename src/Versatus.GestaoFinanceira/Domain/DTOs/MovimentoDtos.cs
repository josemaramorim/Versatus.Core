using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.DTOs;

// Movimento financeiro (E5-T07a) — contracts/movimento.md.

/// <summary>
/// Filtros da listagem do lançamento manual (FMovimentoCaixaBanco → IMovimentoFinanceiroConsulta). Texto procura no
/// documento e no histórico. A filial vem do usuário logado.
/// </summary>
public sealed record FiltroMovimentoDto(
    int? IdCaixaBanco = null,
    DateTime? DataInicial = null,
    DateTime? DataFinal = null,
    SituacaoMovimento? Situacao = null,
    NaturezaTipo? Natureza = null,
    string? Texto = null,
    int Page = 1,
    int Limit = 10);

/// <summary>Uma linha da view VWLMOVIMENTOFINANCEIRO (MovimentoFinanceiroConsulta do legado), com as mesmas colunas.</summary>
public sealed record MovimentoListaDto(
    int IdMovimentoFinanceiro,
    int IdFilial,
    int IdCaixaBanco,
    string DescricaoCaixaBanco,
    int IdOperacao,
    int? IdEntidade,
    string? NomeEntidade,
    DateTime DataMovimento,
    DateTime? DataInclusao,
    string? Documento,
    string? Historico,
    NaturezaTipo IdNatureza,
    decimal Valor,
    SituacaoMovimento IdSituacao,
    string DescricaoSituacao,
    ProcessoOrigem? IdProcessoOrigem,
    string DescricaoProcessoOrigem,
    int? IdOrigem);

/// <summary>O movimento gravado, com todas as colunas de FINMOVIMENTO.</summary>
public sealed record MovimentoDto(
    int IdMovimentoFinanceiro,
    int IdFilial,
    int IdCaixaBanco,
    int IdOperacao,
    DateTime DataMovimento,
    string? Historico,
    NaturezaTipo IdNatureza,
    decimal Valor,
    string? Documento,
    SituacaoMovimento IdSituacao,
    bool Conciliado,
    DateTime? DataConciliacao,
    DateTime? DataEfetivacaoConciliacao,
    DateTime? HoraEfetivacaoConciliacao,
    int? IdUsuarioEfetivacaoConciliacao,
    DateTime? DataDesconciliacao,
    DateTime? HoraDesconciliacao,
    int? IdUsuarioDesconciliacao,
    bool ExtratoAutomatico,
    ProcessoOrigem? IdProcessoOrigem,
    int? IdOrigem,
    int? IdOrigemTransacao,
    ProcessoOrigem? IdProcessoOrigemTransacao,
    int? IdDominioPeriodo,
    int? IdEntidade,
    bool LancaMovtoEntidade,
    NaturezaTipo? IdNaturezaEntidade,
    int? TipoEntidade,
    int? IdUsuarioInclusao,
    DateTime? DataInclusao,
    DateTime? HoraInclusao);

/// <summary>
/// O movimento em edição na tela: os campos que o usuário vê e que os valores padrão alteram. Na alteração, a tela
/// devolve o movimento como recebeu, só com histórico, documento e entidade mudados (VAL-E5-95). Situação, domínio e
/// auditoria são do servidor.
/// </summary>
public sealed record MovimentoEdicaoDto(
    int IdMovimentoFinanceiro,
    int IdCaixaBanco,
    int IdOperacao,
    DateTime DataMovimento,
    string? Historico,
    NaturezaTipo IdNatureza,
    decimal Valor,
    string? Documento,
    bool Conciliado = false,
    DateTime? DataConciliacao = null,
    int? IdEntidade = null,
    bool LancaMovtoEntidade = false,
    NaturezaTipo? IdNaturezaEntidade = null,
    int? TipoEntidade = null,
    ProcessoOrigem? IdProcessoOrigem = ProcessoOrigem.CaixaBanco);

/// <param name="ConfirmarSaldo">DÚVIDA-E5-12: a tela já confirmou o valor acima do saldo do período (VAL-E5-26).</param>
/// <param name="RateioInformado">O pedido traz rateio (porta pendente do MOD-02: recusado).</param>
public sealed record GravarMovimentoDto(MovimentoEdicaoDto Movimento, bool ConfirmarSaldo = false, bool RateioInformado = false);

/// <summary>Valores padrão: troca da conta ou da operação (Id = a nova).</summary>
public sealed record EdicaoMovimentoIdDto(MovimentoEdicaoDto Movimento, int Id);

/// <summary>Valores padrão: troca da natureza do movimento ou da natureza da entidade.</summary>
public sealed record EdicaoMovimentoNaturezaDto(MovimentoEdicaoDto Movimento, NaturezaTipo? Natureza);

/// <summary>Valores padrão: liga ou desliga o movimento de entidade.</summary>
public sealed record EdicaoMovimentoLancaEntidadeDto(MovimentoEdicaoDto Movimento, bool LancaMovtoEntidade);

/// <summary>Recálculo do saldo financeiro (FRecalculoSaldoFinanceiro).</summary>
/// <summary>Aba Cheque do lançamento manual (FMovimentoCaixaBanco.AtivarChequeEmitido 1717-1737) — E5-T09a.</summary>
public sealed record ChequeEmitidoMovimentoDto(int Cheque, DateTime? DataVencimento, string? Nominal);

public sealed record RecalcularSaldoDto(DateTime? Data, int? IdCaixaBanco, bool TodasContasCaixa, bool TodasContasBanco);
