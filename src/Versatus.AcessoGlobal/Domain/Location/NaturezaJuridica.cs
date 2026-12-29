namespace Versatus.AcessoGlobal.Domain.Location;

/// <summary>
/// Natureza jurídica (GLONATUREZAJURIDICA) — legado acesso.global/NaturezaJuridica.cs (snapshot) + banco de uma versão
/// mais nova (rotina 16 FNaturezaJuridica, IDTIPOENTEGOVERNAMENTAL). Spec docs/spec_cadastro_natureza_grau.md.
/// </summary>
public class NaturezaJuridica
{
    public int IdNaturezaJuridica { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public string? Classificacao { get; set; }
    public bool Ativo { get; set; } = true; // construtor do legado (OP-NJ-02)
    /// <summary>"Tipo natureza": GLOTIPOENUMERADO pai 920 (921, 922, 923, 2046, 2047 — Regra 19: int, lista do banco).</summary>
    public int TipoNaturezaJuridica { get; set; }
    /// <summary>"Tipo ente governamental": GLOTIPOENUMERADO pai 2041; só com o tipo 2046 (NJ-D1).</summary>
    public int? IdTipoEnteGovernamental { get; set; }

    // Auditoria (OnBeforeExecutarPersistir)
    public int? IdUsuarioInclusao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
    public int? IdUsuarioAlteracao { get; set; }
    public DateTime? DataAlteracao { get; set; }
    public DateTime? HoraAlteracao { get; set; }
}
