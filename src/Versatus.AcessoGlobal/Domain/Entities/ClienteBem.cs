namespace Versatus.AcessoGlobal.Domain.Entities;

/// <summary>
/// Situação do bem do cliente — legado Projeto.Geral.Enumerado.SituacaoClienteBem (grupo 547). Banco e enum têm os
/// mesmos códigos (Regra 19, spec_entidade_cliente_parte2 §1).
/// </summary>
public enum SituacaoClienteBem
{
    Quitado = 548,
    Alienado = 549,
    Hipotecado = 550,
    Outros = 551
}

/// <summary>Bem do cliente (GLOCLIENTEBEM) — legado ClienteBem.cs. Spec §3.3.</summary>
public class ClienteBem
{
    public int IdClienteBem { get; set; }
    public int IdCliente { get; set; }
    public int IdTipoBem { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public decimal Valor { get; set; }
    public SituacaoClienteBem SituacaoBem { get; set; }
    public string? Observacao { get; set; }
}
