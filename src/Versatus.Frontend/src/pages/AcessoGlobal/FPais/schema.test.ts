import { describe, it, expect } from 'vitest';
import { paraBackend, validarRegistro, valoresIniciais } from '../../../components/crud/CadastroDinamico';
import { DESCRICAO_PAIS } from './descricao';

// País — docs/spec_cadastro_dinamico.md §4. VAL-PA-02..04 (BACEN) são do servidor (PaisService) e têm teste lá.

const novo = (p: Record<string, any> = {}) => ({ ...valoresIniciais(DESCRICAO_PAIS), descricao: 'BRASIL', codigoBACEN: '1058', ...p });

describe('País', () => {
  it('VAL-PA-01 — descrição obrigatória (texto do servidor)', () => {
    expect(validarRegistro(DESCRICAO_PAIS, novo({ descricao: '' }), 'insert')).toEqual(['O campo Descrição é obrigatório']);
    expect(validarRegistro(DESCRICAO_PAIS, novo(), 'insert')).toEqual([]);
  });

  it('VAL-CD-01 — tamanhos do banco (GLOPAIS): descrição 50, abreviação 3, BACEN 4', () => {
    expect(validarRegistro(DESCRICAO_PAIS, novo({ descricao: 'a'.repeat(51), abreviacao: 'ABCD', codigoBACEN: '10580' }), 'insert')).toEqual([
      'O campo Descrição deve ter no máximo 50 caracteres.',
      'O campo Abreviação deve ter no máximo 3 caracteres.',
      'O campo Cód. Bacen deve ter no máximo 4 caracteres.',
    ]);
  });

  it('títulos e ordem do FormGrade de Pais.cs', () => {
    expect([DESCRICAO_PAIS.campoPrincipal, ...DESCRICAO_PAIS.campos].map((c) => c.titulo)).toEqual(['Descrição', 'Abreviação', 'Cód. Bacen']);
  });

  it('DTO igual ao SalvarPaisDto', () => {
    expect(Object.keys(paraBackend(DESCRICAO_PAIS, novo())).sort()).toEqual(['abreviacao', 'ativo', 'codigoBACEN', 'descricao']);
  });
});
