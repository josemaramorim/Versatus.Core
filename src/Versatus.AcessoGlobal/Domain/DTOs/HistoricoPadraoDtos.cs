using System;
using System.Collections.Generic;

namespace Versatus.AcessoGlobal.Domain.DTOs;

// Spec: docs/spec_fhistoricopadrao.md §4 (E5-T09b0a).

public sealed record SalvarHistoricoPadraoDto(
    string Descricao,
    bool Ativo,
    int? IdProcesso,
    string? TextoPadrao);

public sealed record HistoricoPadraoResponseDto(
    int IdHistoricoPadrao,
    string Descricao,
    bool Ativo,
    int? IdProcesso,
    string? DescricaoProcesso,
    string? TextoPadrao,
    int? IdUsuarioInclusao,
    DateTime? DataInclusao,
    DateTime? HoraInclusao,
    int? IdUsuarioAlteracao,
    DateTime? DataAlteracao,
    DateTime? HoraAlteracao);

public sealed record HistoricoPadraoLookupDto(
    int IdHistoricoPadrao,
    string Descricao,
    int? IdProcesso,
    string? TextoPadrao);

/// <summary>Processo do GLOTIPOENUMERADO pai 129 (ou o 0), com os campos do catálogo (HP-B1).</summary>
public sealed record HistoricoPadraoProcessoDto(
    int IdProcesso,
    string Descricao,
    IReadOnlyList<string> Campos);
