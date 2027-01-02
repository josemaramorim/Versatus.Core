using System;
using System.Collections.Generic;

namespace Versatus.AcessoGlobal.Domain.DTOs;

// Spec: docs/spec_ftipocomissao.md v1.0 (TC-D1..TC-D8).

/// <summary>Regra do tipo de comissão (TR-01). IdTipoComissaoRegra = 0: regra nova.</summary>
public sealed record TipoComissaoRegraDto
{
    public int IdTipoComissaoRegra { get; init; }
    public int Prioridade { get; init; }
    public int ValorBinario { get; init; }
    public bool UtilizaPercentualPadrao { get; init; }
    public bool AssumirPercentual { get; init; }
    public bool SairRegraComissao { get; init; }
    public bool UsaComissionado { get; init; }
    public bool UsaEstoque { get; init; }
    public bool UsaTabelaPreco { get; init; }
    public bool UsaGrupo { get; init; }
    public bool UsaEstado { get; init; }
    public bool UsaQtde { get; init; }
    public bool UsaValor { get; init; }
    public bool UsaCondicaoPagamento { get; init; }
    public bool UsaAreaVenda { get; init; }
    public bool UsaTipoComissao { get; init; }
    public bool UsaDesconto { get; init; }
    public bool UsaAcrescimo { get; init; }
    public bool UsaLinha { get; init; }
    public bool UsaFabricante { get; init; }
}

public sealed record SalvarTipoComissaoDto
{
    public string? Descricao { get; init; }
    public bool Ativo { get; init; } = true;
    public decimal PercentualVenda { get; init; }
    public decimal PercentualRecebimento { get; init; }
    public decimal PercentualPedido { get; init; }
    /// <summary>TC-D6: null = não mexe nas regras gravadas.</summary>
    public List<TipoComissaoRegraDto>? Regras { get; init; }
}

public sealed record TipoComissaoResponseDto
{
    public int IdTipoComissao { get; init; }
    public string Descricao { get; init; } = string.Empty;
    public bool Ativo { get; init; }
    public decimal PercentualVenda { get; init; }
    public decimal PercentualRecebimento { get; init; }
    public decimal PercentualPedido { get; init; }
    public string? UsuarioInclusao { get; init; }
    public DateTime? DataInclusao { get; init; }
    public DateTime? HoraInclusao { get; init; }
    public string? UsuarioAlteracao { get; init; }
    public DateTime? DataAlteracao { get; init; }
    public DateTime? HoraAlteracao { get; init; }
    public List<TipoComissaoRegraDto> Regras { get; init; } = new();
    /// <summary>TC-08: aviso da gravação (não impede).</summary>
    public string? Aviso { get; init; }
}

/// <summary>TC-07/TC-08: valor do parâmetro CalculoComissao da filial logada (null = sem valor).</summary>
public sealed record TipoComissaoContextoDto(int? CalculoComissao, bool MostraRegras);
