using System;

namespace Versatus.AcessoGlobal.Domain.Commercial;

/// <summary>
/// MeioPublicidade (GLOMEIOPUBLICIDADE) — legado acesso.global/MeioPublicidade.cs. Rotina 41 (cadastro em grade).
/// Spec docs/spec_cadastros_cliente_grade.md.
/// </summary>
public class MeioPublicidade
{
    public int IdMeioPublicidade { get; set; }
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
