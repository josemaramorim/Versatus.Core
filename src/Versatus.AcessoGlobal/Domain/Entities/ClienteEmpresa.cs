namespace Versatus.AcessoGlobal.Domain.Entities;

/// <summary>
/// Dados do cliente em uma empresa (condição de pagamento preferencial, meio de publicidade; limite e bloqueio são de
/// outra rotina). Origem: servidor/objeto de negócio/acesso.global/ClienteEmpresa.cs. Tabela: GloClienteEmpresa
/// (PK empresa + cliente). Spec: docs/spec_entidade_cliente_parte1.md v1.0.
/// </summary>
public class ClienteEmpresa
{
    public int IdEmpresa { get; set; }
    public int IdCliente { get; set; }

    public int? IdMeioPublicidade { get; set; }
    public int? IdCondicaoPagamento { get; set; }

    // Campos double/bool do legado: gravados como 0 / false na inclusão.
    public decimal? ValorLimiteCredito { get; set; }
    public DateTime? DataLimiteCredito { get; set; }
    public decimal? Desconto { get; set; }
    public decimal? Juro { get; set; }
    public decimal? Multa { get; set; }
    public bool Bloqueia { get; set; }
    public bool Bloqueado { get; set; }
    public decimal? SaldoFinanciado { get; set; }
    public decimal? SaldoCheque { get; set; }
    public decimal? SaldoChequeDevolvido { get; set; }

    // Auditoria (só inclusão, como no legado)
    public int? IdUsuarioInclusao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
}
