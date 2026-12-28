using System.Collections.Generic;

namespace Versatus.AcessoGlobal.Domain.DTOs;

// Spec: docs/spec_findiceeconomico.md §4 (E5-T09b0c0).

public sealed record SalvarIndiceEconomicoDto(
    string Descricao,
    string Sigla,
    bool Ativo,
    int? IdTipoIndice,
    int? IdTipoCorrecao,
    int? IdModoCorrecao,
    int CasasDecimais);

public sealed record IndiceEconomicoResponseDto(
    int IdIndiceEconomico,
    string Descricao,
    string Sigla,
    bool Ativo,
    int? IdTipoIndice,
    string? DescricaoTipoIndice,
    int? IdTipoCorrecao,
    string? DescricaoTipoCorrecao,
    int? IdModoCorrecao,
    string? DescricaoModoCorrecao,
    int CasasDecimais,
    string? MoedaSingular,
    string? MoedaPlural,
    bool PossuiValores);

public sealed record IndiceEconomicoLookupDto(
    int IdIndiceEconomico,
    string Descricao,
    string Sigla);

public sealed record OpcaoEnumeradoDto(int Id, string Descricao);

/// <summary>As três listas do formulário, pela ORDEM do banco (Regra 19).</summary>
public sealed record IndiceEconomicoEnumeradosDto(
    IReadOnlyList<OpcaoEnumeradoDto> TiposIndice,
    IReadOnlyList<OpcaoEnumeradoDto> TiposCorrecao,
    IReadOnlyList<OpcaoEnumeradoDto> ModosCorrecao);
