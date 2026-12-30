using System;

namespace Versatus.AcessoGlobal.Domain.Commercial;

/// <summary>
/// Rota (GLOROTA) — legado acesso.global/Rota.cs. Rotina 38 (cadastro em grade), por filial.
/// Spec docs/spec_cadastros_cliente_grade.md.
/// </summary>
public class Rota
{
    public int IdRota { get; set; }
    /// <summary>Dependencia(DependenciaTipo.Filial): a filial logada.</summary>
    public int IdFilial { get; set; }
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
