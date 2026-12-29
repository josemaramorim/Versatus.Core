namespace Versatus.AcessoGlobal.Domain.Location;

/// <summary>
/// Grau de instrução (RHGRAUINSTRUCAO) — legado Gestao.RH/GrauInstrucao.cs, rotina 142 (cadastro dinâmico). Da Gestão RH
/// (MOD-09), aqui no Acesso Global até o MOD-09 existir (GI-D1). Spec docs/spec_cadastro_natureza_grau.md.
/// </summary>
public class GrauInstrucao
{
    public int IdGrauInstrucao { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public int CodigoGrauInstrucao { get; set; }
    public bool Ativo { get; set; } = true; // construtor do legado (OP-GI-02)

    // Auditoria (OnBeforeExecutarPersistir)
    public int? IdUsuarioInclusao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
    public int? IdUsuarioAlteracao { get; set; }
    public DateTime? DataAlteracao { get; set; }
    public DateTime? HoraAlteracao { get; set; }
}
