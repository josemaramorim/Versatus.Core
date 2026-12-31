using Versatus.AcessoGlobal.Domain.Classification;

namespace Versatus.AcessoGlobal.Domain.Entities;

/// <summary>
/// Representa as informações específicas de um Cliente.
/// Origem: servidor/objeto de negócio/acesso.global/Cliente.cs (legado)
/// Tabela: GloCliente. Spec: docs/spec_entidade_cliente_parte1.md v1.0.
/// </summary>
public class Cliente
{
    public int IdCliente { get; set; }

    public string? LocalTrabalho { get; set; }
    public string? TelefoneTrabalho { get; set; }
    public string? Profissao { get; set; }
    public string? InscricaoProdutor { get; set; }
    public string? CodigoAlternativo { get; set; }
    public string? TipoOutraReceita { get; set; }

    // CL-01: padrões do construtor do legado (Cliente()).
    public bool Ativo { get; set; } = true;
    public bool? Bloqueado { get; set; }
    public bool? ItemFinanceiroPadrao { get; set; } = true;
    public bool EnviarCNDNFe { get; set; }
    public bool ObrigatorioReceberPedidoCompraB2B { get; set; }

    public decimal? RendaMensal { get; set; }
    public decimal? LimiteCredito { get; set; }
    public decimal? ValorAluguel { get; set; }
    public decimal? ValorOutraReceita { get; set; }

    public DateTime? DataAdmissao { get; set; }
    public DateTime? HoraCobranca { get; set; }

    /// <summary>GLOTIPOENUMERADO grupo 543 (Tipo imóvel); 0 = não informado, como o banco grava (CL-D4, Regra 19).</summary>
    public int? IdImovel { get; set; }
    public SituacaoClienteSPC SituacaoSPC { get; set; } = SituacaoClienteSPC.Normal;

    // FKs
    public int? IdCategoria { get; set; }
    public int? IdClienteConceito { get; set; }
    /// <summary>GLOTIPOENUMERADO grupo 163 (Dia da semana); 0 = não informado (CL-D4).</summary>
    public int? IdDiaSemanaCobranca { get; set; }
    /// <summary>GLOTIPOENUMERADO grupo 18 (Tipo frete); null = não informado (CL-D4, CL-D5).</summary>
    public int? IdTipoFrete { get; set; }

    // Auditoria
    public int? IdUsuarioInclusao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
    public int? IdUsuarioAlteracao { get; set; }
    public DateTime? DataAlteracao { get; set; }
    public DateTime? HoraAlteracao { get; set; }

    // Relacionamentos
    public Entidade? Entidade { get; set; }
    public Categoria? Categoria { get; set; }
}
