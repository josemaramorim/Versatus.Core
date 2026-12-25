import { buildApiEndpoint, getApiHeaders } from '../../../config/api';
import { PAGAR_RECEBER, SITUACAO_DOCUMENTO } from './types';

// Edição do documento (E4-T09a2) — contracts/documento.md §Operações e §Edição. O estado da tela é o
// `DocumentoEdicaoDto` (camelCase); a API não guarda estado: cada troca de campo envia o documento inteiro a
// `POST /documento/edicao/*` e a tela segue com o documento devolvido. Nenhum cálculo é feito aqui.

/** ProcessoOrigem.Documento (GLOTIPOENUMERADO 133). */
export const PROCESSO_ORIGEM_DOCUMENTO = 133;

export interface IParcelaEdicao {
  idDocumentoParcela: number;
  numeroParcela: number;
  dataVencimento: string;
  valor: number;
  idPortador: number;
  idFormaCobranca: number;
  idSituacao: number;
  ativo: boolean;
  tipoRegistro: number;
  idCobrador: number | null;
  aVista: boolean | null;
  idBanco: number | null;
  numeroAgencia: string | null;
  digitoAgencia: string | null;
  contaCorrente: string | null;
  digitoConta: string | null;
  favorecido: string | null;
  tipoConta: string | null;
  cpfCnpjFavorecido: string | null;
  complemento: string | null;
  valorConvertido: number | null;
  itemFinanceiro: number | null;
  itemFinanceiroConvertido: number | null;
}

export interface ITributoEdicao {
  idTributo: number;
  idClasse: number | null;
  baseCalculo: number;
  percentual: number;
  valor: number;
}

export interface IItemFinanceiroEdicao {
  idDoctoItemFinanceiro: number;
  idItemFinanceiro: number;
  idAplicar: number;
  idAplicacao: number;
  idCalculo: number;
  valor: number;
  dias: number | null;
  aplicarComissao: boolean | null;
  idIndiceEconomico: number | null;
}

export interface IComissionadoEdicao {
  idComissionado: number;
  percentual: number | null;
}

export interface ICartaoEdicao {
  idBandeiraCartao: number;
  numeroAutorizacao: string | null;
  tipoCartao: number;
  taxa: number | null;
}

/** `DocumentoEdicaoDto`. Datas como `yyyy-mm-dd`. */
export interface IDocumentoEdicao {
  idDocumento: number;
  idTipoDocumento: number;
  numeroDocumento: string;
  idOperacao: number;
  idCondicaoPagamento: number;
  idIndiceEconomico: number;
  idIndiceConversao: number;
  idPortador: number;
  idFormaCobranca: number;
  idEntidade: number;
  pagarReceber: number;
  dataEmissao: string;
  valor: number;
  valorParcelado: number | null;
  valorConvertido: number | null;
  historico: string;
  numeroCedente: string;
  idProcessoOrigem: number | null;
  idOrigem: number | null;
  idSituacao: number;
  parcelas: IParcelaEdicao[];
  tributos: ITributoEdicao[];
  itensFinanceiros: IItemFinanceiroEdicao[];
  comissionados: IComissionadoEdicao[];
  cartao: ICartaoEdicao | null;
}

/** `2027-01-04T00:00:00` → `2027-01-04`. */
export const soData = (valor: string | null | undefined): string => (valor ? valor.slice(0, 10) : '');

export const hoje = (): string => {
  const d = new Date();
  const mes = String(d.getMonth() + 1).padStart(2, '0');
  const dia = String(d.getDate()).padStart(2, '0');
  return `${d.getFullYear()}-${mes}-${dia}`;
};

export const novaParcela = (doc: IDocumentoEdicao, numeroParcela: number): IParcelaEdicao => ({
  idDocumentoParcela: 0,
  numeroParcela,
  dataVencimento: doc.dataEmissao,
  valor: 0,
  idPortador: doc.idPortador,
  idFormaCobranca: doc.idFormaCobranca,
  idSituacao: SITUACAO_DOCUMENTO.Aberto,
  ativo: true,
  tipoRegistro: 223,
  idCobrador: null,
  aVista: null,
  idBanco: null,
  numeroAgencia: null,
  digitoAgencia: null,
  contaCorrente: null,
  digitoConta: null,
  favorecido: null,
  tipoConta: null,
  cpfCnpjFavorecido: null,
  complemento: null,
  valorConvertido: null,
  itemFinanceiro: null,
  itemFinanceiroConvertido: null,
});

/**
 * Documento novo: DocumentoFinanceiroBase() e o carregamento do ambiente do legado — emissão na data do sistema,
 * índice econômico e de conversão padrão (INDICEECONOMICOPADRAO) e portador padrão (PortadorPadrao).
 */
