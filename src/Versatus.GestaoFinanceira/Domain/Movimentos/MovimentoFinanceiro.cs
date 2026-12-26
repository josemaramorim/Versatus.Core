using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Domain.Movimentos;

// Origem: servidor/objeto de negócio/gestao.financeira/MovimentoFinanceiro.cs (legado, ObjectGenerator)
// Tabela: FINMOVIMENTO (31 colunas) — PK (IDFINMOVIMENTO, IDGLOFILIAL), sequencial por filial.
// Mapa coluna→propriedade: specs/modulos/MOD-05/analysis/E5-movimento.md §2.
//
// POCO SÓ DE DADOS (Artigo III). Validações VAL-E5-01..26 e a persistência OP-E5-01..18 vivem no
// serviço e nos handlers do movimento (E5-T04/T06). A tabela tem a trigger TRGFINMOVIMENTOSALDOCAIXABANCO,
// que trata uma linha por comando (DÚVIDA-E5-5). Campos só de operação do legado (TipoTransferencia,
// Marcado, valorCarregado) não têm coluna e não ficam na entidade.
public class MovimentoFinanceiro
{
    public int IdMovimentoFinanceiro { get; set; }
    public int IdFilial { get; set; }
    public int IdCaixaBanco { get; set; }
    public int IdOperacao { get; set; }
    public DateTime DataMovimento { get; set; }
    public string? Historico { get; set; }
    public NaturezaTipo IdNatureza { get; set; }
    public decimal Valor { get; set; }
    public string? Documento { get; set; }

    public SituacaoMovimento IdSituacao { get; set; } = SituacaoMovimento.Normal;

    // Conciliação
    public bool Conciliado { get; set; }
    public DateTime? DataConciliacao { get; set; }
    public DateTime? DataEfetivacaoConciliacao { get; set; }
    public DateTime? HoraEfetivacaoConciliacao { get; set; }
    public int? IdUsuarioEfetivacaoConciliacao { get; set; }
    public DateTime? DataDesconciliacao { get; set; }
    public DateTime? HoraDesconciliacao { get; set; }
    public int? IdUsuarioDesconciliacao { get; set; }
    public bool ExtratoAutomatico { get; set; }

    // Origem (ObjectGenerator) e transação entre filiais
    public ProcessoOrigem? IdProcessoOrigem { get; set; }
    public int? IdOrigem { get; set; }
    public int? IdOrigemTransacao { get; set; }
    public ProcessoOrigem? IdProcessoOrigemTransacao { get; set; }

    // Domínio financeiro (E2)
    public int? IdDominioPeriodo { get; set; }

    // Movimento de entidade. IDTIPOENTIDADE fica int: o enum EntidadeTipo do legado não foi migrado.
    public int? IdEntidade { get; set; }
    public bool LancaMovtoEntidade { get; set; }
    public NaturezaTipo? IdNaturezaEntidade { get; set; }
    public int? TipoEntidade { get; set; }

    // Auditoria (só inclusão; a tabela não tem colunas de alteração)
    public int? IdUsuarioInclusao { get; set; }
    public DateTime? DataInclusao { get; set; }
    public DateTime? HoraInclusao { get; set; }
}
