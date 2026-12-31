using Versatus.SharedKernel.Enums;

namespace Versatus.AcessoGlobal.Domain.Entities;

/// <summary>Cartão do cliente (GLOCLIENTECARTAO) — legado ClienteCartao.cs. Spec docs/spec_entidade_cliente_parte2.md §3.1.</summary>
public class ClienteCartao
{
    public int IdClienteCartao { get; set; }
    public int IdCliente { get; set; }
    /// <summary>TipoCartao (grupo 562: 563 Débito, 564 Crédito) — Regra 19.</summary>
    public TipoCartao TipoCartao { get; set; }
    public string Nome { get; set; } = string.Empty;
}
