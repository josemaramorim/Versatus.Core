using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.Documentos;

// Origem: servidor/objeto de negócio/gestao.financeira/DoctoMovtoItemFinanceiro.cs (legado, ObjectPersist —
// NÃO herda ItemFinanceiroBase)
// Tabela: FINDOCTOMOVTOITEMFINANCEIRO (11 colunas) — PK (IDFINITEMFINANCEIRO, IDFINDOCUMENTOMOVTO,
// IDGLOFILIALMOVTO), sem sequencial: o mesmo item não repete no movimento.
// Mapa: analysis/E4-parcela.md §2.4. Filho de DocumentoMovto.
public class DoctoMovtoItemFinanceiro
{
    public int IdItemFinanceiro { get; set; }
    public int IdDocumentoMovto { get; set; }
    public int IdFilialMovimento { get; set; }

    public ItemFinanceiroAplicar IdAplicar { get; set; }
    public ItemFinanceiroAplicacao IdAplicacao { get; set; }

    public int? Dias { get; set; }

    /// <summary>Valor/percentual do item.</summary>
    public decimal Valor { get; set; }

    public decimal ValorCalculado { get; set; }

    /// <summary>Valor do cadastro do item.</summary>
    public decimal? ValorOriginal { get; set; }

    public decimal? ValorCalculadoOriginal { get; set; }

    /// <summary>false ao criar.</summary>
    public bool AplicarComissao { get; set; }
}
