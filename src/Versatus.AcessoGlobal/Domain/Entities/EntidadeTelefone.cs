namespace Versatus.AcessoGlobal.Domain.Entities;

/// <summary>
/// Tipo de telefone — legado Projeto.Geral.Enumerado.TelefoneTipo (tipo enumerado 13). Banco e enum têm os mesmos
/// quatro códigos (Regra 19, spec_entidade_telefones_contatos §1).
/// </summary>
public enum TelefoneTipo
{
    Comercial = 14,
    Residencial = 15,
    Fax = 16,
    Celular = 17
}

/// <summary>Telefone da entidade (GLOENTIDADETELEFONE) — legado EntidadeTelefone.cs. Spec docs/spec_entidade_telefones_contatos.md.</summary>
public class EntidadeTelefone
{
    public int IdEntidadeTelefone { get; set; }
    public int? IdEntidade { get; set; }
    public TelefoneTipo? TipoTelefone { get; set; }
    public string? Ddd { get; set; }
    public string? Ddi { get; set; }
    public string? Telefone { get; set; }
    public string? Observacao { get; set; }
}
