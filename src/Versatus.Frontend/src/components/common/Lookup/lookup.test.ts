import { describe, it, expect, vi, afterEach } from 'vitest';
import { CATALOGO_LOOKUP, buscaEmLista, buscaLookup } from './catalogo';
import { ehTeclaInfo, itensDaRota, modoDoCadastro, mostrarBotaoInfo, normalizarChave, temValor } from './logica';
import type { IEntradaLookup } from './tipos';
import { persistirCadastro } from '../../crud/persistirCadastro';
import { TipoDocumentoCadastroConfig } from '../../../pages/AcessoGlobal/FTipoDocumento/TipoDocumentoCadastroConfig';
import type { ModuloMenuDto } from '../../../types/menu';

// Componente Lookup — docs/spec_componente_lookup.md v1.0 §5 (Regra 20).

const menu = (rotas: string[]): ModuloMenuDto[] => [
  {
    idModulo: 1, nome: 'ACESSO GLOBAL', prefixoRota: '/acesso-global', iconeMui: null, corHex: null, ordem: 1,
    menus: [{ idMenu: 1, descricao: 'Cadastros', ordem: 1, subMenus: [],
      rotinas: rotas.map((r, i) => ({ idRotina: i + 1, nome: r, objeto: null, rotaWeb: null, ordem: i, rotaCompleta: r })) }],
  },
];

describe('botão Info (SetButtonInfo)', () => {
  const tipoDoc = CATALOGO_LOOKUP.tipoDocumento as IEntradaLookup;

  it('aparece com cadastro no catálogo e a rota do cadastro no menu do usuário', () => {
    expect(mostrarBotaoInfo(tipoDoc, menu(['/acesso-global/tipodocumento']))).toBe(true);
  });

  it('não aparece sem acesso à rotina, sem menu carregado ou sem cadastro', () => {
    expect(mostrarBotaoInfo(tipoDoc, menu(['/acesso-global/entidade']))).toBe(false);
    expect(mostrarBotaoInfo(tipoDoc, undefined)).toBe(false);
    expect(mostrarBotaoInfo(CATALOGO_LOOKUP.operacao as IEntradaLookup, menu(['/acesso-global/tipodocumento']))).toBe(false);
  });

  it('LK-D1: com valor abre em Alterar, sem valor em Novo; campo só para ver abre o registro só para ver', () => {
    expect(modoDoCadastro(9, false)).toBe('edit');
    expect(modoDoCadastro(null, false)).toBe('insert');
    expect(modoDoCadastro(0, false)).toBe('insert');
    expect(modoDoCadastro(9, true)).toBe('view');
    expect(modoDoCadastro(null, true)).toBe('none');
  });

  it('F5 = Informação', () => {
    expect(ehTeclaInfo('F5')).toBe(true);
    expect(ehTeclaInfo('Enter')).toBe(false);
  });
});

describe('catálogo (Regra 18 / Regra 20)', () => {
  it('todo tipo tem cadastro ou pendência registrada', () => {
    for (const [tipo, e] of Object.entries(CATALOGO_LOOKUP) as [string, IEntradaLookup][]) {
      expect(Boolean(e.cadastro) || Boolean(e.pendencia), tipo).toBe(true);
    }
  });

  it('todo tipo usado nas telas existe no catálogo, e nenhuma tela usa o LookupField antigo', () => {
    // Fonte de todas as telas (Vite: import.meta.glob com ?raw)
    const fontes = import.meta.glob('../../../pages/**/*.tsx', { query: '?raw', import: 'default', eager: true }) as Record<string, string>;
    expect(Object.keys(fontes).length).toBeGreaterThan(10);
    const tipos = new Set(Object.keys(CATALOGO_LOOKUP));
    let usados = 0;
    for (const [a, s] of Object.entries(fontes)) {
      expect(s.includes('<LookupField'), a).toBe(false);
      for (const m of s.matchAll(/<Lookup\s+tipo=(?:"([^"]+)"|\{[^}]*?'([^']+)'[^}]*?'([^']+)'\})/g)) {
        for (const t of [m[1], m[2], m[3]].filter(Boolean)) {
          usados++;
          expect(tipos.has(t), `${a}: ${t}`).toBe(true);
        }
      }
    }
    expect(usados).toBeGreaterThan(30);
  });

  it('cadastros carregam a configuração e o formulário certos', async () => {
    const c = await (CATALOGO_LOOKUP.tipoDocumento as IEntradaLookup).cadastro!.carregar();
    expect(c.config.getTitulo()).toBe('Tipo de documento');
    expect(c.Form).toBeTypeOf('function');
  });
});

describe('buscas', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('lista inteira filtrada no cliente por código ou descrição', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => ({ ok: true, json: async () => [
      { idFormaCobranca: 1, descricao: 'Boleto' }, { idFormaCobranca: 2, descricao: 'Carteira' }] })));
    const busca = buscaEmLista('/x', 'idFormaCobranca', 'descricao');
    expect((await busca('bol')).map((i) => i.id)).toEqual([1]);
    expect((await busca('2')).map((i) => i.id)).toEqual([2]);
    expect(await busca('')).toHaveLength(2);
  });
});

