import { buildApiEndpoint, getApiHeaders } from '../../../config/api';
import type { IEnumerados } from './types';

// Chamadas da tela do índice econômico — docs/spec_findiceeconomico.md §4 (E5-T09b0c0).

export const API = '/api/IndiceEconomico';

const VAZIO: IEnumerados = { tiposIndice: [], tiposCorrecao: [], modosCorrecao: [] };

export async function buscarEnumerados(): Promise<IEnumerados> {
  const r = await fetch(buildApiEndpoint(`${API}/enumerados`), { headers: getApiHeaders() });
  return r.ok ? await r.json() : VAZIO;
}
