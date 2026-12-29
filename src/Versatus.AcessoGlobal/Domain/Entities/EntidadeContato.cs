using Versatus.AcessoGlobal.Domain.Location;

namespace Versatus.AcessoGlobal.Domain.Entities;

/// <summary>Contato da entidade (GLOENTIDADECONTATO) — legado EntidadeContato.cs. Spec docs/spec_entidade_telefones_contatos.md.</summary>
public class EntidadeContato
{
    public int IdEntidadeContato { get; set; }
    public int IdEntidade { get; set; }
    public int IdTipoContato { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string? Cpf { get; set; }
    public string? Rg { get; set; }
    public DateTime? DataNascimento { get; set; }
    public string? Ddi { get; set; }
    public string? Ddd { get; set; }
    public string? Telefone { get; set; }
    public string? Email { get; set; }
    public string? Observacao { get; set; }

    public TipoContato? TipoContato { get; set; }
}
