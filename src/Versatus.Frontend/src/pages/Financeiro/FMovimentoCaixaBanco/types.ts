// Tela Movimento de caixa/conta (FMovimentoCaixaBanco) — spec: docs/spec_fmovimentocaixabanco.md v1.0 (E5-T09a).
// Contrato: specs/modulos/MOD-05/contracts/movimento.md §Movimento. Enums pelo valor de GLOTIPOENUMERADO.

/** NaturezaTipo (idPai 29). */
export const NATUREZA = { Credora: 30, Devedora: 31 } as const;
/** SituacaoMovimento (idPai 287). */
export const SITUACAO_MOVIMENTO = { Normal: 288, Cancelado: 289 } as const;
/** ProcessoOrigem — só os que a tela usa. */
export const PROCESSO_ORIGEM = { CaixaBanco: 196, MovimentoChequeEmitido: 500, TransacaoFilial: 1237 } as const;
/** ContaTipo de FINCAIXABANCO. */
export const CONTA_TIPO = { Caixa: 175, Banco: 176 } as const;
/** OperacaoTipo (lookups/operacoes?tipoOperacao=). */
export const OPERACAO_TIPO = { Caixa: 1, Banco: 2 } as const;

export const ENUM_PAI = { natureza: 29, situacao: 287, tipoEntidade: 4 } as const;

/**
 * UI-M06 — GetCampoTipoEntidade (FMovimentoCaixaBanco.cs 1652-1688): o tipo da entidade (EntidadeTipo, idPai 4) →
 * papel da busca de entidade (`/api/Entidade/paginado?role=`). Tipos sem papel no legado não filtram.
 */
export const PAPEL_POR_TIPO_ENTIDADE: Record<number, string> = {
  5: 'isfornecedor',
  6: 'iscliente',
  7: 'isfuncionario',
  8: 'isagencia',
  100: 'istransportadora',
  207: 'isfinanceira',
  208: 'iscomissionado',
  688: 'isobra',
  689: 'isrepresentante',
  690: 'isoutro',
};

/** `MovimentoEdicaoDto` — o estado de edição que a tela envia a `edicao/*`, POST e PUT. */
export interface IMovimentoEdicao {
  idMovimentoFinanceiro: number;
  idCaixaBanco: number;
  idOperacao: number;
  dataMovimento: string | null;
  historico: string | null;
  idNatureza: number;
  valor: number | null;
  documento: string | null;
  conciliado: boolean;
  dataConciliacao: string | null;
  idEntidade: number | null;
  lancaMovtoEntidade: boolean;
  idNaturezaEntidade: number | null;
  tipoEntidade: number | null;
  idProcessoOrigem: number | null;
}

/** Linha da lista (`MovimentoListaDto`) e detalhe (`MovimentoDto`) num só registro da tela. */
export interface IMovimentoForm {
  idMovimentoFinanceiro: number;
  idCaixaBanco: number;
  descricaoCaixaBanco: string | null;
  idOperacao: number;
  idEntidade: number | null;
  nomeEntidade: string | null;
  dataMovimento: string | null;
  documento: string | null;
  historico: string | null;
  idNatureza: number;
  valor: number | null;
  idSituacao: number | null;
  descricaoSituacao: string | null;
  idProcessoOrigem: number | null;
  descricaoProcessoOrigem: string | null;
  // Só no detalhe (`GET /movimento/{id}`):
  conciliado: boolean;
  dataConciliacao: string | null;
  dataEfetivacaoConciliacao: string | null;
  horaEfetivacaoConciliacao: string | null;
  idUsuarioEfetivacaoConciliacao: number | null;
  dataDesconciliacao: string | null;
  horaDesconciliacao: string | null;
  idUsuarioDesconciliacao: number | null;
  idOrigem: number | null;
  idOrigemTransacao: number | null;
  idProcessoOrigemTransacao: number | null;
  idDominioPeriodo: number | null;
  lancaMovtoEntidade: boolean;
  idNaturezaEntidade: number | null;
  tipoEntidade: number | null;
  idUsuarioInclusao: number | null;
  dataInclusao: string | null;
  horaInclusao: string | null;
  /** Estado de edição; nulo na linha da lista. */
  edicao: IMovimentoEdicao | null;
  /** Reenvio depois da confirmação do saldo (UI-M11, VAL-E5-26). */
  confirmarSaldo: boolean;
}

export const defaultValues: IMovimentoForm = {
  idMovimentoFinanceiro: 0,
  idCaixaBanco: 0,
  descricaoCaixaBanco: null,
  idOperacao: 0,
  idEntidade: null,
  nomeEntidade: null,
  dataMovimento: null,
  documento: null,
  historico: null,
  idNatureza: 0,
  valor: null,
  idSituacao: null,
  descricaoSituacao: null,
  idProcessoOrigem: null,
  descricaoProcessoOrigem: null,
  conciliado: false,
  dataConciliacao: null,
  dataEfetivacaoConciliacao: null,
  horaEfetivacaoConciliacao: null,
  idUsuarioEfetivacaoConciliacao: null,
  dataDesconciliacao: null,
  horaDesconciliacao: null,
  idUsuarioDesconciliacao: null,
  idOrigem: null,
  idOrigemTransacao: null,
  idProcessoOrigemTransacao: null,
  idDominioPeriodo: null,
  lancaMovtoEntidade: false,
  idNaturezaEntidade: null,
  tipoEntidade: null,
  idUsuarioInclusao: null,
  dataInclusao: null,
  horaInclusao: null,
  edicao: null,
  confirmarSaldo: false,
};
