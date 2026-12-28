// Tipo de documento — docs/spec_ftipodocumento.md v1.0 (E5-T09b0b). Espelha TipoDocumentoResponseDto /
// SalvarTipoDocumentoDto (Versatus.AcessoGlobal).

export interface ITipoDocumentoForm {
  idTipoDocumento: number;
  descricao: string;
  siglaDocumento: string;
  ativo: boolean;
  /** "Gerar sequencial". */
  sequencial: boolean;
  /** Só leitura: o sequencial do tipo já gerou número (UI-T01 / VAL-TD-06). */
  sequencialIniciado: boolean;
  /** GLOTIPOENUMERADO pai 465 — código do banco (Regra 19). */
  idDisponibilidade: number;
  descricaoDisponibilidade?: string | null;
}

/** Disponibilidade da lista (GET /api/TipoDocumento/disponibilidades), pela ORDEM do banco. */
export interface IDisponibilidade {
  idDisponibilidade: number;
  descricao: string;
}

/** Construtor do legado: novo = ativo, sem sequencial, disponibilidade Ambos (468). */
export const defaultValues: ITipoDocumentoForm = {
  idTipoDocumento: 0,
  descricao: '',
  siglaDocumento: '',
  ativo: true,
  sequencial: false,
  sequencialIniciado: false,
  idDisponibilidade: 468,
  descricaoDisponibilidade: null,
};
