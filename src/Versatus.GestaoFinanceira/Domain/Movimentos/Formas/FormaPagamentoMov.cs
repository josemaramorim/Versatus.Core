using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.Movimentos.Formas;

// Origem: servidor/objeto de negócio/gestao.financeira/formapagamentomov.cs (legado, `FormaPagamentoMov : ObjectPersist`).
// Forma de pagamento de uma operação (liquidação, distribuição, devolução, PDV) — modelo transitório, sem tabela
// (E5-T04c1). POCO só de dados: a montagem e as regras (OP-E5-19..24, VAL-E5-27..31) ficam no
// FormaPagamentoMovService; o cálculo do valor (FormaMovInfo.RetornarValor/DefinirValor) no FormaPagamentoMovCalculo.
public class FormaPagamentoMov
{
    /// <summary>IdFormaPagamento (GLOFORMAPAGAMENTO). Trocado só pelo serviço (setter do legado, VAL-E5-27..29).</summary>
    public int IdFormaPagamento { get; set; }

    /// <summary>FormaPagamento.Descricao (coluna "Forma" — FormaDescricao). Vazio sem forma.</summary>
    public string FormaDescricao { get; set; } = string.Empty;

    /// <summary>FormaPagamento.IdTipoFormaPagamento; null sem forma (ver <see cref="FormaTipo"/>).</summary>
    public FormaPagtoTipo? TipoFormaCadastro { get; set; }

    /// <summary>FormaPagamento.Ativo (FormaPagtoAtivo: falso sem forma).</summary>
    public bool FormaAtiva { get; set; }

    /// <summary>IsPersisted do legado: a forma já foi gravada pelo processo dono (VAL-E5-28).</summary>
    public bool Persistido { get; set; }

    /// <summary>Campo <c>valor</c> do legado, antes de FormaMovInfo.RetornarValor (o valor exposto é FormaPagamentoMovCalculo.Valor).</summary>
    public decimal ValorInformado { get; set; }

    /// <summary>formaInfo: os dados do tipo da forma (IniciarFormaInfo, OP-E5-19). Null sem forma ou tipo sem dados.</summary>
    public FormaMovInfo? FormaInfo { get; set; }

    /// <summary>CaixaBancoDefault: caixa/banco sugerido pelo processo dono (usado na montagem do dinheiro, depósito e PIX).</summary>
    public CaixaBancoPadraoForma? CaixaBancoDefault { get; set; }

    /// <summary>FormaTipo: o tipo da forma; sem forma informada = ParcelamentoProprio (Q8).</summary>
    public FormaPagtoTipo FormaTipo => TipoFormaCadastro ?? FormaPagtoTipo.ParcelamentoProprio;
}

/// <summary>O ICaixaBanco do CaixaBancoDefault: só o que a montagem lê (IdCaixaBanco e TipoConta).</summary>
public sealed record CaixaBancoPadraoForma(int IdCaixaBanco, ContaTipo TipoConta);
