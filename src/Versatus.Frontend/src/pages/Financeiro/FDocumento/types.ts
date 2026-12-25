import type { IDocumentoEdicao } from './edicao';

// Tela Documento financeiro (FDocumento) — spec: docs/spec_fdocumento.md (E4-T09a1 consulta, E4-T09a2 edição).
// Enums pelo valor inteiro do banco (GLOTIPOENUMERADO) — spec §3.1. No JSON trafegam como número.

/** PagarReceberTipo (idPai 171). */
export const PAGAR_RECEBER = { Pagar: 172, Receber: 173, MovimentoCartao: 1192 } as const;

/** SituacaoDocumento (idPai 82). */
export const SITUACAO_DOCUMENTO = { Aberto: 83, Liquidado: 85, LiquidadoParcial: 221, Cancelado: 281 } as const;

/** idPai dos enumerados usados na tela (GET /api/TipoEnumerado/{idPai}). */
export const ENUM_PAI = {
  pagarReceber: 171,
  situacao: 82,
  tipoRegistro: 222,
  aplicar: 246,
  aplicacao: 250,
  tipoMovimento: 253,
  tipoCartao: 562,
} as const;

export interface IBoletoParcela {
  boleto: boolean;
  nossoNumero: string | null;
  nossoNumeroFormatado?: string | null;
  linhaDigitavel: string | null;
  nomeArquivoRemessa: string | null;
  dataArquivoRemessa: string | null;
  remessa: boolean | null;
}

/** Movimento da parcela (FINDOCUMENTOMOVTO) — aba Parcela › Movimento. */
export interface IDocumentoMovto {
  idDocumentoMovto: number;
  idOrigem: number;
  idProcessoOrigem: number;
  tipoMovimento: number;
  dataMovimento: string;
  valor: number;
  valorMovimento: number;
  valorMovimentoConvertido: number | null;
  variacaoCambial: number | null;
  valorConvertido: number | null;
}

/** Parcela (FINDOCUMENTOPARCELA). */
export interface IDocumentoParcela {
  idDocumentoParcela: number;
  numeroParcela: number;
  idSituacao: number;
  tipoRegistro: number;
  idPortador: number;
  idFormaCobranca: number;
  dataVencimento: string;
  valor: number;
  valorLiquidado: number | null;
  valorCancelado: number | null;
  complemento: string | null;
  /** Cobrança da parcela — diálogo Manutenção (E4-T09a3). */
  aVista?: boolean | null;
  dataCobranca?: string | null;
  idBanco?: number | null;
  numeroAgencia?: string | null;
  digitoAgencia?: string | null;
  contaCorrente?: string | null;
  digitoConta?: string | null;
  favorecido?: string | null;
  tipoConta?: string | null;
  cpfCnpjFavorecido?: string | null;
  boleto: IBoletoParcela;
  movimentos: IDocumentoMovto[];
}

export interface IDocumentoTributo {
  idTributo: number;
  baseCalculo: number;
  percentual: number;
  valor: number;
}

export interface IDoctoItemFinanceiro {
  idDoctoItemFinanceiro: number;
  idItemFinanceiro: number;
  idAplicar: number;
  idAplicacao: number;
  dias: number | null;
  valor: number;
  aplicarComissao: boolean | null;
}

export interface IDocumentoComissionado {
  idComissionado: number;
  percentual: number | null;
}

export interface IDocumentoCartao {
  idBandeiraCartao: number;
  numeroAutorizacao: string | null;
  tipoCartao: number;
  taxa: number | null;
}

/** Documento na tela: linha da grade (`DocumentoListaDto`) ou completo (`DocumentoCompletoDto`). */
export interface IDocumentoForm {
  idDocumento: number;
  idFilial: number;
  pagarReceber: number | null;
  idOperacao: number | null;
  idEntidade: number | null;
  idTipoDocumento: number | null;
  numeroDocumento: string;
  dataEmissao: string | null;
  valor: number | null;
  valorParcelado: number | null;
  valorLiquidado: number | null;
  valorCancelado: number | null;
  valorRevertido: number | null;
  idSituacao: number | null;
  idIndiceEconomico: number | null;
  idCondicaoPagamento: number | null;
  numeroCedente: string;
  historico: string;
  idOrigem: number | null;
  idUsuarioInclusao: number | null;
  dataInclusao: string | null;
  idUsuarioAlteracao: number | null;
  dataAlteracao: string | null;
  documentoLiberado: boolean;
  dataLiberacao: string | null;
  /** Só na grade (DÚVIDA-FD1). */
  nomeEntidade: string | null;
  descricaoOperacao: string | null;
  parcelas: IDocumentoParcela[];
  tributos: IDocumentoTributo[];
  itensFinanceiros: IDoctoItemFinanceiro[];
  comissionados: IDocumentoComissionado[];
  cartao: IDocumentoCartao | null;
  /** Estado da edição (`DocumentoEdicaoDto`), enviado em POST/PUT (E4-T09a2). */
  edicao: IDocumentoEdicao | null;
}

export const defaultValues: IDocumentoForm = {
  idDocumento: 0,
  idFilial: 0,
  pagarReceber: null,
  idOperacao: null,
  idEntidade: null,
  idTipoDocumento: null,
  numeroDocumento: '',
  dataEmissao: null,
  valor: null,
  valorParcelado: null,
  valorLiquidado: null,
  valorCancelado: null,
  valorRevertido: null,
  idSituacao: null,
  idIndiceEconomico: null,
  idCondicaoPagamento: null,
  numeroCedente: '',
  historico: '',
  idOrigem: null,
  idUsuarioInclusao: null,
  dataInclusao: null,
  idUsuarioAlteracao: null,
  dataAlteracao: null,
  documentoLiberado: false,
  dataLiberacao: null,
  nomeEntidade: null,
  descricaoOperacao: null,
  parcelas: [],
  tributos: [],
  itensFinanceiros: [],
  comissionados: [],
  cartao: null,
  edicao: null,
};
