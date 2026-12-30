import { describe, it, expect } from 'vitest';
import { alterarCampo, bloqueado, rotulosDaLista, chaveEhCampo, comOpcoesDoBanco, doBackend, editavel, listasDoBanco, modoEfetivo, MSG, paraBackend, rotuloOpcao, soDigitos, validarRegistro, valoresIniciais, visivelNo } from './logica';
import { CadastroDinamicoConfig } from './CadastroDinamicoConfig';
import type { IDescricaoCadastroDinamico } from './tipos';

/** Regras síncronas: o resultado já é o registro. */
const alterar = (...a: Parameters<typeof alterarCampo>) => alterarCampo(...a) as Record<string, any>;

// Cadastro em grade — docs/spec_cadastro_dinamico.md §2 (regras genéricas, sem renderização).

const D: IDescricaoCadastroDinamico = {
  titulo: 'Teste',
  api: '/api/Teste',
  campoId: 'idTeste',
  campoPrincipal: { campo: 'descricao', titulo: 'Descrição', tipo: 'texto', tamanho: 10, obrigatorio: true },
  campos: [
    { campo: 'sigla', titulo: 'Sigla', tipo: 'texto', tamanho: 2, somenteInclusao: true, maiusculas: true },
    { campo: 'marcado', titulo: 'Marcado', tipo: 'booleano' },
  ],
  temAtivo: true,
};

describe('cadastro em grade — lógica', () => {
  it('novo registro: textos vazios, booleanos desmarcados, Ativo marcado, sem id', () => {
    expect(valoresIniciais(D)).toEqual({ idTeste: null, descricao: '', sigla: '', marcado: false, ativo: true });
  });

  it('somenteInclusao: editável só na inclusão; ver/excluir: nada editável', () => {
    const sigla = D.campos[0];
    expect(editavel(sigla, 'insert')).toBe(true);
    expect(editavel(sigla, 'edit')).toBe(false);
    expect(editavel(D.campoPrincipal, 'edit')).toBe(true);
    expect(editavel(D.campoPrincipal, 'view')).toBe(false);
    expect(editavel(D.campoPrincipal, 'delete')).toBe(false);
  });

  it('maiúsculas ao digitar; aoAlterar recebe o valor já convertido', () => {
    const r = alterar(D, valoresIniciais(D), 'sigla', 'sp', 'insert');
    expect(r.sigla).toBe('SP');
    const comRegra = { ...D, aoAlterar: (c: string, v: any, reg: any) => (c === 'sigla' ? { ...reg, descricao: `UF ${v}` } : reg) };
    expect(alterar(comRegra, valoresIniciais(D), 'sigla', 'rj', 'insert').descricao).toBe('UF RJ');
  });

  it('obrigatório e tamanho, com o texto do servidor (CadastroRegras.cs)', () => {
    expect(validarRegistro(D, { ...valoresIniciais(D), descricao: '  ' }, 'insert')).toEqual(['O campo Descrição é obrigatório']);
    expect(validarRegistro(D, { ...valoresIniciais(D), descricao: 'a'.repeat(11) }, 'insert')).toEqual([MSG.tamanho('Descrição', 10)]);
    expect(MSG.tamanho('Descrição', 10)).toBe('O campo Descrição deve ter no máximo 10 caracteres.');
    expect(validarRegistro(D, { ...valoresIniciais(D), descricao: 'ok' }, 'insert')).toEqual([]);
  });

  it('campo não editável no modo não é conferido; regras próprias vêm depois das genéricas', () => {
    const r = { ...valoresIniciais(D), descricao: '', sigla: 'XYZ' };
    expect(validarRegistro(D, r, 'edit')).toEqual(['O campo Descrição é obrigatório']);
    const comValidar = { ...D, validar: () => ['regra própria'] };
    expect(validarRegistro(comValidar, r, 'insert')).toEqual(['O campo Descrição é obrigatório', MSG.tamanho('Sigla', 2), 'regra própria']);
  });

  it('DTO: só os campos da descrição e o Ativo; texto vazio de campo opcional vai como null', () => {
    expect(paraBackend(D, { idTeste: 5, descricao: 'Abc', sigla: '', marcado: 1, ativo: false, extra: 'x' })).toEqual({
      descricao: 'Abc',
      sigla: null,
      marcado: true,
      ativo: false,
    });
  });

  it('registro da API: nulos viram texto vazio; Ativo ausente fica marcado', () => {
    expect(doBackend(D, { idTeste: 7, descricao: 'X', sigla: null, marcado: true })).toEqual({
      idTeste: 7,
      descricao: 'X',
      sigla: '',
      marcado: true,
      ativo: true,
    });
    expect(doBackend(D, null)).toEqual(valoresIniciais(D));
  });

  it('chave que é um dos campos (UF do Estado): sem coluna Id', () => {
    expect(chaveEhCampo(D)).toBe(false);
    const comChave = { ...D, campoId: 'sigla' };
    expect(chaveEhCampo(comChave)).toBe(true);
    expect(new CadastroDinamicoConfig(comChave).getColunas().map((c) => c.header)).toEqual(['Descrição', 'Sigla', 'Marcado', 'Ativo']);
  });
});

