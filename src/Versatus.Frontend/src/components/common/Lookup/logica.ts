import type { ModuloMenuDto } from '../../../types/menu';
import { montarCaminhoRotina } from '../../../hooks/caminhoRotina';
import type { CadastroModalMode } from '../../../types/cadastro';
import type { IEntradaLookup } from './tipos';

// Regras do componente Lookup — docs/spec_componente_lookup.md §2 (LookupHelper.SetButtonInfo / ExecutarRotina).

/** SetButtonInfo (LookupHelper:1431-1488): só com cadastro no sistema novo e com acesso à rotina (rota no menu). */
export function mostrarBotaoInfo(entrada: IEntradaLookup | undefined, modulos: ModuloMenuDto[] | undefined): boolean {
  if (!entrada?.cadastro) return false;
  if (!modulos) return false;
  return montarCaminhoRotina(modulos, entrada.cadastro.rota) !== null;
}

/**
 * ExecutarRotina (LookupHelper:1505-1508): com valor → abre o registro (LK-D1: Alterar); sem valor → Novo.
 * Campo só para ver (`ReadOnly` do legado, que não devolve valor) → abre só para ver.
 */
export function modoDoCadastro(valor: number | null | undefined, somenteLeitura: boolean): CadastroModalMode {
  const temValor = valor != null && valor > 0;
  if (somenteLeitura) return temValor ? 'view' : 'none';
  return temValor ? 'edit' : 'insert';
}

/** F5 = Informação (LookupHelper:657-658). */
export function ehTeclaInfo(tecla: string): boolean {
  return tecla === 'F5';
}
