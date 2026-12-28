import { buildApiEndpoint, getApiHeaders } from '../../../config/api';
import type { IDisponibilidade } from './types';

// Chamadas da tela do tipo de documento — docs/spec_ftipodocumento.md §4 (E5-T09b0b).

export const API = '/api/TipoDocumento';

export async function buscarDisponibilidades(): Promise<IDisponibilidade[]> {
  const r = await fetch(buildApiEndpoint(`${API}/disponibilidades`), { headers: getApiHeaders() });
  return r.ok ? await r.json() : [];
}
