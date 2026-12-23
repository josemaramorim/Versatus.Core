using Versatus.GestaoFinanceira.Domain.Bases;

namespace Versatus.GestaoFinanceira.Domain.Documentos;

// Origem: servidor/objeto de negócio/gestao.financeira/DoctoItemFinanceiro.cs (legado, `: ItemFinanceiroBase`)
// Tabela: FINDOCTOITEMFINANCEIRO (9 colunas) — PK (IDFINDOCTOITEMFINANCEIRO, IDGLOFILIAL), sequencial
// por filial; UNIQUE IDX_FINDOCTOITEMFINANCEIRO01 (IDGLOFILIAL, IDFINDOCUMENTO, IDFINITEMFINANCEIRO)
// = versão de banco da VAL-E4-19. Mapa: analysis/E4-documento.md §2.3.
//
// Filho do agregado Documento. Cálculo (CALC-E4-10/11 + base CALC-E1-*) na calculadora (E4-T06).
// Da base: IdCalculo e IdIndiceEconomico não têm coluna (vêm do cadastro do item) — ignorados no
// mapping. O lookup DocumentoParcela do legado é só de cálculo, sem coluna.
public class DoctoItemFinanceiro : ItemFinanceiroBase
{
    public int IdDoctoItemFinanceiro { get; set; }
    public int IdFilial { get; set; }
    public int IdDocumento { get; set; }
}
