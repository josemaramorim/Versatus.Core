// Parâmetros lidos pela tela da Entidade — docs/spec_entidade_parametros.md (Regra 21).

/**
 * EP-03 — TipoPessoaPadraoEntidade (enumerado EntidadeFisicaJuridica, nível Empresa): tipo de pessoa da entidade
 * nova. Sem valor, Física (legado Entidade.cs:199-204). Códigos do GLOTIPOENUMERADO: 2 Física, 3 Jurídica.
 */
export function tipoPessoaPadrao(valor: string | null): 2 | 3 {
  const v = (valor ?? '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').trim().toLowerCase();
  return v === '3' || v === 'juridica' ? 3 : 2;
}

/** EP-04 — ClienteConsumidor (nível Empresa): essa entidade abre só para consulta (legado FEntidade.PermiteEditarEntidade). */
export function ehClienteConsumidor(valor: string | null, codigo: unknown): boolean {
  const id = Number(valor);
  return Number.isInteger(id) && id > 0 && id === Number(codigo);
}

export const MSG_CLIENTE_CONSUMIDOR = 'Esta entidade é o cliente consumidor (parâmetro) e não pode ser alterada.';
