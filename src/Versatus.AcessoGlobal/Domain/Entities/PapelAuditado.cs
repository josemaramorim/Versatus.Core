namespace Versatus.AcessoGlobal.Domain.Entities;

/// <summary>
/// Base dos papéis simples da Entidade (Prospecto, Outro, Contador) — docs/spec_entidade_prospecto_outro_contador.md
/// v1.0. O id é o da entidade; Ativo e a auditoria de inclusão/alteração são iguais nas três classes do legado.
/// </summary>
public abstract class PapelAuditado
{
    /// <summary>Id do papel = id da entidade (IDGLOPROSPECTO, IDGLOENTIDADEOUTRO, IDGLOCONTADOR).</summary>
    public int Id { get; set; }
    public bool Ativo { get; set; } = true;
    public int? IdUsuarioInclusao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
    public int? IdUsuarioAlteracao { get; set; }
    public DateTime? DataAlteracao { get; set; }
    public DateTime? HoraAlteracao { get; set; }
}

/// <summary>Papel com categoria (Prospecto e Outro: as duas classes do legado são iguais).</summary>
public abstract class PapelComCategoria : PapelAuditado
{
    public int? IdCategoria { get; set; }
}

/// <summary>Papel Prospecto (GLOPROSPECTO). Legado: Prospecto.cs.</summary>
public class Prospecto : PapelComCategoria { }

/// <summary>Papel Outro (GLOENTIDADEOUTRO). Legado: EntidadeOutro.cs.</summary>
public class EntidadeOutro : PapelComCategoria { }

/// <summary>Papel Contador (GLOCONTADOR). Legado: Contador.cs.</summary>
public class Contador : PapelAuditado
{
    public string Crc { get; set; } = string.Empty;
    public string? NomeContador { get; set; }
    public string? CpfContador { get; set; }
}
