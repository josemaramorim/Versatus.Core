using System;

namespace Versatus.AcessoGlobal.Domain.Commercial;

/// <summary>
/// AreaVenda (GLOAREAVENDA) — legado acesso.global/AreaVenda.cs. Rotina 7 (cadastro em grade), por filial.
/// Spec docs/spec_cadastros_cliente_grade.md.
/// </summary>
public class AreaVenda
{
    public int IdAreaVenda { get; set; }
    /// <summary>Dependencia(DependenciaTipo.Filial): a filial logada.</summary>
    public int IdFilial { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public bool Ativo { get; set; } = true;
    /// <summary>IDGLOCOMISSIONADO (opcional) — IComissionadoConsulta no legado; sem cadastro no sistema novo (PX-32).</summary>
    public int? IdComissionado { get; set; }

    // Auditoria (OnBeforeExecutarPersistir)
    public int? IdUsuarioInclusao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
    public int? IdUsuarioAlteracao { get; set; }
    public DateTime? DataAlteracao { get; set; }
    public DateTime? HoraAlteracao { get; set; }
}
