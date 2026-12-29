import type { CadastroModalMode } from '../../../types/cadastro';
import type { RegistroDinamico } from '../../../components/crud/CadastroDinamico';
import { buildApiEndpoint, getApiHeaders } from '../../../config/api';

// Regras de tela do Bairro — docs/spec_cadastro_cidade_bairro.md v1.0 (PX-20b). O servidor (BairroService) repete
// todas e confere as que não estão aqui (VAL-BA-01..04).

/** OP-BA-02 — a UF do bairro é a da cidade (Bairro.Uf, Bairro.cs:378-388): só mostrada. */
export function aplicarUfCidade(registro: RegistroDinamico, uf: string | null): RegistroDinamico {
  return { ...registro, uf: uf ?? '' };
}

export async function buscarUfCidade(idCidade: number): Promise<string | null> {
  const r = await fetch(buildApiEndpoint(`/api/Cidade/${idCidade}`), { headers: getApiHeaders() }).catch(() => null);
  return r?.ok ? (((await r.json()) as { uf?: string | null }).uf ?? null) : null;
}

export function aoAlterarBairro(
  campo: string,
  valor: any,
  registro: RegistroDinamico,
  _modo: CadastroModalMode,
  consultar: (idCidade: number) => Promise<string | null> = buscarUfCidade,
): RegistroDinamico | Promise<RegistroDinamico> {
  if (campo !== 'idCidade') return registro;
  if (valor == null || valor === '' || Number(valor) <= 0) return aplicarUfCidade(registro, null);
  return consultar(Number(valor)).then((uf) => aplicarUfCidade(registro, uf));
}
