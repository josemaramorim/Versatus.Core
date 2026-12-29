namespace Versatus.AcessoGlobal.Domain.Location;

/// <summary>
/// Tipo de contato (GLOTIPOCONTATO) — legado acesso.global/TipoContato.cs. Rotina 80 (cadastro dinâmico).
/// Spec docs/spec_cadastro_tipo_contato.md.
/// </summary>
public class TipoContato
{
    public int IdTipoContato { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public bool Ativo { get; set; } = true;

    // Auditoria (OnBeforeExecutarPersistir) — OP-TC-01
    public int? IdUsuarioInclusao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
    public int? IdUsuarioAlteracao { get; set; }
    public DateTime? DataAlteracao { get; set; }
    public DateTime? HoraAlteracao { get; set; }
}
