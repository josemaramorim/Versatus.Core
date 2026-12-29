namespace Versatus.AcessoGlobal.Domain.Location;

/// <summary>
/// CNAE (GLOCNAE) — legado acesso.global/Cnae.cs. Rotina 14 (FCnae). Spec docs/spec_cadastro_cnae.md.
/// </summary>
public class Cnae
{
    public int IdCnae { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public string Classificacao { get; set; } = string.Empty;
    /// <summary>Só a ferramenta UpdateCodigoCnae grava (troca de versão da tabela CNAE): a tela não mexe (OP-CN-03).</summary>
    public string? ClassificacaoAnterior { get; set; }
    public bool Ativo { get; set; } = true; // construtor do legado (OP-CN-02)

    // Auditoria (OnBeforeExecutarPersistir) — OP-CN-01
    public int? IdUsuarioInclusao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
    public int? IdUsuarioAlteracao { get; set; }
    public DateTime? DataAlteracao { get; set; }
    public DateTime? HoraAlteracao { get; set; }
}
