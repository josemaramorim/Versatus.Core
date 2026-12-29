using Versatus.AcessoGlobal.Domain.Entities;

namespace Versatus.AcessoGlobal.Domain.Location;

/// <summary>
/// Tipo específico de entidade (GLOTIPOESPECIFICOENTIDADE) — legado acesso.global/TipoEspecificoEntidade.cs. Rotina 417
/// (FTipoEspecificoEntidade). Spec docs/spec_cadastro_tipo_especifico.md.
/// </summary>
public class TipoEspecificoEntidade
{
    public int IdTipoEspecificoEntidade { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public bool Ativo { get; set; } = true; // construtor do legado (OP-TE-02)
    /// <summary>"Sugerir física do tipo jurídica ?" — desmarcado quando FisicaJuridica é Jurídica (OP-TE-03).</summary>
    public bool AutoMarcarEntidadeFisicaJuridica { get; set; }
    /// <summary>"Disponível pessoa" (IDFISICAJURIDICA, GLOTIPOENUMERADO 2/3 — Regra 19).</summary>
    public EntidadeTipoPessoa FisicaJuridica { get; set; }

    // Auditoria (OnBeforeExecutarPersistir) — OP-TE-01
    public int? IdUsuarioInclusao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
    public int? IdUsuarioAlteracao { get; set; }
    public DateTime? DataAlteracao { get; set; }
    public DateTime? HoraAlteracao { get; set; }
}
