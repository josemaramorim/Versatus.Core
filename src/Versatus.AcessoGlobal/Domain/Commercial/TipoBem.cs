using System;

namespace Versatus.AcessoGlobal.Domain.Commercial;

/// <summary>
/// TipoBem (GLOTIPOBEM) — legado acesso.global/TipoBem.cs. Rotina 161 (cadastro em grade).
/// Spec docs/spec_cadastros_cliente_grade.md.
/// </summary>
public class TipoBem
{
    public int IdTipoBem { get; set; }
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
