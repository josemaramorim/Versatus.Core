import type { CadastroModalMode } from '../../../types/cadastro';
import type { RegistroDinamico } from '../../../components/crud/CadastroDinamico';
import { buildApiEndpoint, getApiHeaders } from '../../../config/api';

// Regras de tela da Cidade — docs/spec_cadastro_cidade_bairro.md v1.0 (PX-20b). O servidor (CidadeService) repete
// todas e confere as que não estão aqui (VAL-CI-01..09).

/** CB-D1 — trava do registro do sistema (OP-CI-04): igual a CadastroRegras.MsgRegistroSistema. */
export const MSG_REGISTRO_SISTEMA = 'Este registro é do sistema e só pode ser alterado pelo usuário master.';

/** Resposta de `GET /api/Cidade/info-pais/{idPais}` (SetInfoPais, Cidade.cs:210-250). */
export interface IInfoPaisCidade {
  cep?: string | null;
  codigoIBGE?: string | null;
  uf?: string | null;
}

/**
 * OP-CI-01 / CB-D3 — SetInfoPais: trocar o país sempre grava CEP, Cód. IBGE e UF. País da filial (ou sem país) →
 * os três vazios; país estrangeiro → CEP 00000000, Cód. IBGE 9999999 e UF do estado EX.
 */
export function aplicarInfoPais(registro: RegistroDinamico, info: IInfoPaisCidade | null): RegistroDinamico {
  return { ...registro, cep: info?.cep ?? '', codigoIBGE: info?.codigoIBGE ?? '', uf: info?.uf ?? null };
}

export async function buscarInfoPais(idPais: number): Promise<IInfoPaisCidade | null> {
  const r = await fetch(buildApiEndpoint(`/api/Cidade/info-pais/${idPais}`), { headers: getApiHeaders() }).catch(() => null);
  return r?.ok ? ((await r.json()) as IInfoPaisCidade) : null;
}

export function aoAlterarCidade(
  campo: string,
  valor: any,
  registro: RegistroDinamico,
  _modo: CadastroModalMode,
  consultar: (idPais: number) => Promise<IInfoPaisCidade | null> = buscarInfoPais,
): RegistroDinamico | Promise<RegistroDinamico> {
  if (campo !== 'idPais') return registro;
  if (valor == null || valor === '' || Number(valor) <= 0) return aplicarInfoPais(registro, null);
  return consultar(Number(valor)).then((info) => aplicarInfoPais(registro, info));
}
