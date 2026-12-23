using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.Documentos;

// Origem: servidor/objeto de negócio/gestao.financeira/DocumentoCartao.cs (legado, ObjectPersist)
// Tabela: FINDOCUMENTOCARTAO (6 colunas) — PK (IDFINDOCUMENTO, IDGLOFILIAL): 1:1 com o documento.
// O parâmetro IdDocumentoCartao do construtor legado não tem coluna (ignorado).
// Mapa: analysis/E4-documento.md §2.4. Validação VAL-E4-20 / VAL-E4-04..09 no serviço.
public class DocumentoCartao
{
    public int IdDocumento { get; set; }
    public int IdFilial { get; set; }

    /// <summary>Bandeira do cartão (MOD-02).</summary>
    public int IdBandeiraCartao { get; set; }

    public string? NumeroAutorizacao { get; set; }

    public TipoCartao TipoCartao { get; set; }

    public decimal? Taxa { get; set; }
}
