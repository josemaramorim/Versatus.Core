namespace Versatus.AcessoGlobal.Domain.Entities;

/// <summary>Sócio do cliente (GLOCLIENTESOCIO) — legado ClienteSocio.cs. Spec docs/spec_entidade_cliente_parte2.md §3.5.</summary>
public class ClienteSocio
{
    public int IdClienteSocio { get; set; }
    public int IdCliente { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string? Cpf { get; set; }
    public string? Rg { get; set; }
    public DateTime? DataNascimento { get; set; }
    public bool Assina { get; set; }
    public decimal? Participacao { get; set; }
    public bool Ativo { get; set; } = true;
}
