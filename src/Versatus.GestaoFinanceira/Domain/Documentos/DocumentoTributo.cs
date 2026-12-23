namespace Versatus.GestaoFinanceira.Domain.Documentos;

// Origem: servidor/objeto de negócio/gestao.financeira/documentotributo.cs (legado, ObjectPersist)
// Tabela: FINDOCUMENTOTRIBUTO (7 colunas) — PK (IDFINDOCUMENTO, IDGLOFILIAL, IDGLOTRIBUTO): a PK
// impede tributo repetido (Q9, DÚVIDA-E4-2). Mapa: analysis/E4-documento.md §2.2.
// Filho do agregado Documento. Validações VAL-E4-15..18 e CALC-E4-04 no serviço.
public class DocumentoTributo
{
    public int IdDocumento { get; set; }
    public int IdFilial { get; set; }

    /// <summary>Tributo (MOD-02).</summary>
    public int IdTributo { get; set; }

    /// <summary>Classe financeira (E5). Nulo = nenhuma.</summary>
    public int? IdClasse { get; set; }

    /// <summary>Base de cálculo; ao adicionar = Valor do documento (CALC-E4-01).</summary>
    public decimal BaseCalculo { get; set; }

    /// <summary>numeric(12,8); derivado com 2 casas quando vem do valor (CALC-E4-04).</summary>
    public decimal Percentual { get; set; }

    public decimal Valor { get; set; }
}
