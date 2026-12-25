import { useEffect, useState } from 'react';
import { buildApiEndpoint, getApiHeaders } from '../../../config/api';

// Descrição dos códigos mostrados na consulta do documento (só leitura). Nenhum cálculo: só leitura das listas
// da API (`/api/financeiro/lookups/*` aceita `texto` = código, contracts/documento.md).

export const LOOKUP = {
  operacoes: '/api/financeiro/lookups/operacoes',
  tiposDocumento: '/api/financeiro/lookups/tipos-documento',
  portadores: '/api/financeiro/lookups/portadores',
  indices: '/api/financeiro/lookups/indices-economicos',
  itensFinanceiros: '/api/financeiro/lookups/itens-financeiros',
  tributos: '/api/financeiro/lookups/tributos',
  comissionados: '/api/financeiro/lookups/comissionados',
  bandeiras: '/api/financeiro/lookups/bandeiras-cartao',
  usuarios: '/api/financeiro/lookups/usuarios',
} as const;

const obterJson = async (rota: string): Promise<any> => {
  const resposta = await fetch(buildApiEndpoint(rota), { headers: getApiHeaders({ Accept: 'application/json' }) });
  return resposta.ok ? resposta.json() : null;
};

/** Descrição de um código numa lista de lookup (`?texto={id}`); sem achar → `#id`. */
export const buscarDescricaoLookup = async (rota: string, id: number, extra: Record<string, string> = {}): Promise<string> => {
  const params = new URLSearchParams({ ...extra, texto: String(id) });
  const itens = (await obterJson(`${rota}?${params.toString()}`)) as { id: number; descricao: string }[] | null;
  return itens?.find((i) => i.id === id)?.descricao ?? `#${id}`;
};

/** Descrições de vários códigos de uma mesma lista, resolvidas em paralelo. */
export const useDescricoesLookup = (
  rota: string,
  ids: (number | null | undefined)[],
  extra: Record<string, string> = {},
): Record<number, string> => {
  const [mapa, setMapa] = useState<Record<number, string>>({});
  const unicos = [...new Set(ids.filter((id): id is number => id != null && id > 0))];
  const chave = `${rota}|${JSON.stringify(extra)}|${unicos.join(',')}`;

  useEffect(() => {
    let ativo = true;
    if (unicos.length === 0) {
      setMapa({});
      return;
    }
    Promise.all(unicos.map(async (id) => [id, await buscarDescricaoLookup(rota, id, extra).catch(() => `#${id}`)] as const))
      .then((pares) => ativo && setMapa(Object.fromEntries(pares)))
      .catch(() => ativo && setMapa({}));
    return () => {
      ativo = false;
    };
  }, [chave]); // eslint-disable-line react-hooks/exhaustive-deps

  return mapa;
};

/** Um campo de um registro lido por id (ex.: `GET /api/Entidade/{id}` → `nome`). */
export const useCampoPorId = (rotaBase: string, id: number | null | undefined, campo: string): string => {
  const [valor, setValor] = useState('');
  useEffect(() => {
    let ativo = true;
    if (id == null || id <= 0) {
      setValor('');
      return;
    }
    obterJson(`${rotaBase}/${id}`)
      .then((d) => ativo && setValor(d?.[campo] ?? `#${id}`))
      .catch(() => ativo && setValor(`#${id}`));
    return () => {
      ativo = false;
    };
  }, [rotaBase, id, campo]);
  return valor;
};

/** Formas de cobrança (`GET /api/CondicaoPagamento/formas-cobranca`) → id → descrição. */
export const useFormasCobranca = (): Record<number, string> => {
  const [mapa, setMapa] = useState<Record<number, string>>({});
  useEffect(() => {
    let ativo = true;
    obterJson('/api/CondicaoPagamento/formas-cobranca')
      .then((lista: { idFormaCobranca: number; descricao: string }[] | null) =>
        ativo && setMapa(Object.fromEntries((lista ?? []).map((f) => [f.idFormaCobranca, f.descricao]))),
      )
      .catch(() => ativo && setMapa({}));
    return () => {
      ativo = false;
    };
  }, []);
  return mapa;
};
