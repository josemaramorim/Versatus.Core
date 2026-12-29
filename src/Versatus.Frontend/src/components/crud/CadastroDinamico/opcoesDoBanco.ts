import { buildApiEndpoint, getApiHeaders } from '../../../config/api';
import { comOpcoesDoBanco, listasDoBanco } from './logica';
import type { IDescricaoCadastroDinamico } from './tipos';

// E7 — listas do GLOTIPOENUMERADO (Regra 19) que a descrição usa, pela rota GET /api/TipoEnumerado/{idPai}. Usado pela
// tela do cadastro e pelo botão Info do Lookup, que abre o formulário sem a tela.

type Lista = { value: number; label: string }[];

export async function descricaoComListas(d: IDescricaoCadastroDinamico): Promise<IDescricaoCadastroDinamico> {
  const ids = listasDoBanco(d);
  if (!ids.length) return d;
  const pares = await Promise.all(
    ids.map(async (id) => {
      const r = await fetch(buildApiEndpoint(`/api/TipoEnumerado/${id}`), { headers: getApiHeaders({ Accept: 'application/json' }) });
      if (!r.ok) throw new Error(`Falha ao buscar a lista ${id}`);
      return [id, (await r.json()) as Lista] as const;
    }),
  );
  return comOpcoesDoBanco(d, Object.fromEntries(pares));
}
