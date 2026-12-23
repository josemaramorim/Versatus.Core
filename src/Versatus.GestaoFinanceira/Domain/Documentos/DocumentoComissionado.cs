namespace Versatus.GestaoFinanceira.Domain.Documentos;

// Origem: servidor/objeto de negócio/gestao.financeira/DocumentoComissionado.cs (legado, ObjectPersist)
// Tabela: FINDOCUMENTOCOMISSIONADO (4 colunas) — PK (IDFINDOCUMENTO, IDGLOCOMISSIONADO, IDGLOFILIAL):
// a PK impede comissionado repetido (VAL-E4-23). Mapa: analysis/E4-documento.md §2.5.
// Filho do agregado Documento. SaldoComissaoReversao do legado é controle em memória da reversão
// (E8), sem coluna — não entra.
public class DocumentoComissionado
{
    public int IdDocumento { get; set; }

    /// <summary>Comissionado (MOD-02).</summary>
    public int IdComissionado { get; set; }

    public int IdFilial { get; set; }

    /// <summary>numeric(8,4).</summary>
    public decimal? Percentual { get; set; }
}
