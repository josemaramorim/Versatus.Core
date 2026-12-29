import { describe, it, expect } from 'vitest';
import { CadastroDinamicoConfig, paraBackend, validarRegistro, valoresIniciais } from '../../../components/crud/CadastroDinamico';
import { DESCRICAO_TIPO_CONTATO as D } from './descricao';

// Tipo de contato — docs/spec_cadastro_tipo_contato.md §5.

describe('Tipo de contato', () => {
  it('VAL-TC-01 — descrição obrigatória (texto do servidor)', () => {
    expect(validarRegistro(D, valoresIniciais(D), 'insert')).toEqual(['O campo Descrição é obrigatório']);
    expect(validarRegistro(D, { ...valoresIniciais(D), descricao: 'Comercial' }, 'insert')).toEqual([]);
  });

  it('VAL-CD-01 — descrição com no máximo 30 caracteres (GLOTIPOCONTATO)', () => {
    expect(validarRegistro(D, { ...valoresIniciais(D), descricao: 'a'.repeat(31) }, 'edit')).toEqual([
      'O campo Descrição deve ter no máximo 30 caracteres.',
    ]);
  });

  it('DTO igual ao SalvarTipoContatoDto; novo registro ativo', () => {
    expect(paraBackend(D, { ...valoresIniciais(D), descricao: 'Comercial' })).toEqual({ descricao: 'Comercial', ativo: true });
  });

  it('lista: Id, Descrição e Ativo', () => {
    expect(new CadastroDinamicoConfig(D).getColunas().map((c) => c.header)).toEqual(['Id', 'Descrição', 'Ativo']);
  });
});
