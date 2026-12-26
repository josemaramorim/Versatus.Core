namespace Versatus.GestaoFinanceira.Domain.ItensFinanceiros;

// Origem: servidor/objeto de negócio/gestao.financeira/ItemFinanceiroOperacao.cs (legado)
// Tabela: FINITEMFINANCEIROOPERACAO (11 colunas) — PK (IDGLOOPERACAO, IDGLOFILIAL, IDFINITEMFINANCEIRO);
// UNIQUE IDX_FINITEMFINANCEIROOPERACAO1 (+ IDFINCLASSE). Mapa: analysis/E5-item-rateio.md §2.2.
//
// Filho do agregado ItemFinanceiro. VAL-E5-55..57 no serviço do item (E5-T04).
public class ItemFinanceiroOperacao
{
    public int IdOperacao { get; set; }
    public int IdFilial { get; set; }
    public int IdItemFinanceiro { get; set; }
    public int? IdClasse { get; set; }
    public int? IdHistoricoPadrao { get; set; }

    // Auditoria
    public int? IdUsuarioInclusao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
    public int? IdUsuarioAlteracao { get; set; }
    public DateTime? DataAlteracao { get; set; }
    public DateTime? HoraAlteracao { get; set; }
}
