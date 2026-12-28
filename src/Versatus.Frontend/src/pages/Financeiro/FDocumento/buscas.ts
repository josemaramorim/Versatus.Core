import { buildApiEndpoint, getApiHeaders } from '../../../config/api';
import type { IItemLookup } from '../../../components/common/Lookup';
import { PAGAR_RECEBER } from './types';

// Buscas dos lookups de entidade — usadas pela edição do documento (E4-T09a2) e pela pesquisa de parcelas (E4-T09b).

/** Busca por id (o Lookup resolve a descrição do valor carregado buscando o próprio id). */
export const porId = async (rota: string, texto: string, campoId: string, campoDescricao: string): Promise<IItemLookup[]> => {
  if (!/^\d+$/.test(texto.trim())) return [];
  const r = await fetch(buildApiEndpoint(`${rota}/${texto.trim()}`), { headers: getApiHeaders() });
  if (!r.ok) return [];
  const item = await r.json();
  return item?.[campoId] ? [{ id: item[campoId], descricao: item[campoDescricao] ?? `#${item[campoId]}` }] : [];
};

/** Busca de entidade conforme a ação (UI-D03): cliente, fornecedor ou instituição financeira. */
export const buscarEntidades = (pagarReceber: number) => async (texto: string): Promise<IItemLookup[]> => {
  if (pagarReceber === PAGAR_RECEBER.MovimentoCartao) {
    const r = await fetch(buildApiEndpoint(`/api/financeiro/lookups/instituicoes-financeiras?texto=${encodeURIComponent(texto)}`), {
      headers: getApiHeaders(),
    });
    return r.ok ? r.json() : [];
  }
  const papel = pagarReceber === PAGAR_RECEBER.Pagar ? 'isfornecedor' : 'iscliente';
  const params = new URLSearchParams({ page: '1', limit: '20', search: texto, role: papel });
  const [r, exato] = await Promise.all([
    fetch(buildApiEndpoint(`/api/Entidade/paginado?${params.toString()}`), { headers: getApiHeaders() }),
    porId('/api/Entidade', texto, 'idEntidade', 'nome'),
  ]);
  const dados = r.ok ? await r.json() : null;
  const lista: IItemLookup[] = (dados?.items ?? []).map((e: any) => ({ id: e.idEntidade, descricao: e.nome }));
  return [...exato, ...lista.filter((e) => !exato.some((x) => x.id === e.id))];
};
