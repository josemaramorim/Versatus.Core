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