describe('cadastro em grade — configuração da lista', () => {
  const config = new CadastroDinamicoConfig(D);

  it('lista: Id, campo principal, os outros campos na ordem e Ativo', () => {
    expect(config.getColunas().map((c) => c.header)).toEqual(['Id', 'Descrição', 'Sigla', 'Marcado', 'Ativo']);
  });

  it('filtros: texto (campo principal) e Ativo; parâmetros da API', () => {
    expect(config.getFiltros().map((f) => f.label)).toEqual(['Descrição', 'Ativo']);
    expect(config.getExtraListParams({ texto: ' bra ', ativo: 'true' })).toEqual({ search: 'bra', ativo: 'true' });
    expect(config.getExtraListParams({ texto: '', ativo: '' })).toEqual({});
  });

  it('sem Ativo na classe: sem coluna, filtro e parâmetro de Ativo', () => {
    const semAtivo = new CadastroDinamicoConfig({ ...D, temAtivo: false });
    expect(semAtivo.getColunas().map((c) => c.header)).not.toContain('Ativo');
    expect(semAtivo.getFiltros()).toHaveLength(1);
    expect(semAtivo.getExtraListParams({ ativo: 'true' })).toEqual({});
  });

  it('id do registro pela chave da descrição; título e rota da API', () => {
    expect(config.getRecordId({ idTeste: 3 })).toBe(3);
    expect(config.getRecordId({ idTeste: null })).toBeUndefined();
    expect(config.getTitulo()).toBe('Teste');
    expect(config.getApiEndpoint()).toContain('/api/Teste');
  });
});

// Extensões genéricas — docs/spec_cadastro_cidade_bairro.md §2 (E1..E4).
const F: IDescricaoCadastroDinamico = {
  titulo: 'Com FK',
  api: '/api/ComFk',
  campoId: 'idX',
  campoPrincipal: { campo: 'descricao', titulo: 'Descrição', tipo: 'texto', tamanho: 10, obrigatorio: true },
  campos: [
    { campo: 'idPais', titulo: 'País', tipo: 'fk', lookup: 'pais', obrigatorio: true, colunaLista: 'descricaoPais' },
    { campo: 'uf', titulo: 'UF', tipo: 'texto', tamanho: 2, somenteLeitura: true },
  ],
  temAtivo: true,
  campoPermiteAlterar: 'permiteAlterar',
  mensagemBloqueio: 'Travado.',
};

