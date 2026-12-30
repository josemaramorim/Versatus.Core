import type { FavoritoDto, MenuItemDto, ModuloMenuDto } from '../types/menu';
import { formatarRotulo } from './caminhoRotina';

// Busca de rotinas no menu já carregado (GET /api/menu/arvore). Spec: docs/spec_busca_menu.md (BM-03..BM-06, BM-08).

export interface ItemBuscaMenu {
  idRotina: number;
  nome: string;
  /** "Módulo › Menu › Submenu" (BM-06). */
  caminho: string;
  rota: string;
  idModulo: number | null;
  corHex: string | null;
}

export const LIMITE_RESULTADOS = 50;

/** Sem acento e em minúsculas (BM-04). */
export const normalizarBusca = (texto: string): string =>
  texto.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().trim();

/** Achata a árvore: um item por rotina e por caminho em que ela aparece (BM-06). */
export function achatarMenu(modulos: ModuloMenuDto[]): ItemBuscaMenu[] {
  const itens: ItemBuscaMenu[] = [];
  const nomeModuloNorm = (m: ModuloMenuDto) => normalizarBusca(m.nome);

  const visitar = (modulo: ModuloMenuDto, menu: MenuItemDto, trilha: string[]) => {
    const caminhoMenus = [...trilha, menu.descricao];
    for (const r of menu.rotinas) {
      const partes = [modulo.nome, ...caminhoMenus.filter((d) => normalizarBusca(d) !== nomeModuloNorm(modulo))];
      itens.push({
        idRotina: r.idRotina,
        nome: formatarRotulo(r.nome),
        caminho: partes.map(formatarRotulo).join(' › '),
        rota: r.rotaCompleta,
        idModulo: modulo.idModulo,
        corHex: modulo.corHex,
      });
    }
    for (const sub of menu.subMenus) visitar(modulo, sub, caminhoMenus);
  };

  for (const modulo of modulos) for (const menu of modulo.menus) visitar(modulo, menu, []);

  // A mesma rotina no mesmo caminho só uma vez.
  const vistos = new Set<string>();
  return itens.filter((i) => {
    const chave = `${i.idRotina}|${i.caminho}`;
    if (vistos.has(chave)) return false;
    vistos.add(chave);
    return true;
  });
}

/**
 * BM-03..BM-05: cada palavra precisa estar no nome ou no caminho; ordem = nome começa com o texto,
 * depois nome contém o texto, depois só pelo caminho; alfabética dentro de cada grupo; até 50.
 */
export function buscarNoMenu(itens: ItemBuscaMenu[], texto: string): ItemBuscaMenu[] {
  const consulta = normalizarBusca(texto);
  if (!consulta) return [];
  const palavras = consulta.split(/\s+/).filter(Boolean);

  const comGrupo = itens
    .map((item) => {
      const nome = normalizarBusca(item.nome);
      const alvo = `${nome} ${normalizarBusca(item.caminho)}`;
      if (!palavras.every((p) => alvo.includes(p))) return null;
      const grupo = nome.startsWith(consulta) ? 0 : palavras.every((p) => nome.includes(p)) ? 1 : 2;
      return { item, grupo };
    })
    .filter((x): x is { item: ItemBuscaMenu; grupo: number } => x !== null);

  comGrupo.sort((a, b) => a.grupo - b.grupo || a.item.nome.localeCompare(b.item.nome, 'pt-BR'));
  return comGrupo.slice(0, LIMITE_RESULTADOS).map((x) => x.item);
}

/** BM-08: favoritos no mesmo formato dos resultados. */
export function favoritosComoItens(favoritos: FavoritoDto[], modulos: ModuloMenuDto[]): ItemBuscaMenu[] {
  return favoritos.map((f) => {
    const modulo = modulos.find((m) => normalizarBusca(m.nome) === normalizarBusca(f.nomeModulo));
    return {
      idRotina: f.idRotina,
      nome: formatarRotulo(f.nomeRotina),
      caminho: f.caminhoCompleto,
      rota: f.rotaCompleta,
      idModulo: modulo?.idModulo ?? null,
      corHex: f.corHex,
    };
  });
}
