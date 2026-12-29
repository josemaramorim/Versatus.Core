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

/// <summary>
/// RV-38a2 — cadastro rápido de cidade/bairro a partir do endereço (spec_cadastro_bairro_cidade v1.0, CR-D2): valores
/// iniciais da janela (OP-CR-03, 12, 13). <c>Bairro</c>: "EXTERIOR" quando for o caso; nulo nos outros.
/// </summary>
public sealed record CadastroRapidoDto(int? IdCidade, string? Cidade, string? Uf, int? IdPais, string? Cep, string? CodigoIBGE,
    string? Bairro);

/// <summary>OP-CR-13/14 ao trocar o país no modo Cidade. <c>LimparCidadeEBairro</c>: país da filial.</summary>
public sealed record TrocaPaisRapidoDto(string? Cep, string? CodigoIBGE, string? Uf, bool LimparCidadeEBairro, string? Bairro);

/// <summary>VAL-CR-01: mensagem informativa (não bloqueia); nula quando não se aplica.</summary>
public sealed record AvisoUfRapidoDto(string? Mensagem);

/// <summary>CR-D1: cidade nova e o primeiro bairro dela, gravados juntos (OP-CR-15).</summary>
public sealed record SalvarCidadeComBairroDto(string? Descricao, string? Uf, int? IdPais, string? Cep, string? CodigoIBGE,
    string? Bairro);

public sealed record CidadeComBairroResponseDto(CidadeResponseDto Cidade, BairroResponseDto Bairro);