describe('cadastro em grade — extensões E1..E4', () => {
  it('E1 — FK: começa nula, obrigatória vazia recusa, vai ao servidor com a chave', () => {
    const novo = valoresIniciais(F);
    expect(novo.idPais).toBeNull();
    expect(validarRegistro(F, { ...novo, descricao: 'A' }, 'insert')).toEqual([MSG.obrigatorio('País')]);
    expect(validarRegistro(F, { ...novo, descricao: 'A', idPais: 1 }, 'insert')).toEqual([]);
    expect(paraBackend(F, { ...novo, descricao: 'A', idPais: 1 }).idPais).toBe(1);
    expect(paraBackend(F, { ...novo, descricao: 'A', idPais: '' }).idPais).toBeNull();
  });

  it('E1 — a lista mostra a descrição da FK', () => {
    const colunas = new CadastroDinamicoConfig(F).getColunas().map((c) => c.field);
    expect(colunas).toContain('descricaoPais');
    expect(colunas).not.toContain('idPais');
    expect(doBackend(F, { idX: 1, descricao: 'A', idPais: 1, descricaoPais: 'Brasil' }).descricaoPais).toBe('Brasil');
  });

  it('E2 — campo só de leitura: nunca editável, não vai ao servidor, vem do servidor', () => {
    const uf = F.campos[1];
    expect(editavel(uf, 'insert')).toBe(false);
    expect(editavel(uf, 'edit')).toBe(false);
    expect('uf' in paraBackend(F, { ...valoresIniciais(F), uf: 'SP' })).toBe(false);
    expect(doBackend(F, { idX: 1, uf: 'SP' }).uf).toBe('SP');
  });

  it('E3 — regra própria assíncrona: alterarCampo devolve a Promise com o registro', async () => {
    const A = { ...F, aoAlterar: async (c: string, v: any, r: any) => (c === 'idPais' ? { ...r, uf: v === 1 ? '' : 'EX' } : r) };
    const r = alterarCampo(A, valoresIniciais(A), 'idPais', 2, 'insert');
    expect(r).toBeInstanceOf(Promise);
    expect(await r).toMatchObject({ idPais: 2, uf: 'EX' });
  });

  it('E4 — registro travado: só ver, gravar recusa com a mensagem, excluir recusa', () => {
    const travado = doBackend(F, { idX: 5, descricao: 'A', idPais: 1, permiteAlterar: false });
    const livre = doBackend(F, { idX: 6, descricao: 'A', idPais: 1, permiteAlterar: true });
    expect(bloqueado(F, travado)).toBe(true);
    expect(bloqueado(F, livre)).toBe(false);
    expect(bloqueado(F, { ...valoresIniciais(F), permiteAlterar: false })).toBe(false); // sem id: inclusão
    expect(modoEfetivo(F, travado, 'edit')).toBe('view');
    expect(modoEfetivo(F, livre, 'edit')).toBe('edit');
    expect(validarRegistro(F, travado, 'edit')).toEqual(['Travado.']);
    const config = new CadastroDinamicoConfig(F);
    expect(config.getBloqueioExclusao(travado)).toBe('Travado.');
    expect(config.getBloqueioExclusao(livre)).toBeNull();
    expect('permiteAlterar' in paraBackend(F, travado)).toBe(false);
  });

  it('E4 — sem campoPermiteAlterar nada fica travado', () => {
    expect(bloqueado(D, { idTeste: 1, permiteAlterar: false })).toBe(false);
    expect(new CadastroDinamicoConfig(D).getBloqueioExclusao({ idTeste: 1 })).toBeNull();
  });
});

describe('cadastro em grade — extensões E5 e E6', () => {
  const E: IDescricaoCadastroDinamico = {
    titulo: 'Teste',
    api: '/api/Teste',
    campoId: 'idTeste',
    campoPrincipal: { campo: 'descricao', titulo: 'Descrição', tipo: 'texto', obrigatorio: true },
    campos: [
      { campo: 'tipo', titulo: 'Tipo', tipo: 'enumerado', obrigatorio: true, opcoes: [{ valor: 2, rotulo: 'Física' }, { valor: 3, rotulo: 'Jurídica' }] },
      { campo: 'extra', titulo: 'Extra', tipo: 'texto', obrigatorio: true, visivel: (r) => r.tipo === 2 },
    ],
    temAtivo: false,
  };

  it('E5 — enumerado: começa nulo, só aceita uma das opções, vai ao servidor com o valor', () => {
    expect(valoresIniciais(E).tipo).toBeNull();
    expect(validarRegistro(E, { ...valoresIniciais(E), descricao: 'A' }, 'insert')).toEqual([MSG.obrigatorio('Tipo')]);
    expect(validarRegistro(E, { ...valoresIniciais(E), descricao: 'A', tipo: 9 }, 'insert')).toEqual([MSG.obrigatorio('Tipo')]);
    expect(validarRegistro(E, { ...valoresIniciais(E), descricao: 'A', tipo: 3 }, 'insert')).toEqual([]);
    expect(paraBackend(E, { ...valoresIniciais(E), descricao: 'A', tipo: 3 }).tipo).toBe(3);
    expect(paraBackend(E, { ...valoresIniciais(E), descricao: 'A', tipo: '' }).tipo).toBeNull();
    expect(doBackend(E, { idTeste: 1, descricao: 'A', tipo: 2 }).tipo).toBe(2);
    expect(rotuloOpcao(E.campos[0], 3)).toBe('Jurídica');
    expect(rotuloOpcao(E.campos[0], 7)).toBe('');
  });

  it('E6 — campo escondido não aparece nem é conferido', () => {
    expect(visivelNo(E.campos[1], { tipo: 3 })).toBe(false);
    expect(visivelNo(E.campos[0], {})).toBe(true);
    expect(validarRegistro(E, { ...valoresIniciais(E), descricao: 'A', tipo: 3 }, 'insert')).toEqual([]);
    expect(validarRegistro(E, { ...valoresIniciais(E), descricao: 'A', tipo: 2 }, 'insert')).toEqual([MSG.obrigatorio('Extra')]);
  });
});

