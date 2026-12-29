namespace Versatus.AcessoGlobal.Domain.Location;

/// <summary>
/// Estado (GLOESTADO, chave UF) — legado acesso.global/Estado.cs. Rotina 15 (FEstado). A tabela não tem país.
/// Spec docs/spec_cadastro_dinamico.md.
/// </summary>
public class Estado
{
    public string Uf { get; set; } = string.Empty;
    /// <summary>IDSEQUENCIALESTADO (anulável no banco), pelo sequencial "SequencialEstado".</summary>
    public int? IdSequencialEstado { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public string CodigoIBGE { get; set; } = string.Empty;
    public bool Ativo { get; set; } = true;
    public bool ExigeIdentificacaoTecnico { get; set; }
    public bool ExigeRegistroSistema { get; set; }

    // Auditoria (OnBeforeExecutarPersistir)
    public int? IdUsuarioInclusao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
    public int? IdUsuarioAlteracao { get; set; }
    public DateTime? DataAlteracao { get; set; }
    public DateTime? HoraAlteracao { get; set; }
}
