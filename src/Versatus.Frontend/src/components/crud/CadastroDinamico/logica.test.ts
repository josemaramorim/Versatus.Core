import { describe, it, expect } from 'vitest';
import { alterarCampo, chaveEhCampo, doBackend, editavel, MSG, paraBackend, validarRegistro, valoresIniciais } from './logica';
import { CadastroDinamicoConfig } from './CadastroDinamicoConfig';
import type { IDescricaoCadastroDinamico } from './tipos';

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
    const r = alterarCampo(D, valoresIniciais(D), 'sigla', 'sp', 'insert');
    expect(r.sigla).toBe('SP');
    const comRegra = { ...D, aoAlterar: (c: string, v: any, reg: any) => (c === 'sigla' ? { ...reg, descricao: `UF ${v}` } : reg) };
    expect(alterarCampo(comRegra, valoresIniciais(D), 'sigla', 'rj', 'insert').descricao).toBe('UF RJ');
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
