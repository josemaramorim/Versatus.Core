import { buildApiEndpoint, getApiHeaders } from '../../../config/api';
import type { IProcessoHistorico } from './types';

// Regras de tela do histórico padrão — docs/spec_fhistoricopadrao.md §5.3 (E5-T09b0a), sem renderização para
// poderem ser testadas (schema.test.ts).

export const API = '/api/HistoricoPadrao';

/** UI-H01 — setter IdProcesso (HistoricoPadrao.cs:306-321): trocar o processo limpa o texto; o mesmo, não. */
export function trocarProcesso<T extends { idProcesso: number | null; textoPadrao: string | null }>(atual: T, novo: number | null): T {
  if ((atual.idProcesso ?? null) === (novo ?? null)) return atual;
  return { ...atual, idProcesso: novo, textoPadrao: null };
}

/** UI-H02 — campos do processo escolhido; sem processo (ou sem classe de histórico), lista vazia. */
export function camposDoProcesso(processos: IProcessoHistorico[], idProcesso: number | null): string[] {
  return processos.find((p) => p.idProcesso === idProcesso)?.campos ?? [];
}

/**
 * UI-H03 — buttonAdcionarCampo_Click (FHistoricoPadrao.cs:331-345): insere "{campo}" na posição do cursor
 * (Text.Insert(SelectionStart, ...): um texto selecionado não é apagado) e devolve onde o cursor fica: logo depois
 * da marcação. Sem campo escolhido, nada muda.
 */
export function inserirMarcacao(texto: string | null, posicao: number, campo: string | null): { texto: string; cursor: number } {
  const atual = texto ?? '';
  const pos = Math.max(0, Math.min(posicao, atual.length));
  if (!campo) return { texto: atual, cursor: pos };
  const marcacao = `{${campo}}`;
  return { texto: atual.slice(0, pos) + marcacao + atual.slice(pos), cursor: pos + marcacao.length };
}

export async function buscarProcessos(): Promise<IProcessoHistorico[]> {
  const r = await fetch(buildApiEndpoint(`${API}/processos`), { headers: getApiHeaders() });
  return r.ok ? await r.json() : [];
}
