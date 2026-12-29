import { describe, it, expect } from 'vitest';
import { CadastroDinamicoConfig, paraBackend, validarRegistro, valoresIniciais } from '../../../components/crud/CadastroDinamico';
import { DESCRICAO_CNAE as D } from './descricao';

// CNAE — docs/spec_cadastro_cnae.md §5. VAL-CN-03/04 (7 dígitos, só números) são do servidor e têm teste lá.

describe('CNAE', () => {
  it('VAL-CN-01/02 — descrição e classificação obrigatórias (texto do servidor)', () => {
    expect(validarRegistro(D, valoresIniciais(D), 'insert')).toEqual(['O campo Descrição é obrigatório', 'O campo Classificação é obrigatório']);
    expect(validarRegistro(D, { ...valoresIniciais(D), descricao: 'Cultivo de arroz', classificacao: '0111301' }, 'insert')).toEqual([]);
  });

  it('VAL-CD-01 — tamanhos do banco (GLOCNAE): descrição 200, classificação 9', () => {
    expect(validarRegistro(D, { ...valoresIniciais(D), descricao: 'a'.repeat(201), classificacao: '0123456789' }, 'edit')).toEqual([
      'O campo Descrição deve ter no máximo 200 caracteres.',
      'O campo Classificação deve ter no máximo 9 caracteres.',
    ]);
  });

  it('OP-CN-02 — novo registro ativo; DTO igual ao SalvarCnaeDto (sem a classificação anterior, OP-CN-03)', () => {
    expect(valoresIniciais(D).ativo).toBe(true);
    expect(paraBackend(D, { ...valoresIniciais(D), descricao: 'Cultivo de arroz', classificacao: '0111301', classificacaoAnterior: '0111201' }))
      .toEqual({ descricao: 'Cultivo de arroz', classificacao: '0111301', ativo: true });
  });

  it('lista na ordem da vwlCnae: Id, Descrição, Classificação e Ativo', () => {
    expect(new CadastroDinamicoConfig(D).getColunas().map((c) => c.header)).toEqual(['Id', 'Descrição', 'Classificação', 'Ativo']);
  });
});
