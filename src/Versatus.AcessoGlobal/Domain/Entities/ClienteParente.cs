namespace Versatus.AcessoGlobal.Domain.Entities;

/// <summary>Tipo de parente — legado Projeto.Geral.Enumerado.TipoParente (grupo 557), mesmos códigos do banco (Regra 19).</summary>
public enum TipoParente
{
    Dependente = 558,
    Conjuge = 559,
    Filiacao = 560,
    Outros = 561
}

/// <summary>Grau de parentesco — legado Projeto.Geral.Enumerado.GrauParente (grupo 572), mesmos códigos do banco (Regra 19).</summary>
public enum GrauParente
{
    Filho = 573,
    Pai = 574,
    Mae = 575,
    Esposo = 576,
    Outros = 577
}

/// <summary>Parente do cliente (GLOCLIENTEPARENTE) — legado ClienteParente.cs. Spec §3.4.</summary>
public class ClienteParente
{
    public int IdClienteParente { get; set; }
    public int IdCliente { get; set; }
    public TipoParente TipoParente { get; set; }
    public GrauParente GrauParente { get; set; }
    public string Nome { get; set; } = string.Empty;
    public DateTime? DataNascimento { get; set; }
    public string? Telefone { get; set; }
    public decimal? Renda { get; set; }
    public string? Observacao { get; set; }
}
