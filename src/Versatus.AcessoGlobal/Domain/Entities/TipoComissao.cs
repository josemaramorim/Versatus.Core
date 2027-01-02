namespace Versatus.AcessoGlobal.Domain.Entities;

/// <summary>
/// Tipo de comissão (papéis comuns, tarefa 3, MOD-02). Origem: servidor/objeto de negócio/acesso.global/TipoComissao.cs.
/// Tabela: GloTipoComissao. Spec: docs/spec_ftipocomissao.md.
/// </summary>
public class TipoComissao
{
    /// <summary>IDGLOTIPOCOMISSAO — sequencial "TipoComissao" (AutoSequencial do legado).</summary>
    public int IdTipoComissao { get; set; }

    public string Descricao { get; set; } = string.Empty;

    /// <summary>TC-01: novo = ativo.</summary>
    public bool Ativo { get; set; } = true;

    /// <summary>TC-01: novo = 100. As três colunas aceitam nulo no banco (nulo = 0, como o double do legado).</summary>
    public decimal? PercentualVenda { get; set; } = 100m;

    public decimal? PercentualRecebimento { get; set; } = 0m;

    /// <summary>TC-06/TC-D2: escondido na tela, mas entra na soma.</summary>
    public decimal? PercentualPedido { get; set; } = 0m;

    public int? IdUsuarioInclusao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
    public int? IdUsuarioAlteracao { get; set; }
    public DateTime? DataAlteracao { get; set; }
    public DateTime? HoraAlteracao { get; set; }
}

/// <summary>
/// Regra do tipo de comissão. Origem: acesso.global/TipoComissaoRegra.cs. Tabela: GloTipoComissaoRegra.
/// USAEQUIPE não está na classe do legado: é gravada sempre 0 (TC-D5).
/// </summary>
public class TipoComissaoRegra
{
    /// <summary>IDGLOTIPOCOMISSAOREGRA — sequencial "TipoComissaoRegra".</summary>
    public int IdTipoComissaoRegra { get; set; }
    public int IdTipoComissao { get; set; }
    public int Prioridade { get; set; }
    public int ValorBinario { get; set; }

    public bool UtilizaPercentualPadrao { get; set; }
    public bool AssumirPercentual { get; set; }
    public bool SairRegraComissao { get; set; }

    public bool UsaComissionado { get; set; }
    public bool UsaEstoque { get; set; }
    public bool UsaTabelaPreco { get; set; }
    public bool UsaGrupo { get; set; }
    public bool UsaEstado { get; set; }
    public bool UsaQtde { get; set; }
    public bool UsaValor { get; set; }
    public bool UsaCondicaoPagamento { get; set; }
    public bool UsaAreaVenda { get; set; }
    public bool UsaTipoComissao { get; set; }
    /// <summary>USADESCONTO e USAACRESCIMO aceitam nulo no banco (nulo = false).</summary>
    public bool? UsaDesconto { get; set; }
    public bool? UsaAcrescimo { get; set; }
    public bool UsaLinha { get; set; }
    public bool UsaFabricante { get; set; }

    /// <summary>USAEQUIPE — fora da classe do legado; sempre false (0).</summary>
    public bool UsaEquipe { get; set; }
}
