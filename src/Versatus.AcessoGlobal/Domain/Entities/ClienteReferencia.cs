namespace Versatus.AcessoGlobal.Domain.Entities;

/// <summary>
/// Tipo de referência do cliente — legado Projeto.Geral.Enumerado.TipoReferencia (grupo 552). Banco e enum têm os
/// mesmos códigos (Regra 19, spec_entidade_cliente_parte2 §1).
/// </summary>
public enum TipoReferencia
{
    Comercial = 553,
    Bancaria = 554,
    Pessoal = 555,
    Outros = 556
}

/// <summary>Referência do cliente (GLOCLIENTEREFERENCIA) — legado ClienteReferencia.cs. Spec §3.2.</summary>
public class ClienteReferencia
{
    public int IdClienteReferencia { get; set; }
    public int IdCliente { get; set; }
    public TipoReferencia TipoReferencia { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string? Telefone { get; set; }
    public DateTime? DataCadastro { get; set; }
    public string? Observacao { get; set; }
}