describe('E7 — opções do enumerado vindas do banco', () => {
  const B: IDescricaoCadastroDinamico = {
    titulo: 'Banco', api: '/api/B', campoId: 'id', temAtivo: false,
    campoPrincipal: { campo: 'descricao', titulo: 'Descrição', tipo: 'texto' },
    campos: [
      { campo: 'a', titulo: 'A', tipo: 'enumerado', opcoesDoBanco: 10, obrigatorio: true },
      { campo: 'b', titulo: 'B', tipo: 'enumerado', opcoesDoBanco: 10 },
      { campo: 'c', titulo: 'C', tipo: 'enumerado', opcoesDoBanco: 20 },
    ],
  };

  it('lista cada idPai uma vez e preenche as opções com value/label', () => {
    expect(listasDoBanco(B)).toEqual([10, 20]);
    const d = comOpcoesDoBanco(B, { 10: [{ value: 11, label: 'Onze' }] });
    expect(d.campos[0].opcoes).toEqual([{ valor: 11, rotulo: 'Onze' }]);
    expect(d.campos[2].opcoes).toEqual([]); // lista que não veio: nenhuma opção, e nenhum código vale
    expect(rotuloOpcao(d.campos[0], 11)).toBe('Onze');
    expect(validarRegistro(d, { ...valoresIniciais(d), a: 12 }, 'insert')).toEqual([MSG.obrigatorio('A')]);
    expect(B.campos[0].opcoes).toBeUndefined(); // a descrição original não muda
  });
});

describe('E8 — campo inteiro', () => {
  const I: IDescricaoCadastroDinamico = {
    titulo: 'Inteiro', api: '/api/I', campoId: 'id', temAtivo: false,
    campoPrincipal: { campo: 'descricao', titulo: 'Descrição', tipo: 'texto' },
    campos: [{ campo: 'n', titulo: 'N', tipo: 'inteiro', obrigatorio: true }],
  };

  it('só dígitos; vazio é obrigatório na tela e vai como 0', () => {
    expect(soDigitos(' 4-2x ')).toBe('42');
    expect(valoresIniciais(I).n).toBe(0);
    expect(alterar(I, valoresIniciais(I), 'n', '7b', 'insert').n).toBe('7');
    expect(validarRegistro(I, { ...valoresIniciais(I), n: '' }, 'insert')).toEqual([MSG.obrigatorio('N')]);
    expect(validarRegistro(I, valoresIniciais(I), 'insert')).toEqual([]);
    expect(paraBackend(I, { ...valoresIniciais(I), n: '' }).n).toBe(0);
    expect(paraBackend(I, { ...valoresIniciais(I), n: '15' }).n).toBe(15);
  });
});

describe('E9 — lista de enumerados (tabela filha)', () => {
  const L: IDescricaoCadastroDinamico = {
    titulo: 'Lista', api: '/api/L', campoId: 'id', temAtivo: true,
    campoPrincipal: { campo: 'descricao', titulo: 'Descrição', tipo: 'texto', obrigatorio: true },
    campos: [{ campo: 'tipos', titulo: 'Tipos', tipo: 'listaEnumerado', opcoesDoBanco: 121 }],
  };
  const d = comOpcoesDoBanco(L, { 121: [{ value: 122, label: 'Dinheiro' }, { value: 124, label: 'Cheque cliente' }, { value: 1962, label: 'Pix estático' }] });

  it('começa vazia e vai ao servidor só com opções, sem repetir, na ordem das opções', () => {
    expect(valoresIniciais(d).tipos).toEqual([]);
    expect(paraBackend(d, { ...valoresIniciais(d), descricao: 'A', tipos: [1962, 122, 122, 999] }).tipos).toEqual([122, 1962]);
    expect(paraBackend(d, { ...valoresIniciais(d), descricao: 'A' }).tipos).toEqual([]);
  });

  it('volta do servidor como lista e a grade mostra os rótulos', () => {
    expect(doBackend(d, { id: 1, descricao: 'A', ativo: true, tipos: [124, 122] }).tipos).toEqual([124, 122]);
    expect(doBackend(d, { id: 1, descricao: 'A', ativo: true }).tipos).toEqual([]);
    expect(rotulosDaLista(d.campos[0], [124, 122])).toBe('Dinheiro, Cheque cliente');
    expect(listasDoBanco(L)).toEqual([121]);
  });

  it('obrigatória vazia recusa; opcional vazia aceita', () => {
    expect(validarRegistro(d, { ...valoresIniciais(d), descricao: 'A' }, 'insert')).toEqual([]);
    const o = { ...d, campos: [{ ...d.campos[0], obrigatorio: true }] };
    expect(validarRegistro(o, { ...valoresIniciais(o), descricao: 'A', tipos: [999] }, 'insert')).toEqual([MSG.obrigatorio('Tipos')]);
    expect(validarRegistro(o, { ...valoresIniciais(o), descricao: 'A', tipos: [122] }, 'insert')).toEqual([]);
  });
});
