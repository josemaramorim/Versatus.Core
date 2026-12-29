namespace Versatus.AcessoGlobal.Domain.Location;

/// <summary>
/// GLOBAIRRO — Bairro.cs do legado. Spec: docs/spec_cadastro_cidade_bairro.md v1.0 §3.1. Construtor do legado: Ativo
/// marcado.
/// </summary>
public class Bairro
{
    public int IdBairro { get; set; }
    public int IdCidade { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public string? Chave { get; set; }
    public bool Ativo { get; set; } = true;
    public bool Sistema { get; set; }

    public Cidade? Cidade { get; set; }

    public int? IdUsuarioInclusao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
    public int? IdUsuarioAlteracao { get; set; }
    public DateTime? DataAlteracao { get; set; }
    public DateTime? HoraAlteracao { get; set; }
}
