import { buildApiEndpoint, getApiHeaders } from '../../../config/api';

// Rotina "Cliente SPC" (FClienteSPC, rotina 162) — docs/spec_entidade_cliente_parte4.md. Enumerados pelo código do
// GLOTIPOENUMERADO (Regra 19): a lista do tipo vem do banco (grupo 565).

export const GRUPO_TIPO_SPC = 565;
export const GRUPO_MEIO_SPC = 569;
export const GRUPO_SITUACAO_SPC = 891;

export const TIPO_REGISTRO = 566;
export const TIPO_CONSULTA = 567;
export const TIPO_BAIXA = 568;

/** FClienteSPC idioma item 1 (VAL-SPC-01). */
export const MSG_CLIENTE_OBRIGATORIO = 'Deve ser informado um cliente';
/** CL4-D3. */
export const MSG_TIPO_OBRIGATORIO = 'Deve ser informado o tipo do lançamento.';
export const MSG_HISTORICO_VAZIO = 'Nenhum lançamento no SPC.';

export interface IHistoricoSpc {
  idClienteSpc: number;
  tipoSpc: number;
  data: string;
  meioSpc: number;
  observacao: string | null;
  usuario: string;
}

export interface IDadosSpc {
  idCliente: number;
  nome: string;
  idConceitoAtual: number | null;
  conceitoAtual: string | null;
  situacaoSpc: number;
  historico: IHistoricoSpc[];
}

export interface ISugestaoSpc {
  data: string;
  meioSpc: number;
  restricao: boolean;
  idConceito: number | null;
}

export interface ILancamentoSpc {
  tipoSpc: number | null;
  data: string;
  meioSpc: number;
  restricao: boolean;
  idConceito: number | null;
  observacao: string;
}

/** OP-SPC-01: o lançamento novo antes de escolher o tipo. */
export const lancamentoVazio = (hoje: string): ILancamentoSpc => ({
  tipoSpc: null,
  data: hoje,
  meioSpc: 570,
  restricao: false,
  idConceito: null,
  observacao: '',
});

/** OP-SPC-03 (LigarControlesTipoSPC): o que a tela mostra para cada tipo. */
export const camposVisiveis = (tipo: number | null) => ({
  restricao: tipo === TIPO_CONSULTA,
  conceito: tipo === TIPO_BAIXA,
});

/** OP-SPC-02 (SetarDefault): trocar o tipo zera a restrição e aplica o conceito sugerido pelo servidor. */
export const aplicarTipo = (l: ILancamentoSpc, tipo: number | null, sugestao: ISugestaoSpc | null): ILancamentoSpc => ({
  ...l,
  tipoSpc: tipo,
  restricao: false,
  idConceito: tipo === TIPO_BAIXA ? (sugestao?.idConceito ?? null) : null,
});

/** VAL-SPC-01 / CL4-D3: a mensagem que impede seguir, ou null. */
export const validarIr = (idCliente: number | null) => (idCliente ? null : MSG_CLIENTE_OBRIGATORIO);
export const validarLancamento = (l: ILancamentoSpc) => (l.tipoSpc ? null : MSG_TIPO_OBRIGATORIO);

/** Corpo do POST: só o que o usuário escolhe (data, meio e usuário são do servidor, CL4-D2). */
export const paraBackend = (idCliente: number, l: ILancamentoSpc) => {
  const v = camposVisiveis(l.tipoSpc);
  return {
    idCliente,
    tipoSpc: l.tipoSpc,
    restricao: v.restricao ? l.restricao : false,
    idConceito: v.conceito ? l.idConceito : null,
    observacao: l.observacao.trim() === '' ? null : l.observacao,
  };
};

/** Data do servidor (ISO) para dd/mm/aaaa. */
export const dataCurta = (iso: string) => {
  const [a, m, d] = iso.slice(0, 10).split('-');
  return `${d}/${m}/${a}`;
};

const API = '/api/ClienteSpc';

const lerErro = async (r: Response) => {
  const corpo = await r.json().catch(() => null);
  return (corpo?.message as string) ?? 'Erro ao gravar o lançamento.';
};

export async function buscarDados(idCliente: number): Promise<IDadosSpc | null> {
  const r = await fetch(buildApiEndpoint(`${API}/${idCliente}`), { headers: getApiHeaders() });
  return r.ok ? r.json() : null;
}

export async function buscarSugestao(idCliente: number, tipo: number | null): Promise<ISugestaoSpc | null> {
  const q = tipo ? `?tipo=${tipo}` : '';
  const r = await fetch(buildApiEndpoint(`${API}/${idCliente}/sugestao${q}`), { headers: getApiHeaders() });
  return r.ok ? r.json() : null;
}

export async function gravar(idCliente: number, l: ILancamentoSpc): Promise<string | null> {
  const r = await fetch(buildApiEndpoint(API), {
    method: 'POST',
    headers: getApiHeaders({ 'Content-Type': 'application/json' }),
    body: JSON.stringify(paraBackend(idCliente, l)),
  });
  return r.ok ? null : lerErro(r);
}
