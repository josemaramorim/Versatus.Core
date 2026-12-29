import { describe, it, expect } from 'vitest';
import { alterarCampo, CadastroDinamicoConfig, doBackend, paraBackend, validarRegistro, valoresIniciais } from '../../../components/crud/CadastroDinamico';
import { DESCRICAO_GRAU_INSTRUCAO as D } from './descricao';

// Grau de instrução — docs/spec_cadastro_natureza_grau.md §5.

const alterar = (...a: Parameters<typeof alterarCampo>) => alterarCampo(...a) as Record<string, any>;

describe('Grau de instrução', () => {
  it('VAL-GI-01 / VAL-CD-01 — descrição obrigatória, no máximo 50', () => {
    expect(validarRegistro(D, valoresIniciais(D), 'insert')).toEqual(['O campo Descrição é obrigatório']);
    expect(validarRegistro(D, { ...valoresIniciais(D), descricao: 'a'.repeat(51) }, 'insert')).toEqual([
      'O campo Descrição deve ter no máximo 50 caracteres.',
    ]);
  });

  it('E8 — código: começa em 0, aceita só dígitos e vai como número', () => {
    const novo = valoresIniciais(D);
    expect(novo.codigoGrauInstrucao).toBe(0);
    expect(novo.ativo).toBe(true);
    expect(alterar(D, novo, 'codigoGrauInstrucao', '1a2', 'insert').codigoGrauInstrucao).toBe('12');
    expect(paraBackend(D, { ...novo, descricao: 'Médio', codigoGrauInstrucao: '12' })).toEqual({ descricao: 'Médio', codigoGrauInstrucao: 12, ativo: true });
    expect(paraBackend(D, { ...novo, descricao: 'Médio', codigoGrauInstrucao: '' }).codigoGrauInstrucao).toBe(0);
    expect(doBackend(D, { idGrauInstrucao: 1, descricao: 'Médio', codigoGrauInstrucao: 7, ativo: false }).codigoGrauInstrucao).toBe(7);
  });

  it('lista na ordem do FormGrade', () => {
    expect(new CadastroDinamicoConfig(D).getColunas().map((c) => c.header)).toEqual(['Id', 'Descrição', 'Cód. grau inst.', 'Ativo']);
  });
});