export const novoDocumento = (idIndicePadrao: number, idPortadorPadrao: number): IDocumentoEdicao => ({
  idDocumento: 0,
  idTipoDocumento: 0,
  numeroDocumento: '',
  idOperacao: 0,
  idCondicaoPagamento: 0,
  idIndiceEconomico: idIndicePadrao,
  idIndiceConversao: idIndicePadrao,
  idPortador: idPortadorPadrao,
  idFormaCobranca: 0,
  idEntidade: 0,
  pagarReceber: PAGAR_RECEBER.Receber,
  dataEmissao: hoje(),
  valor: 0,
  valorParcelado: null,
  valorConvertido: null,
  historico: '',
  numeroCedente: '',
  idProcessoOrigem: PROCESSO_ORIGEM_DOCUMENTO,
  idOrigem: null,
  idSituacao: SITUACAO_DOCUMENTO.Aberto,
  parcelas: [],
  tributos: [],
  itensFinanceiros: [],
  comissionados: [],
  cartao: null,
});

const parcelaParaEdicao = (p: any): IParcelaEdicao => ({
  idDocumentoParcela: p.idDocumentoParcela ?? 0,
  numeroParcela: p.numeroParcela ?? 0,
  dataVencimento: soData(p.dataVencimento),
  valor: p.valor ?? 0,
  idPortador: p.idPortador ?? 0,
  idFormaCobranca: p.idFormaCobranca ?? 0,
  idSituacao: p.idSituacao ?? SITUACAO_DOCUMENTO.Aberto,
  ativo: p.ativo ?? true,
  tipoRegistro: p.tipoRegistro ?? 223,
  idCobrador: p.idCobrador ?? null,
  aVista: p.aVista ?? null,
  idBanco: p.idBanco ?? null,
  numeroAgencia: p.numeroAgencia ?? null,
  digitoAgencia: p.digitoAgencia ?? null,
  contaCorrente: p.contaCorrente ?? null,
  digitoConta: p.digitoConta ?? null,
  favorecido: p.favorecido ?? null,
  tipoConta: p.tipoConta ?? null,
  cpfCnpjFavorecido: p.cpfCnpjFavorecido ?? null,
  complemento: p.complemento ?? null,
  valorConvertido: p.valorConvertido ?? null,
  itemFinanceiro: p.itemFinanceiro ?? null,
  itemFinanceiroConvertido: p.itemFinanceiroConvertido ?? null,
});

const itemParaEdicao = (i: any): IItemFinanceiroEdicao => ({
  idDoctoItemFinanceiro: i.idDoctoItemFinanceiro ?? 0,
  idItemFinanceiro: i.idItemFinanceiro ?? 0,
  idAplicar: i.idAplicar ?? 0,
  idAplicacao: i.idAplicacao ?? 0,
  // IdCalculo não tem coluna (vem do cadastro do item): o documento lido do banco não o traz.
  idCalculo: i.idCalculo ?? 0,
  valor: i.valor ?? 0,
  dias: i.dias ?? null,
  aplicarComissao: i.aplicarComissao ?? null,
  idIndiceEconomico: i.idIndiceEconomico ?? null,
});

/**
 * Resposta da API → estado da tela. Aceita o `DocumentoEdicaoDto` (respostas de `edicao/*`) e o
 * `DocumentoCompletoDto` (`GET /{id}/completo`): no completo, portador e forma de cobrança do cabeçalho
 * vêm da 1ª parcela (o documento gravado não tem essas colunas).
 */
export const paraEdicao = (resposta: any): IDocumentoEdicao => {
  const d = resposta?.documento ?? resposta ?? {};
  const parcelas = (resposta?.parcelas ?? d.parcelas ?? []).map(parcelaParaEdicao);
  return {
    idDocumento: d.idDocumento ?? 0,
    idTipoDocumento: d.idTipoDocumento ?? 0,
    numeroDocumento: d.numeroDocumento ?? '',
    idOperacao: d.idOperacao ?? 0,
    idCondicaoPagamento: d.idCondicaoPagamento ?? 0,
    idIndiceEconomico: d.idIndiceEconomico ?? 0,
    idIndiceConversao: d.idIndiceConversao ?? 0,
    idPortador: d.idPortador ?? parcelas[0]?.idPortador ?? 0,
    idFormaCobranca: d.idFormaCobranca ?? parcelas[0]?.idFormaCobranca ?? 0,
    idEntidade: d.idEntidade ?? 0,
    pagarReceber: d.pagarReceber ?? PAGAR_RECEBER.Receber,
    dataEmissao: soData(d.dataEmissao),
    valor: d.valor ?? 0,
    valorParcelado: d.valorParcelado ?? null,
    valorConvertido: d.valorConvertido ?? null,
    historico: d.historico ?? '',
    numeroCedente: d.numeroCedente ?? '',
    idProcessoOrigem: d.idProcessoOrigem ?? null,
    idOrigem: d.idOrigem ?? null,
    idSituacao: d.idSituacao ?? SITUACAO_DOCUMENTO.Aberto,
    parcelas,
    tributos: (resposta?.tributos ?? d.tributos ?? []).map((t: any) => ({
      idTributo: t.idTributo,
      idClasse: t.idClasse ?? null,
      baseCalculo: t.baseCalculo ?? 0,
      percentual: t.percentual ?? 0,
      valor: t.valor ?? 0,
    })),
    itensFinanceiros: (resposta?.itensFinanceiros ?? d.itensFinanceiros ?? []).map(itemParaEdicao),
    comissionados: (resposta?.comissionados ?? d.comissionados ?? []).map((c: any) => ({
      idComissionado: c.idComissionado,
      percentual: c.percentual ?? null,
    })),
    cartao: resposta?.cartao ?? d.cartao ?? null,
  };
};

