using System;

namespace Versatus.AcessoGlobal.Domain.Entities;

/// <summary>
/// Tipo de documento financeiro (E5-T09b0b, MOD-02).
/// Origem: servidor/objeto de negócio/acesso.global/TipoDocumento.cs (legado).
/// Tabela: GloTipoDocumento. Spec: docs/spec_ftipodocumento.md.
/// IDGLOSERIEDOCUMENTO fica fora: o objeto e a tela do legado não usam a coluna.
/// </summary>
public class TipoDocumento
{
    /// <summary>IDGLOTIPODOCUMENTO — sequencial "TipoDocumento" (AutoSequencial do legado).</summary>
    public int IdTipoDocumento { get; set; }

    public string Descricao { get; set; } = string.Empty;

    public string SiglaDocumento { get; set; } = string.Empty;

    /// <summary>Construtor do legado: novo = ativo.</summary>
    public bool Ativo { get; set; } = true;

    /// <summary>"Gerar sequencial": o número do documento financeiro do tipo vem do sequencial "Documento{Id}" por filial.</summary>
    public bool Sequencial { get; set; }

    /// <summary>
    /// IDDISPONIBILIDADE — GLOTIPOENUMERADO pai 465 (Regra 19: os 4 códigos batem com o DisponibilidadeTipoDocumento,
    /// mas o código é conferido contra o banco na gravação). Construtor do legado: Ambos (468).
    /// </summary>
    public int IdDisponibilidade { get; set; } = 468;

    // Auditoria (OnBeforeExecutarPersistir:71-87)
    public int? IdUsuarioInclusao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
    public int? IdUsuarioAlteracao { get; set; }
    public DateTime? DataAlteracao { get; set; }
    public DateTime? HoraAlteracao { get; set; }
}
