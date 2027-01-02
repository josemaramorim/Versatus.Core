import { buildApiEndpoint, getApiHeaders } from '../../../config/api';

// Chamadas da tela do tipo de comissão — docs/spec_ftipocomissao.md §6.

export const API = '/api/TipoComissao';

/** TC-07: CalculoComissao da filial logada; a aba Tipo regra só aparece com Avançado (898). */
export interface IContextoTipoComissao {
  calculoComissao: number | null;
  mostraRegras: boolean;
}

export async function buscarContexto(): Promise<IContextoTipoComissao> {
  const r = await fetch(buildApiEndpoint(`${API}/contexto`), { headers: getApiHeaders() }).catch(() => null);
  return r?.ok ? await r.json() : { calculoComissao: null, mostraRegras: false };
}
