using System.Collections.Generic;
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

/// <summary>Natureza jurídica (rotina 16) — spec_cadastro_natureza_grau. Códigos do GLOTIPOENUMERADO (VAL-NJ-02/03).</summary>
public sealed record SalvarNaturezaJuridicaDto(string? Descricao, string? Classificacao, bool Ativo, int? TipoNaturezaJuridica, int? IdTipoEnteGovernamental);

public sealed record NaturezaJuridicaResponseDto(
    int IdNaturezaJuridica, string Descricao, string? Classificacao, bool Ativo, int TipoNaturezaJuridica, int? IdTipoEnteGovernamental,
    int? IdUsuarioInclusao, DateTime? DataInclusao, DateTime? HoraInclusao,
    int? IdUsuarioAlteracao, DateTime? DataAlteracao, DateTime? HoraAlteracao);

/// <summary>Grau de instrução (rotina 142) — spec_cadastro_natureza_grau.</summary>
public sealed record SalvarGrauInstrucaoDto(string? Descricao, int CodigoGrauInstrucao, bool Ativo);

public sealed record GrauInstrucaoResponseDto(
    int IdGrauInstrucao, string Descricao, int CodigoGrauInstrucao, bool Ativo,
    int? IdUsuarioInclusao, DateTime? DataInclusao, DateTime? HoraInclusao,
    int? IdUsuarioAlteracao, DateTime? DataAlteracao, DateTime? HoraAlteracao);

/// <summary>Tipo específico de entidade (rotina 417) — spec_cadastro_tipo_especifico. FisicaJuridica: 2 ou 3 (VAL-TE-02).</summary>
public sealed record SalvarTipoEspecificoEntidadeDto(string? Descricao, bool Ativo, int? FisicaJuridica, bool AutoMarcarEntidadeFisicaJuridica);

public sealed record TipoEspecificoEntidadeResponseDto(
    int IdTipoEspecificoEntidade, string Descricao, bool Ativo, int FisicaJuridica, bool AutoMarcarEntidadeFisicaJuridica,
    int? IdUsuarioInclusao, DateTime? DataInclusao, DateTime? HoraInclusao,
    int? IdUsuarioAlteracao, DateTime? DataAlteracao, DateTime? HoraAlteracao);

/// <summary>CNAE (rotina 14) — spec_cadastro_cnae. A Classificação anterior não é gravada pela tela (OP-CN-03).</summary>
public sealed record SalvarCnaeDto(string? Descricao, string? Classificacao, bool Ativo);

public sealed record CnaeResponseDto(
    int IdCnae, string Descricao, string Classificacao, string? ClassificacaoAnterior, bool Ativo,
    int? IdUsuarioInclusao, DateTime? DataInclusao, DateTime? HoraInclusao,
    int? IdUsuarioAlteracao, DateTime? DataAlteracao, DateTime? HoraAlteracao);

/// <summary>Cadastros do papel Cliente (rotinas 40, 161, 41, 7, 38, 39) — spec_cadastros_cliente_grade.</summary>
public sealed record SalvarClienteConceitoDto(string? Descricao, bool Ativo, IReadOnlyList<int>? TiposFormaPagamento);

public sealed record ClienteConceitoResponseDto(
    int IdClienteConceito, string Descricao, bool Ativo, IReadOnlyList<int> TiposFormaPagamento,
    int? IdUsuarioInclusao, DateTime? DataInclusao, DateTime? HoraInclusao,
    int? IdUsuarioAlteracao, DateTime? DataAlteracao, DateTime? HoraAlteracao);

public sealed record SalvarTipoBemDto(string? Descricao, bool Ativo);

public sealed record TipoBemResponseDto(
    int IdTipoBem, string Descricao, bool Ativo,
    int? IdUsuarioInclusao, DateTime? DataInclusao, DateTime? HoraInclusao,
    int? IdUsuarioAlteracao, DateTime? DataAlteracao, DateTime? HoraAlteracao);

public sealed record SalvarMeioPublicidadeDto(string? Descricao, bool Ativo);

public sealed record MeioPublicidadeResponseDto(
    int IdMeioPublicidade, string Descricao, bool Ativo,
    int? IdUsuarioInclusao, DateTime? DataInclusao, DateTime? HoraInclusao,
    int? IdUsuarioAlteracao, DateTime? DataAlteracao, DateTime? HoraAlteracao);

public sealed record SalvarAreaVendaDto(string? Descricao, bool Ativo, int? IdComissionado);

public sealed record AreaVendaResponseDto(
    int IdAreaVenda, string Descricao, bool Ativo, int? IdComissionado, string? NomeComissionado,
    int? IdUsuarioInclusao, DateTime? DataInclusao, DateTime? HoraInclusao,
    int? IdUsuarioAlteracao, DateTime? DataAlteracao, DateTime? HoraAlteracao);

public sealed record SalvarRotaDto(string? Descricao, bool Ativo);

public sealed record RotaResponseDto(
    int IdRota, string Descricao, bool Ativo,
    int? IdUsuarioInclusao, DateTime? DataInclusao, DateTime? HoraInclusao,
    int? IdUsuarioAlteracao, DateTime? DataAlteracao, DateTime? HoraAlteracao);

/// <summary>Portador: a coluna é NOME, com o título "Descrição" no FormGrade.</summary>
public sealed record SalvarPortadorDto(string? Nome, bool Ativo);

public sealed record PortadorResponseDto(
    int IdPortador, string Nome, bool Ativo,
    int? IdUsuarioInclusao, DateTime? DataInclusao, DateTime? HoraInclusao,
    int? IdUsuarioAlteracao, DateTime? DataAlteracao, DateTime? HoraAlteracao);

/// <summary>Categoria (rotina 9) — spec_cadastro_categoria. Tipo vazio vale Analítica (construtor do legado).</summary>
public sealed record SalvarCategoriaDto(string? Descricao, bool Ativo, int? IdCategoriaPai, int? IdSinteticoAnalitico);

public sealed record CategoriaResponseDto(
    int IdCategoria, string Descricao, bool Ativo, int? IdCategoriaPai, string? DescricaoPai, int IdSinteticoAnalitico,
    int? IdUsuarioInclusao, DateTime? DataInclusao, DateTime? HoraInclusao,
    int? IdUsuarioAlteracao, DateTime? DataAlteracao, DateTime? HoraAlteracao);

/// <summary>Item do Lookup (Regra 20): o id como texto serve para a chave UF do Estado.</summary>
public sealed record CadastroLookupDto(string Id, string Descricao);
