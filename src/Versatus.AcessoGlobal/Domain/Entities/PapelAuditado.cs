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

/// <summary>Papel Intermediador comercial (GLOINTERMEDIADORCOMERCIAL) — spec_entidade_intermediador_agencia. Legado: IntermediadorComercial.cs.</summary>
public class IntermediadorComercial : PapelComCategoria { }

/// <summary>
/// Linha do intermediador numa filial (GLOINTERMEDIADORCOMERCIALFILIAL). Legado: IntermediadorComercialFilial.cs; a aba
/// mostra só a da filial logada (OP-IC-02). Nova nasce desmarcada (construtor do legado).
/// </summary>
public class IntermediadorComercialFilial
{
    public int IdIntermediadorComercial { get; set; }
    public int IdFilial { get; set; }
    public bool Ativo { get; set; }
    public string? IdentificacaoIntermediador { get; set; }
}

/// <summary>Papel Agência (GLOAGENCIA) — spec_entidade_intermediador_agencia. Legado: Agencia.cs.</summary>
public class Agencia : PapelAuditado
{
    public int IdBanco { get; set; }
    public string Numero { get; set; } = string.Empty;
    public string? Digito { get; set; }
    public string Descricao { get; set; } = string.Empty;
}

/// <summary>FINCONTABANCARIA só com a chave e a agência: leitura para a trava IA-D5 (a conta é do GestaoFinanceira).</summary>
public class ContaBancariaAgencia
{
    public int IdCaixaBanco { get; set; }
    public int IdFilial { get; set; }
    public int IdAgencia { get; set; }
}