describe('gravação do cadastro (diálogo e tela usam a mesma)', () => {
  afterEach(() => vi.unstubAllGlobals());
  const config = new TipoDocumentoCadastroConfig();
  const registro = { ...config.getDefaultValues(), descricao: 'Boleto', siglaDocumento: 'BOL' };

  it('Novo: POST e devolve o id gravado pela API (volta selecionado no campo)', async () => {
    const f = vi.fn(async () => ({ ok: true, status: 201, json: async () => ({ idTipoDocumento: 27, descricao: 'Boleto' }) }));
    vi.stubGlobal('fetch', f);
    const r = await persistirCadastro(config, 'insert', registro);
    expect(r).toMatchObject({ ok: true, id: 27 });
    expect((f.mock.calls[0] as any[])[1].method).toBe('POST');
  });

  it('Alterar: PUT no id do registro', async () => {
    const f = vi.fn(async () => ({ ok: true, status: 200, json: async () => ({ idTipoDocumento: 9 }) }));
    vi.stubGlobal('fetch', f);
    const r = await persistirCadastro(config, 'edit', { ...registro, idTipoDocumento: 9 });
    expect(r).toMatchObject({ ok: true, id: 9 });
    expect((f.mock.calls[0] as any[])[0]).toMatch(/\/9$/);
    expect((f.mock.calls[0] as any[])[1].method).toBe('PUT');
  });

  it('erro da API volta como mensagem, sem id (o diálogo fica aberto)', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => ({ ok: false, status: 400, clone: () => ({ json: async () => ({}) }),
      json: async () => ({ message: 'O campo Sigla é obrigatório' }) })));
    const r = await persistirCadastro(config, 'insert', registro);
    expect(r).toEqual({ ok: false, mensagem: 'O campo Sigla é obrigatório' });
  });
});

describe('chave texto (RV-49, PX-20b)', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('valor: número maior que zero ou texto não vazio', () => {
    expect(temValor(3)).toBe(true);
    expect(temValor(0)).toBe(false);
    expect(temValor('SP')).toBe(true);
    expect(temValor('  ')).toBe(false);
    expect(temValor(null)).toBe(false);
  });

  it('botão Info com chave texto: com valor abre o registro, sem valor abre Novo', () => {
    expect(modoDoCadastro('SP', false)).toBe('edit');
    expect(modoDoCadastro('', false)).toBe('insert');
    expect(modoDoCadastro('SP', true)).toBe('view');
    expect(modoDoCadastro('', true)).toBe('none');
  });

  it('id gravado pelo cadastro: dígitos viram número, o resto fica texto', () => {
    expect(normalizarChave(27)).toBe(27);
    expect(normalizarChave('27')).toBe(27);
    expect(normalizarChave('SP')).toBe('SP');
  });

  it('rota /lookup: id numérico (Cidade) ou texto (Estado)', async () => {
    const f = vi.fn(async () => ({ ok: true, json: async () => [{ id: '12', descricao: 'Campinas - SP' }] }));
    vi.stubGlobal('fetch', f);
    expect(await buscaLookup('/api/Cidade')('camp')).toEqual([{ id: 12, descricao: 'Campinas - SP' }]);
    expect((f.mock.calls[0] as any[])[0]).toContain('/api/Cidade/lookup?texto=camp');
    vi.stubGlobal('fetch', vi.fn(async () => ({ ok: true, json: async () => [{ id: 'SP', descricao: 'São Paulo' }] })));
    expect(await buscaLookup('/api/Estado', false)('SP')).toEqual([{ id: 'SP', descricao: 'São Paulo' }]);
  });

  it('estado, cidade e bairro têm cadastro (botão Info) no catálogo', () => {
    expect(CATALOGO_LOOKUP.estado.cadastro.rota).toBe('/acesso-global/estado');
    expect(CATALOGO_LOOKUP.cidade.cadastro.rota).toBe('/acesso-global/cidade');
    expect(CATALOGO_LOOKUP.bairro.cadastro.rota).toBe('/acesso-global/bairro');
    expect(CATALOGO_LOOKUP.tipoContato.cadastro.rota).toBe('/acesso-global/itipocontato'); // PX-21
    expect(CATALOGO_LOOKUP.cnae.cadastro.rota).toBe('/acesso-global/cnae'); // PX-22
    expect(CATALOGO_LOOKUP.tipoEspecificoEntidade.cadastro.rota).toBe('/acesso-global/tipoespecificoentidade'); // PX-23
    expect(CATALOGO_LOOKUP.naturezaJuridica.cadastro.rota).toBe('/acesso-global/naturezajuridica'); // PX-24
    expect(CATALOGO_LOOKUP.grauInstrucao.cadastro.rota).toBe('/acesso-global/igrauinstrucao'); // PX-25
  });
});

describe('rota própria da tela (endpoint)', () => {
  it('id em texto do Acesso Global vira número: a descrição do valor gravado é achada (Bairro do endereço)', () => {
    const itens = itensDaRota([{ id: '46038', descricao: 'Jardim Veneza - Sinop/MT' }]);
    expect(itens).toEqual([{ id: 46038, descricao: 'Jardim Veneza - Sinop/MT' }]);
    expect(itens.find((i) => i.id === 46038)?.descricao).toBe('Jardim Veneza - Sinop/MT');
  });

  it('id numérico continua número, chave texto (UF) continua texto, e os campos extras são mantidos', () => {
    expect(itensDaRota([{ id: 7, descricao: 'X', ativo: true }])).toEqual([{ id: 7, descricao: 'X', ativo: true }]);
    expect(itensDaRota([{ id: 'SP', descricao: 'São Paulo' }])[0].id).toBe('SP');
  });

  it('resposta que não é lista vira lista vazia', () => {
    expect(itensDaRota(null)).toEqual([]);
    expect(itensDaRota({ erro: 1 })).toEqual([]);
  });
});
