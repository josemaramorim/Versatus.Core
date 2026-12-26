using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.DTOs;

// Cadastro do item financeiro (E5-T04a) — FINITEMFINANCEIRO + FINITEMFINANCEIROOPERACAO.

public sealed record FiltroItemFinanceiroDto(string? Texto = null, bool? Ativo = null, int Page = 1, int Limit = 10);

public sealed record ItemFinanceiroListaDto(
    int IdItemFinanceiro,
    string Descricao,
    NaturezaTipo IdNatureza,
    CalculoItemFinanceiro IdCalculo,
    decimal Valor,
    bool Padrao,
    bool Ativo);

public sealed record ItemFinanceiroOperacaoDto(
    int IdOperacao,
    int IdFilial,
    int? IdClasse,
    int? IdHistoricoPadrao);

public sealed record ItemFinanceiroDto(
    int IdItemFinanceiro,
    string Descricao,
    NaturezaTipo IdNatureza,
    CalculoItemFinanceiro IdCalculo,
    ItemFinanceiroAplicar IdAplicar,
    ItemFinanceiroAplicacao IdAplicacao,
    int? Dias,
    decimal Valor,
    bool? AplicarComissao,
    int? IdIndiceEconomico,
    int? IdOperacao,
    bool Padrao,
    bool Ativo,
    bool Composto,
    bool ConsideraDiasCalculo,
    IReadOnlyList<ItemFinanceiroOperacaoDto> Operacoes);

/// <summary>
/// Linha de operação a gravar. <c>IdFilial</c> nulo = filial do usuário (linha nova, como o ambiente do legado);
/// <c>IdOperacaoGravada</c> = operação da linha já salva que está sendo editada (VAL-E5-57).
/// </summary>
public sealed record SalvarItemFinanceiroOperacaoDto(
    int IdOperacao,
    int? IdFilial = null,
    int? IdClasse = null,
    int? IdHistoricoPadrao = null,
    int? IdOperacaoGravada = null);

public sealed record SalvarItemFinanceiroDto(
    string Descricao,
    NaturezaTipo IdNatureza,
    CalculoItemFinanceiro IdCalculo,
    ItemFinanceiroAplicar IdAplicar,
    ItemFinanceiroAplicacao IdAplicacao,
    int? Dias,
    decimal Valor,
    bool? AplicarComissao,
    int? IdIndiceEconomico,
    int? IdOperacao,
    bool Padrao,
    bool Ativo,
    bool Composto,
    bool ConsideraDiasCalculo,
    IReadOnlyList<SalvarItemFinanceiroOperacaoDto>? Operacoes = null);
