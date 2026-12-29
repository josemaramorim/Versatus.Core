using System;

namespace Versatus.AcessoGlobal.Domain.DTOs;

// Spec: docs/spec_cadastro_cidade_bairro.md v1.0 §3 — Cidade e Bairro.

public sealed record SalvarCidadeDto(string? Descricao, string? Uf, int? IdPais, string? Cep, string? CodigoIBGE, bool Ativo);

/// <summary><c>PermiteAlterar</c>: PermiteAlterarCidade do legado para o usuário logado (OP-CI-04).</summary>
public sealed record CidadeResponseDto(
    int IdCidade, string Descricao, string Uf, int IdPais, string? DescricaoPais, string? Cep, string? CodigoIBGE, bool Ativo,
    bool Sistema, bool PermiteAlterar, int IdTipoCidade,
    int? IdUsuarioInclusao, DateTime? DataInclusao, DateTime? HoraInclusao,
    int? IdUsuarioAlteracao, DateTime? DataAlteracao, DateTime? HoraAlteracao);

/// <summary>OP-CI-03 — o que o SetInfoPais do legado grava ao trocar o país.</summary>
public sealed record InfoPaisCidadeDto(string? Cep, string? CodigoIBGE, string? Uf);

public sealed record SalvarBairroDto(string? Descricao, int? IdCidade, bool Ativo);

/// <summary><c>Uf</c>: da cidade (OP-BA-02, vwlBairro). <c>PermiteAlterar</c>: PermiteAlterarBairro (OP-BA-03).</summary>
public sealed record BairroResponseDto(
    int IdBairro, string Descricao, int IdCidade, string? DescricaoCidade, string? Uf, bool Ativo, bool Sistema, bool PermiteAlterar,
    int? IdUsuarioInclusao, DateTime? DataInclusao, DateTime? HoraInclusao,
    int? IdUsuarioAlteracao, DateTime? DataAlteracao, DateTime? HoraAlteracao);
