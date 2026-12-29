using System;

namespace Versatus.AcessoGlobal.Domain.DTOs;

// Spec: docs/spec_cadastro_dinamico.md §3 — País, Estado e Tipo de logradouro.

public sealed record SalvarPaisDto(string? Descricao, string? Abreviacao, string? CodigoBACEN, bool Ativo);

public sealed record PaisResponseDto(
    int IdPais, string Descricao, string? Abreviacao, string? CodigoBACEN, bool Ativo,
    int? IdUsuarioInclusao, DateTime? DataInclusao, DateTime? HoraInclusao,
    int? IdUsuarioAlteracao, DateTime? DataAlteracao, DateTime? HoraAlteracao);

public sealed record SalvarEstadoDto(
    string? Uf, string? Descricao, string? CodigoIBGE, bool ExigeIdentificacaoTecnico, bool ExigeRegistroSistema, bool Ativo);

public sealed record EstadoResponseDto(
    string Uf, int? IdSequencialEstado, string Descricao, string CodigoIBGE, bool ExigeIdentificacaoTecnico,
    bool ExigeRegistroSistema, bool Ativo,
    int? IdUsuarioInclusao, DateTime? DataInclusao, DateTime? HoraInclusao,
    int? IdUsuarioAlteracao, DateTime? DataAlteracao, DateTime? HoraAlteracao);

public sealed record SalvarTipoLogradouroDto(string? Descricao, string? Abreviacao, bool Ativo);

public sealed record TipoLogradouroResponseDto(
    int IdTipoLogradouro, string Descricao, string? Abreviacao, bool Ativo,
    int? IdUsuarioInclusao, DateTime? DataInclusao, DateTime? HoraInclusao,
    int? IdUsuarioAlteracao, DateTime? DataAlteracao, DateTime? HoraAlteracao);

/// <summary>Tipo de contato (rotina 80) — spec_cadastro_tipo_contato.</summary>
public sealed record SalvarTipoContatoDto(string? Descricao, bool Ativo);

public sealed record TipoContatoResponseDto(
    int IdTipoContato, string Descricao, bool Ativo,
    int? IdUsuarioInclusao, DateTime? DataInclusao, DateTime? HoraInclusao,
    int? IdUsuarioAlteracao, DateTime? DataAlteracao, DateTime? HoraAlteracao);

/// <summary>Item do Lookup (Regra 20): o id como texto serve para a chave UF do Estado.</summary>
public sealed record CadastroLookupDto(string Id, string Descricao);
