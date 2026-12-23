namespace Versatus.GestaoFinanceira.Domain.Documentos;

// Origem: servidor/objeto de negócio/gestao.financeira/DoctoCanceladoParcela.cs (legado, ObjectPersist)
// Tabela: FINDOCTOCANCELADOPARCELA (5 colunas) — PK (IDFINDOCTOCANCELADOPARCELA, IDGLOFILIAL),
// sequencial por filial. FK para a parcela com filial em 1º (IDGLOFILIAL, IDFINDOCUMENTOPARCELA).
// Mapa: analysis/E4-documento.md §2.7. Filho de DoctoCancelado.
public class DoctoCanceladoParcela
{
    public int IdDoctoCanceladoParcela { get; set; }
    public int IdFilial { get; set; }
    public int IdDoctoCancelado { get; set; }
    public int IdDocumentoParcela { get; set; }

    /// <summary>Valor pendente cancelado = ValorRateioCancelado da parcela.</summary>
    public decimal? ValorPendente { get; set; }
}
