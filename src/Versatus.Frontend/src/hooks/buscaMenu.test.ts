import { describe, it, expect } from 'vitest';
import type { ModuloMenuDto } from '../types/menu';
import { achatarMenu, buscarNoMenu, favoritosComoItens, LIMITE_RESULTADOS } from './buscaMenu';

// docs/spec_busca_menu.md — BM-03..BM-06, BM-08.

const rotina = (idRotina: number, nome: string, rota: string) => ({
  idRotina, nome, objeto: null, rotaWeb: null, ordem: 0, rotaCompleta: rota,
});

const modulos: ModuloMenuDto[] = [
  {
    idModulo: 1, nome: 'ACESSO GLOBAL', prefixoRota: '/acesso-global', iconeMui: null, corHex: '#1976d2', ordem: 1,
    menus: [
      {
        idMenu: 10, descricao: 'ACESSO GLOBAL', ordem: 1, rotinas: [], subMenus: [
          {
            idMenu: 11, descricao: 'Cadastros', ordem: 1, subMenus: [], rotinas: [
              rotina(1, 'Condição de pagamento', '/acesso-global/condicaopagamento'),
              rotina(2, 'Cidade', '/acesso-global/cidade'),
              rotina(3, 'CATEGORIA', '/acesso-global/categoria'),
            ],
          },
        ],
      },
    ],
  },
  {
    idModulo: 5, nome: 'GESTÃO FINANCEIRA', prefixoRota: '/financeiro', iconeMui: null, corHex: '#2e7d32', ordem: 2,
    menus: [
      {
        idMenu: 20, descricao: 'Movimentação', ordem: 1, subMenus: [], rotinas: [
          rotina(4, 'Documento financeiro', '/financeiro/documento'),
          rotina(5, 'Lançamento de cidade avulso', '/financeiro/avulso'),
        ],
      },
      {
        idMenu: 21, descricao: 'Atalhos', ordem: 2, subMenus: [], rotinas: [
          rotina(4, 'Documento financeiro', '/financeiro/documento'),
        ],
      },
    ],
  },
];

const itens = achatarMenu(modulos);
const nomes = (texto: string) => buscarNoMenu(itens, texto).map((i) => i.nome);

describe('busca no menu', () => {
  it('BM-06: caminho sem repetir o módulo, nomes em caixa alta formatados, uma linha por caminho', () => {
    const cat = itens.find((i) => i.idRotina === 3)!;
    expect(cat.nome).toBe('Categoria');
    expect(cat.caminho).toBe('Acesso Global › Cadastros');
    expect(cat.corHex).toBe('#1976d2');
    expect(itens.filter((i) => i.idRotina === 4).map((i) => i.caminho)).toEqual([
      'Gestão Financeira › Movimentação',
      'Gestão Financeira › Atalhos',
    ]);
  });

  it('BM-04: ignora acento e maiúsculas, palavras em qualquer ordem', () => {
    expect(nomes('cond pag')).toEqual(['Condição de pagamento']);
    expect(nomes('PAG CONDICAO')).toEqual(['Condição de pagamento']);
    expect(nomes('gestao documento')).toEqual(['Documento financeiro', 'Documento financeiro']);
  });

  it('BM-03: acha pelo caminho (módulo e menus)', () => {
    expect(nomes('global cidade')).toEqual(['Cidade']);
    expect(nomes('cadastros')).toEqual(['Categoria', 'Cidade', 'Condição de pagamento']);
  });

  it('BM-05: começa com o texto, depois contém, depois só pelo caminho', () => {
    expect(nomes('cidade')).toEqual(['Cidade', 'Lançamento de cidade avulso']);
    expect(nomes('financeira')).toEqual(['Documento financeiro', 'Documento financeiro', 'Lançamento de cidade avulso']);
  });

  it('BM-05: no máximo 50 resultados', () => {
    const muitos = Array.from({ length: 80 }, (_, i) => ({
      idRotina: i, nome: `Rotina ${i}`, caminho: 'M', rota: `/r${i}`, idModulo: 1, corHex: null,
    }));
    expect(buscarNoMenu(muitos, 'rotina')).toHaveLength(LIMITE_RESULTADOS);
  });

  it('texto vazio não busca', () => {
    expect(buscarNoMenu(itens, '   ')).toEqual([]);
  });

  it('BM-08: favoritos no formato dos resultados, com o módulo para trocar o menu lateral', () => {
    const fav = favoritosComoItens(
      [{ idFavorito: 1, idRotina: 4, nomeRotina: 'Documento financeiro', rotaCompleta: '/financeiro/documento',
        nomeModulo: 'GESTÃO FINANCEIRA', corHex: '#2e7d32', caminhoCompleto: 'Gestão Financeira › Movimentação' }],
      modulos,
    );
    expect(fav).toEqual([{ idRotina: 4, nome: 'Documento financeiro', caminho: 'Gestão Financeira › Movimentação',
      rota: '/financeiro/documento', idModulo: 5, corHex: '#2e7d32' }]);
  });
});
