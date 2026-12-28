using System;

namespace Versatus.AcessoGlobal.Domain.DTOs;

// Spec: docs/spec_ftipodocumento.md §4 (E5-T09b0b).

public sealed record SalvarTipoDocumentoDto(
    string Descricao,
    string SiglaDocumento,
    bool Ativo,
    bool Sequencial,
    int IdDisponibilidade);

public sealed record TipoDocumentoResponseDto(
    int IdTipoDocumento,
    string Descricao,
    string SiglaDocumento,
    bool Ativo,
    bool Sequencial,
    bool SequencialIniciado,
    int IdDisponibilidade,
    string? DescricaoDisponibilidade,
    int? IdUsuarioInclusao,
    DateTime? DataInclusao,
    DateTime? HoraInclusao,
    int? IdUsuarioAlteracao,
    DateTime? DataAlteracao,
    DateTime? HoraAlteracao);

public sealed record TipoDocumentoLookupDto(
    int IdTipoDocumento,
    string Descricao,
    string SiglaDocumento,
    int IdDisponibilidade);

/// <summary>Disponibilidade do GLOTIPOENUMERADO pai 465, pela ORDEM do banco (Regra 19).</summary>
public sealed record TipoDocumentoDisponibilidadeDto(
    int IdDisponibilidade,
    string Descricao);
