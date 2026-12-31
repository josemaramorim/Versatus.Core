namespace Versatus.AcessoGlobal.Domain.Entities;

/// <summary>
/// Dados do cliente em uma filial (rotas, área de venda, portador, comissionado, projeto).
/// Origem: servidor/objeto de negócio/acesso.global/ClienteFilial.cs (ObjectGenerator: IdOrigem = cliente,
/// IdProcessoOrigem = ProcessoOrigem.ClienteFilial). Tabela: GloClienteFilial (PK cliente + filial).
/// Spec: docs/spec_entidade_cliente_parte1.md v1.0.
/// </summary>
public class ClienteFilial
{
    public int IdCliente { get; set; }
    public int IdFilial { get; set; }

    public int? IdPortador { get; set; }
    public int? IdRotaVenda { get; set; }
    public int? IdRotaEntrega { get; set; }
    public int? IdRotaCobranca { get; set; }
    public int? IdAreaVenda { get; set; }
    public int? IdComissionado { get; set; }
    public int? IdProjetos { get; set; }

    /// <summary>Construtor do legado: ativo = true.</summary>
    public bool Ativo { get; set; } = true;

    // Campos double do legado: gravados como 0 na inclusão.
    public decimal? SaldoFinanciado { get; set; }
    public decimal? SaldoCheque { get; set; }
    public decimal? SaldoChequeDevolvido { get; set; }

    // ObjectGenerator (IdOrigemGerador / IdProcessoOrigemGerador)
    public int? IdOrigem { get; set; }
    public int? IdProcessoOrigem { get; set; }

    // Aba Filial (parte 3)
    public string? ContaContabil { get; set; }
    public int? IdPlanoContabil { get; set; }

    // Auditoria (só inclusão, como no legado)
    public int? IdUsuarioInclusao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
}
