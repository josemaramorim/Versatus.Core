namespace Versatus.AcessoGlobal.Domain.Location;

/// <summary>
/// País (GLOPAIS) — legado acesso.global/Pais.cs. Rotina 48 (FPais). Spec docs/spec_cadastro_dinamico.md.
/// </summary>
public class Pais
{
    public int IdPais { get; set; }
    public string? CodigoBACEN { get; set; }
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