/**
 * UI-D06 (binderControl_BinderEnableChanging): documento gravado só é editável se for de origem própria,
 * estiver Aberto e não tiver parcela movimentada. Devolve o motivo, ou null se pode editar.
 */
export const motivoBloqueio = (doc: IDocumentoEdicao, temMovimento: boolean): string | null => {
  if (doc.idDocumento === 0) return null;
  if (doc.idOrigem !== doc.idDocumento) return 'o documento foi gerado por outro processo';
  if (doc.idSituacao !== SITUACAO_DOCUMENTO.Aberto) return 'o documento não está Aberto';
  if (temMovimento) return 'o documento tem parcela movimentada';
  return null;
};

/**
 * UI-D08 (PermiteAlterarDadosBoleto): documento gravado, a receber, Aberto, de origem Documento e com parcela de
 * boleto pede confirmação antes de mudar valor, condição ou parcelas.
 */
export const exigeConfirmacaoBoleto = (doc: IDocumentoEdicao, temBoleto: boolean): boolean =>
  doc.idDocumento !== 0 &&
  doc.pagarReceber === PAGAR_RECEBER.Receber &&
  doc.idSituacao === SITUACAO_DOCUMENTO.Aberto &&
  doc.idProcessoOrigem === PROCESSO_ORIGEM_DOCUMENTO &&
  temBoleto;

export const MSG_BOLETO = // FDocumento.cs:1834-1836 (UpdateParcelaDadosBoleto)
  "Este documento possui 'BOLETO' gerado.\r\nPortanto para seguir com esta alteração o sistema cancelará os dados de boleto e " +
  'será necessário GERAR novamente os boletos.\r\nSe necessário entrar em contato com seu cliente e/ou cancelar MANUALMENTE ' +
  'na instituição financeira se já feito a REMESSA.\r\n\r\nConfirma este procedimento ?';

export type RespostaEdicao = { ok: true; documento: IDocumentoEdicao } | { ok: false; mensagem: string };

/** `POST /api/financeiro/documento/edicao/{rota}` — não grava. */
export const editar = async (rota: string, corpo: Record<string, unknown>): Promise<RespostaEdicao> => {
  try {
    const resposta = await fetch(buildApiEndpoint(`/api/financeiro/documento/edicao/${rota}`), {
      method: 'POST',
      headers: getApiHeaders({ 'Content-Type': 'application/json' }),
      body: JSON.stringify(corpo),
    });
    const dados = await resposta.json().catch(() => ({}));
    return resposta.ok
      ? { ok: true, documento: paraEdicao(dados) }
      : { ok: false, mensagem: dados?.message ?? 'Não foi possível aplicar a alteração.' };
  } catch {
    return { ok: false, mensagem: 'Não foi possível falar com o servidor.' };
  }
};

/** Valor de um parâmetro do sistema (`GET /api/parametro/{chave}`); ausente ou inválido → 0. */
export const parametroInt = async (chave: string): Promise<number> => {
  try {
    const resposta = await fetch(buildApiEndpoint(`/api/parametro/${chave}`), { headers: getApiHeaders() });
    const dados = resposta.ok ? await resposta.json() : null;
    const valor = Number.parseInt(String(dados?.valor ?? ''), 10);
    return Number.isNaN(valor) ? 0 : valor;
  } catch {
    return 0;
  }
};

/** `GET /documento/tipo-documento/{id}/sequencial` — UI-D04 / VAL-E4-02. Desconhecido → false. */
export const tipoDocumentoSequencial = async (idTipoDocumento: number): Promise<boolean> => {
  if (!idTipoDocumento) return false;
  try {
    const resposta = await fetch(
      buildApiEndpoint(`/api/financeiro/documento/tipo-documento/${idTipoDocumento}/sequencial`),
      { headers: getApiHeaders() },
    );
    return resposta.ok ? (await resposta.json()) === true : false;
  } catch {
    return false;
  }
};
