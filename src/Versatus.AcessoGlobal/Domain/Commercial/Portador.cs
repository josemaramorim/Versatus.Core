using System;

namespace Versatus.AcessoGlobal.Domain.Commercial;

/// <summary>
/// Portador (GLOPORTADOR) — legado acesso.global/Portador.cs. Rotina 39 (cadastro em grade), por filial.
/// Spec docs/spec_cadastros_cliente_grade.md.
/// </summary>
public class Portador
{
    public int IdPortador { get; set; }
    /// <summary>Dependencia(DependenciaTipo.Filial): a filial logada.</summary>
    public int IdFilial { get; set; }
    public string Nome { get; set; } = string.Empty;
    public bool Ativo { get; set; } = true;

    // Auditoria (OnBeforeExecutarPersistir)
    public int? IdUsuarioInclusao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
    public int? IdUsuarioAlteracao { get; set; }
    public DateTime? DataAlteracao { get; set; }
    public DateTime? HoraAlteracao { get; set; }
}
