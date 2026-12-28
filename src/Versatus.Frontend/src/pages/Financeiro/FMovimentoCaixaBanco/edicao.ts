import { buildApiEndpoint, getApiHeaders } from '../../../config/api';
import type { IItemLookup } from '../../../components/common/Lookup';
import { CONTA_TIPO, PROCESSO_ORIGEM } from './types';
import type { IMovimentoEdicao, IMovimentoForm } from './types';

// Edição do lançamento manual (E5-T09a) — contracts/movimento.md. A API não guarda estado: cada troca de campo envia o
// movimento inteiro a `POST /movimento/edicao/*` e a tela segue com o devolvido. Nenhum cálculo é feito aqui.

const BASE = '/api/financeiro/movimento';

export type RespostaEdicao = { ok: true; movimento: IMovimentoEdicao } | { ok: false; mensagem: string };

const mensagemDe = async (r: Response): Promise<string> => {
  const corpo = await r.json().catch(() => ({}));
  return corpo?.message || 'Não foi possível aplicar os valores padrão.';
};

/** `POST /movimento/edicao/{rota}`. */
export const editar = async (rota: string, corpo?: Record<string, unknown>): Promise<RespostaEdicao> => {
  const r = await fetch(buildApiEndpoint(`${BASE}/edicao/${rota}`), {
    method: 'POST',
    headers: getApiHeaders({ 'Content-Type': 'application/json' }),
    body: corpo ? JSON.stringify(corpo) : undefined,
  });
  return r.ok ? { ok: true, movimento: (await r.json()) as IMovimentoEdicao } : { ok: false, mensagem: await mensagemDe(r) };
};

/** O movimento gravado como `MovimentoEdicaoDto` (o PUT exige o movimento como o GET devolveu). */
export const paraEdicao = (m: IMovimentoForm): IMovimentoEdicao => ({
  idMovimentoFinanceiro: m.idMovimentoFinanceiro,
  idCaixaBanco: m.idCaixaBanco,
  idOperacao: m.idOperacao,
  dataMovimento: m.dataMovimento,
  historico: m.historico,
  idNatureza: m.idNatureza,
  valor: m.valor,
  documento: m.documento,
  conciliado: m.conciliado,
  dataConciliacao: m.dataConciliacao,
  idEntidade: m.idEntidade,
  lancaMovtoEntidade: m.lancaMovtoEntidade,
  idNaturezaEntidade: m.idNaturezaEntidade,
  tipoEntidade: m.tipoEntidade,
  idProcessoOrigem: m.idProcessoOrigem,
});

/**
 * UI-M10 — BinderEnableChanging (1563-1577), na alteração: 'tudo' = só consulta (origem que não é Caixa/banco ou
 * transação entre filiais); 'parcial' = só histórico, documento e entidade (esta travada com movimento de entidade).
 */
export const travaAlteracao = (m: IMovimentoForm): 'tudo' | 'parcial' =>
  m.idProcessoOrigem !== PROCESSO_ORIGEM.CaixaBanco || m.idProcessoOrigemTransacao === PROCESSO_ORIGEM.TransacaoFilial
    ? 'tudo'
    : 'parcial';

/** UI-M01 — EditarCaixaBancoDominioPeriodo(true) (OP-E2-14): o caixa/banco só é editável na inclusão se o período permitir. */
export const podeEditarCaixaBanco = async (): Promise<boolean> => {
  const r = await fetch(buildApiEndpoint('/api/financeiro/dominio-periodo/pode-editar-caixa-banco?validarBanco=true'), {
    headers: getApiHeaders(),
  });
  if (!r.ok) return true; // sem a informação, o servidor confere na gravação (VAL-E5-96)
  return Boolean((await r.json())?.pode);
};

/** UI-M07 — `GET /movimento/{id}/cheque-emitido` (DÚVIDA-FM2); null quando não há cheque. */
export interface IChequeEmitido {
  cheque: number;
  dataVencimento: string | null;
  nominal: string | null;
}

export const buscarChequeEmitido = async (id: number): Promise<IChequeEmitido | null> => {
  const r = await fetch(buildApiEndpoint(`${BASE}/${id}/cheque-emitido`), { headers: getApiHeaders() });
  return r.ok ? ((await r.json()) as IChequeEmitido) : null;
};

/** Campo do erro da confirmação do saldo (VAL-E5-26, DÚVIDA-E5-12). */
export const CAMPO_CONFIRMAR_SALDO = 'ConfirmarSaldo';

/** UI-M11 — o 400 de saldo insuficiente traz o erro no campo `ConfirmarSaldo`; devolve a pergunta do legado (lang1). */
export const perguntaConfirmacaoSaldo = (erro: any): string | null => {
  const item = (erro?.errors ?? []).find((e: any) => (e?.campo ?? e?.Campo) === CAMPO_CONFIRMAR_SALDO);
  return item ? (item.mensagem ?? item.Mensagem ?? erro?.message ?? null) : null;
};

// ---- Listas ----------------------------------------------------------------------------------

/** Contas da filial com o tipo (caixa ou banco), para o filtro das operações (UI-M02). */
export interface ICaixaLookup extends IItemLookup {
  idTipoConta: number;
}

export const buscarCaixasBanco = async (texto: string): Promise<ICaixaLookup[]> => {
  const params = new URLSearchParams({ page: '1', limit: '20', texto });
  const r = await fetch(buildApiEndpoint(`/api/financeiro/caixa-banco/paginado?${params.toString()}`), { headers: getApiHeaders() });
  const dados = r.ok ? await r.json() : null;
  return (dados?.items ?? []).map((c: any) => ({ id: c.idCaixaBanco, descricao: c.descricao, idTipoConta: c.idTipoConta }));
};

/** Tipo da conta → `tipoOperacao` da lista de operações (sem conta = caixa, como o legado). */
export const tipoOperacaoDaConta = (idTipoConta: number | null | undefined): number =>
  idTipoConta === CONTA_TIPO.Banco ? 2 : 1;
