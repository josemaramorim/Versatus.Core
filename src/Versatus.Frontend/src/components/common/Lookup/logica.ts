import type { ModuloMenuDto } from '../../../types/menu';
import { montarCaminhoRotina } from '../../../hooks/caminhoRotina';
import type { CadastroModalMode } from '../../../types/cadastro';
import type { ChaveLookup, IEntradaLookup, IItemLookup } from './tipos';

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
export function modoDoCadastro(valor: ChaveLookup | null | undefined, somenteLeitura: boolean): CadastroModalMode {
  const comValor = temValor(valor);
  if (somenteLeitura) return comValor ? 'view' : 'none';
  return comValor ? 'edit' : 'insert';
}

/** Campo com valor: número maior que zero ou texto não vazio (chave texto, RV-49). */
export function temValor(valor: ChaveLookup | null | undefined): boolean {
  if (valor == null) return false;
  return typeof valor === 'string' ? valor.trim() !== '' : valor > 0;
}

/** Id gravado pelo cadastro do botão Info: texto só de dígitos vira número; o resto fica texto (ex.: UF). */
export function normalizarChave(id: unknown): ChaveLookup {
  if (typeof id === 'number') return id;
  const t = String(id ?? '').trim();
  return /^\d+$/.test(t) ? Number(t) : t;
}

/**
 * Itens devolvidos por uma rota própria da tela (`endpoint`): a chave passa por `normalizarChave`, como na busca do
 * catálogo — as rotas do Acesso Global devolvem o id como texto, e sem isso a descrição do valor gravado não era achada
 * (aparecia "#46038" no Bairro do endereço) e a escolha gravava o id como texto.
 */
export function itensDaRota(dados: unknown): IItemLookup[] {
  if (!Array.isArray(dados)) return [];
  return dados.map((x: any) => ({ ...x, id: normalizarChave(x?.id), descricao: String(x?.descricao ?? '') }));
}

/** F5 = Informação (LookupHelper:657-658). */
export function ehTeclaInfo(tecla: string): boolean {
  return tecla === 'F5';
}
