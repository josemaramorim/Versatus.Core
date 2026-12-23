using Versatus.GestaoFinanceira.Domain.Bases;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.Documentos;

// Origem: servidor/objeto de negócio/gestao.financeira/Documento.cs (legado, `Documento : DocumentoFinanceiroBase`)
// Tabela: FINDOCUMENTO (32 colunas) — PK (IDFINDOCUMENTO, IDGLOFILIAL), sequencial por filial.
// Mapa: analysis/E4-documento.md §2.1.
//
// Agregado-raiz (Artigo V): parcelas (com seus movimentos), tributos, itens financeiros,
// comissionados e o cartão (1:1). O cancelamento (FINDOCTOCANCELADO) é raiz própria
// (DoctoCancelado), gravada pelo handler na mesma transação (OP-E4-10).
//
// POCO SÓ DE DADOS (Artigo III). Validações VAL-E4-01..26, 44 e operações OP-E4-01..16 vivem
// nos serviços/handlers (E4-T05/T07). DocumentoManutencao NÃO vira POCO: é escrita parcial
// desta mesma linha (OP-E4-12).
//
// Da base: IdPortador e IdFormaCobranca não têm coluna em FINDOCUMENTO (são defaults das
// parcelas) — ignorados no mapping. DATAALTERACAO/HORAALTERACAO são NOT NULL porque o legado
// grava a auditoria de alteração também na inclusão (Q2).
public class Documento : DocumentoFinanceiroBase
{
    public int IdDocumento { get; set; }

    /// <summary>Situação do documento (Aberto/Liquidado/LiquidadoParcial/Cancelado — CALC-E4-02).</summary>
    public SituacaoDocumento IdSituacao { get; set; }

    /// <summary>Escrito pela liquidação (E6).</summary>
    public decimal? ValorLiquidado { get; set; }

    /// <summary>Escrito pela reversão (E8).</summary>
    public decimal? ValorRevertido { get; set; }

    /// <summary>Valor menos tributos retidos — calculado e gravado (CALC-E4-01); sem setter no legado.</summary>
    public decimal? ValorParcelado { get; set; }

    /// <summary>Escrito pelo cancelamento (OP-E4-10).</summary>
    public decimal? ValorCancelado { get; set; }

    // Liberação do documento a pagar (RN-05-015).
    public int? IdUsuarioLiberacao { get; set; }
    public DateTime? DataLiberacao { get; set; }
    public DateTime? HoraLiberacao { get; set; }
    public bool DocumentoLiberado { get; set; }

    // Auditoria (inclusão vem da base)
    public int? IdUsuarioInclusao { get; set; }
    public int? IdUsuarioAlteracao { get; set; }
    public DateTime? DataAlteracao { get; set; }
    public DateTime? HoraAlteracao { get; set; }

    // Agregado — Artigo V.
    private readonly List<DocumentoParcela> _parcelas = [];
    public IReadOnlyList<DocumentoParcela> Parcelas => _parcelas.AsReadOnly();

    private readonly List<DocumentoTributo> _tributos = [];
    public IReadOnlyList<DocumentoTributo> Tributos => _tributos.AsReadOnly();

    private readonly List<DoctoItemFinanceiro> _itensFinanceiros = [];
    public IReadOnlyList<DoctoItemFinanceiro> ItensFinanceiros => _itensFinanceiros.AsReadOnly();

    private readonly List<DocumentoComissionado> _comissionados = [];
    public IReadOnlyList<DocumentoComissionado> Comissionados => _comissionados.AsReadOnly();

    /// <summary>Dados do movimento de cartão (FINDOCUMENTOCARTAO, 1:1). Nulo = documento sem cartão.</summary>
    public DocumentoCartao? Cartao { get; set; }

    public void AdicionarParcela(DocumentoParcela parcela)
    {
        ArgumentNullException.ThrowIfNull(parcela);
        _parcelas.Add(parcela);
    }

    public bool RemoverParcela(DocumentoParcela parcela) => _parcelas.Remove(parcela);

    public void LimparParcelas() => _parcelas.Clear();

    public void AdicionarTributo(DocumentoTributo tributo)
    {
        ArgumentNullException.ThrowIfNull(tributo);
        _tributos.Add(tributo);
    }

    public bool RemoverTributo(DocumentoTributo tributo) => _tributos.Remove(tributo);

    public void AdicionarItemFinanceiro(DoctoItemFinanceiro item)
    {
        ArgumentNullException.ThrowIfNull(item);
        _itensFinanceiros.Add(item);
    }

    public bool RemoverItemFinanceiro(DoctoItemFinanceiro item) => _itensFinanceiros.Remove(item);

    /// <summary>O legado limpa os itens já carregados antes de validar a operação (Q3).</summary>
    public void LimparItensFinanceiros() => _itensFinanceiros.Clear();

    public void AdicionarComissionado(DocumentoComissionado comissionado)
    {
        ArgumentNullException.ThrowIfNull(comissionado);
        _comissionados.Add(comissionado);
    }

    public bool RemoverComissionado(DocumentoComissionado comissionado) => _comissionados.Remove(comissionado);
}
