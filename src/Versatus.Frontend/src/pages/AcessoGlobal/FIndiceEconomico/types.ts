// Índice econômico — docs/spec_findiceeconomico.md v1.0 (E5-T09b0c0). Espelha IndiceEconomicoResponseDto /
// SalvarIndiceEconomicoDto (Versatus.AcessoGlobal).

export interface IIndiceEconomicoForm {
  idIndiceEconomico: number;
  descricao: string;
  sigla: string;
  ativo: boolean;
  /** GLOTIPOENUMERADO pai 102 — código do banco; 0/nulo = "Não informado" (Regra 19). */
  idTipoIndice: number | null;
  /** Pai 108. */
  idTipoCorrecao: number | null;
  /** Pai 105 ("Em dias não úteis"). */
  idModoCorrecao: number | null;
  casasDecimais: number;
  /** Só leitura: o índice tem valores lançados (UI-I01 / VAL-IE-05). */
  possuiValores: boolean;
  descricaoTipoIndice?: string | null;
  descricaoTipoCorrecao?: string | null;
  descricaoModoCorrecao?: string | null;
}

export interface IOpcao {
  id: number;
  descricao: string;
}

/** GET /api/IndiceEconomico/enumerados — pela ORDEM do banco, sem o 0. */
export interface IEnumerados {
  tiposIndice: IOpcao[];
  tiposCorrecao: IOpcao[];
  modosCorrecao: IOpcao[];
}

/** Construtor do legado: ativo, Moeda (104), Diária (109), "Usar valor anterior" (106), 0 decimais. */
export const defaultValues: IIndiceEconomicoForm = {
  idIndiceEconomico: 0,
  descricao: '',
  sigla: '',
  ativo: true,
  idTipoIndice: 104,
  idTipoCorrecao: 109,
  idModoCorrecao: 106,
  casasDecimais: 0,
  possuiValores: false,
  descricaoTipoIndice: null,
  descricaoTipoCorrecao: null,
  descricaoModoCorrecao: null,
};
