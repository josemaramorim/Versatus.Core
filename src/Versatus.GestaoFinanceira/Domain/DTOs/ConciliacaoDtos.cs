using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.DTOs;

// Conciliação bancária (E5-T04b2) — filtros de FConciliacaoBancaria.cs (legado).

/// <summary>comboBoxOpcao do FiltrarAdicionar: 0 = cheque emitido, 1 = lançamento pendente, 2 = ambos.</summary>
public enum OpcaoMovimentoConciliacao
{
    ChequeEmitido = 0,
    LancamentoPendente = 1,
    Ambos = 2,
}

/// <summary>Filtro dos movimentos a conciliar (FiltrarAdicionar 209-306, OP-E5-42).</summary>
public sealed record FiltroMovimentoAConciliarDto(
    int IdCaixaBanco,
    OpcaoMovimentoConciliacao Opcao = OpcaoMovimentoConciliacao.Ambos,
    string? Documento = null,
    DateTime? DataInicial = null,
    DateTime? DataFinal = null,
    decimal? ValorInicial = null,
    decimal? ValorFinal = null,
    NaturezaTipo? Natureza = null);

// E5-T07b — contracts/movimento.md §Conciliação bancária.

/// <summary>Um movimento da grade da conciliação: marcado concilia, desmarcado desconcilia (Q18).</summary>
public sealed record MovimentoConciliacaoDto(int IdMovimentoFinanceiro, bool Marcado);

/// <summary>Gravação da conciliação em lote (OP-E5-41) e cálculo dos totais da tela (CALC-E5-24).</summary>
public sealed record ConciliarMovimentosDto(int? IdCaixaBanco, DateTime? DataConciliacao, IReadOnlyList<MovimentoConciliacaoDto>? Movimentos);

/// <summary>Conciliação ou desconciliação de um movimento (OP-E5-04).</summary>
public sealed record ConciliarMovimentoDto(bool Marcado, DateTime? DataConciliacao);

/// <summary>Totais da tela de conciliação (CALC-E5-24).</summary>
public sealed record TotalConciliacaoDto(decimal SaldoAnterior, int QtdeMarcada, decimal TotalMarcado, decimal NovoSaldo);
