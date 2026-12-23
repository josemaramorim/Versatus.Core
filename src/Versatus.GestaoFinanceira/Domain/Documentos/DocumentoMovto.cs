using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.Documentos;

// Origem: servidor/objeto de negócio/gestao.financeira/DocumentoMovto.cs (legado, ObjectGenerated)
// Tabela: FINDOCUMENTOMOVTO (20 colunas, 19 mapeadas) — PK (IDFINDOCUMENTOMOVTO, IDGLOFILIALMOVTO):
// a filial da PK é a DO MOVIMENTO, não a da parcela. Mapa: analysis/E4-parcela.md §2.3.
//
// Movimento de liquidação/estorno da parcela. POCO SÓ DE DADOS: a regra que atualiza parcela e
// documento (OP-E4-23..25) vive nos handlers do E6 (liquidação) e E7 (estorno).
//
// - IDFINLIQUIDACAOESTORNO não é mapeada: o legado nunca grava; a liquidação está em
//   IDORIGEM + IDPROCESSOORIGEM (Q3, DÚVIDA-E4-9 — decisão do usuário 2026-12-23).
// - IdPortador/IdCobrador são copiados da parcela (o legado lê da parcela).
public class DocumentoMovto
{
    public int IdDocumentoMovto { get; set; }

    /// <summary>Filial onde o movimento foi feito (PK).</summary>
    public int IdFilialMovimento { get; set; }

    /// <summary>Filial do documento/parcela (FK para a parcela).</summary>
    public int IdFilial { get; set; }

    public int IdDocumentoParcela { get; set; }

    /// <summary>Operação da liquidação (MOD-02).</summary>
    public int IdOperacao { get; set; }

    public TipoDocumentoMovimento TipoMovimento { get; set; }

    /// <summary>Índice padrão do sistema na liquidação (MOD-02).</summary>
    public int IdIndiceLiquidacao { get; set; }

    public DateTime DataMovimento { get; set; }

    public decimal Valor { get; set; }

    /// <summary>Valor com itens financeiros.</summary>
    public decimal ValorMovimento { get; set; }

    // CALC-E4-23
    public decimal? ValorMovimentoConvertido { get; set; }
    public decimal? VariacaoCambial { get; set; }
    public decimal? ValorConvertido { get; set; }

    public int IdPortador { get; set; }

    public ProcessoOrigem IdProcessoOrigem { get; set; }
    public int IdOrigem { get; set; }

    public int? IdCobrador { get; set; }

    // Copiados da parcela (OP-E4-23).
    public int? IdUsuarioAprovacao { get; set; }
    public DateTime? DataAprovacao { get; set; }

    // Agregado: itens financeiros do movimento (FK_FINDOCTOMOVTOITEMFINANCEIRO_FINDOCUMENTOMOVTO).
    private readonly List<DoctoMovtoItemFinanceiro> _itensFinanceiros = [];
    public IReadOnlyList<DoctoMovtoItemFinanceiro> ItensFinanceiros => _itensFinanceiros.AsReadOnly();

    public void AdicionarItemFinanceiro(DoctoMovtoItemFinanceiro item)
    {
        ArgumentNullException.ThrowIfNull(item);
        _itensFinanceiros.Add(item);
    }
}
