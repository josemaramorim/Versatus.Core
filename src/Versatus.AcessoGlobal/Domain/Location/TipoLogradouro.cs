namespace Versatus.AcessoGlobal.Domain.Location;

/// <summary>
/// Tipo de logradouro (GLOTIPOLOGRADOURO) — legado acesso.global/TipoLogradouro.cs. Rotina 19 (cadastro dinâmico).
/// Spec docs/spec_cadastro_dinamico.md.
/// </summary>
public class TipoLogradouro
{
    public int IdTipoLogradouro { get; set; }
    public string? Abreviacao { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public bool Ativo { get; set; } = true;

    // Auditoria (OnBeforeExecutarPersistir)
    public int? IdUsuarioInclusao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
    public int? IdUsuarioAlteracao { get; set; }
    public DateTime? DataAlteracao { get; set; }
    public DateTime? HoraAlteracao { get; set; }
}
