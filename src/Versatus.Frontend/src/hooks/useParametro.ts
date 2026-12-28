import { useEffect, useState } from 'react';
import { buildApiEndpoint, getApiHeaders } from '../config/api';

/** Valor de um parâmetro do sistema (GET /api/parametro/{chave}); ausente ou erro = null. */
export function useParametro(chave: string): string | null {
  const [valor, setValor] = useState<string | null>(null);
  useEffect(() => {
    let ativo = true;
    fetch(buildApiEndpoint(`/api/parametro/${chave}`), { headers: getApiHeaders() })
      .then((r) => (r.ok ? r.json() : null))
      .then((d) => ativo && setValor(d?.valor == null ? null : String(d.valor)))
      .catch(() => ativo && setValor(null));
    return () => {
      ativo = false;
    };
  }, [chave]);
  return valor;
}

/** Parâmetro booleano: o banco grava "True"/"False" (GLOPARAMETROVALOR.VALOR); ausente = false. */
export function useParametroBool(chave: string): boolean {
  return (useParametro(chave) ?? '').toLowerCase() === 'true';
}
