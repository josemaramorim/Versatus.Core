import { describe, it, expect } from 'vitest';
import { paraBackend, validarRegistro, valoresIniciais } from '../../../components/crud/CadastroDinamico';
import { DESCRICAO_TIPO_LOGRADOURO as D } from './descricao';

// Tipo de logradouro — docs/spec_cadastro_dinamico.md §4.

describe('Tipo de logradouro', () => {
  it('VAL-TL-01 — descrição obrigatória (texto do servidor)', () => {
    expect(validarRegistro(D, valoresIniciais(D), 'insert')).toEqual(['O campo Descrição é obrigatório']);
    expect(validarRegistro(D, { ...valoresIniciais(D), descricao: 'RUA', abreviacao: 'R' }, 'insert')).toEqual([]);
  });

  it('VAL-CD-01 — tamanhos do banco (GLOTIPOLOGRADOURO): descrição 30, abreviação 5', () => {
    expect(validarRegistro(D, { ...valoresIniciais(D), descricao: 'a'.repeat(31), abreviacao: 'ABCDEF' }, 'edit')).toEqual([
      'O campo Descrição deve ter no máximo 30 caracteres.',
      'O campo Abreviação deve ter no máximo 5 caracteres.',
    ]);
  });

  it('DTO igual ao SalvarTipoLogradouroDto', () => {
    expect(paraBackend(D, { ...valoresIniciais(D), descricao: 'RUA' })).toEqual({ descricao: 'RUA', abreviacao: null, ativo: true });
  });
});
