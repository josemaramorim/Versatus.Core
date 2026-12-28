// Histórico padrão — docs/spec_fhistoricopadrao.md v1.0 (E5-T09b0a). Espelha HistoricoPadraoResponseDto /
// SalvarHistoricoPadraoDto (Versatus.AcessoGlobal).

export interface IHistoricoPadraoForm {
  idHistoricoPadrao: number;
  descricao: string;
  ativo: boolean;
  /** GLOTIPOENUMERADO pai 129 (ou 0). Número do banco, não do enum ProcessoOrigem (Regra 19). */
  idProcesso: number | null;
  descricaoProcesso?: string | null;
  textoPadrao: string | null;
}

/** Processo da lista (GET /api/HistoricoPadrao/processos), com os campos do catálogo (HP-B1). */
export interface IProcessoHistorico {
  idProcesso: number;
  descricao: string;
  campos: string[];
}

/** Construtor do legado: novo = ativo, processo e texto vazios. */
export const defaultValues: IHistoricoPadraoForm = {
  idHistoricoPadrao: 0,
  descricao: '',
  ativo: true,
  idProcesso: null,
  descricaoProcesso: null,
  textoPadrao: null,
};
