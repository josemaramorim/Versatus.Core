namespace Versatus.AcessoGlobal.Domain.Location;

/// <summary>
/// GLOCIDADE — Cidade.cs do legado (servidor/objeto de negócio/acesso.global). Spec: docs/spec_cadastro_cidade_bairro.md
/// v1.0 §3.1. Construtor do legado: Ativo marcado, tipo Cidade (1795).
/// </summary>
public class Cidade
{
    public int IdCidade { get; set; }
    public string Uf { get; set; } = string.Empty;
    public int IdPais { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public string? Cep { get; set; }
    public string? CodigoIBGE { get; set; }
    public string? Chave { get; set; }
    public int? CodigoCidade { get; set; }
    public int? CodigoCidadeSubdistrito { get; set; }
    public bool Ativo { get; set; } = true;
    public bool Sistema { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }

    /// <summary>GLOTIPOENUMERADO pai 1794 (1795 Cidade, 1796 Distrito, 1797 Povoado) — Regra 19.</summary>
    public int IdTipoCidade { get; set; } = TipoCidadePadrao;

    public const int TipoCidadePadrao = 1795;

    public Estado? Estado { get; set; }
    public Pais? Pais { get; set; }

    public int? IdUsuarioInclusao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
    public int? IdUsuarioAlteracao { get; set; }
    public DateTime? DataAlteracao { get; set; }
    public DateTime? HoraAlteracao { get; set; }
}
