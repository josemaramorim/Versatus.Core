import { describe, it, expect } from 'vitest';
import { CadastroDinamicoConfig, editavel, paraBackend, validarRegistro, valoresIniciais } from '../../../components/crud/CadastroDinamico';
import { CATALOGO_LOOKUP } from '../../../components/common/Lookup/catalogo';
import { DESCRICAO_CATEGORIA as D } from './descricao';

// Categoria — docs/spec_cadastro_categoria.md v1.0.

describe('Categoria', () => {
  it('VAL-CT-01 — descrição obrigatória, com no máximo 20 caracteres (GLOCATEGORIA)', () => {
    expect(validarRegistro(D, valoresIniciais(D), 'insert')).toEqual(['O campo Descrição é obrigatório']);
    expect(validarRegistro(D, { ...valoresIniciais(D), descricao: 'a'.repeat(21) }, 'insert')).toEqual([
      'O campo Descrição deve ter no máximo 20 caracteres.',
    ]);
  });

  it('CT-D2 — o Tipo só é editado na inclusão, como no FCategoria', () => {
    const tipo = D.campos.find((c) => c.campo === 'idSinteticoAnalitico')!;
    expect(tipo).toMatchObject({ tipo: 'enumerado', opcoesDoBanco: 32 });
    expect(editavel(tipo, 'insert')).toBe(true);
    expect(editavel(tipo, 'edit')).toBe(false);
  });

  it('DTO igual ao SalvarCategoriaDto; pai pelo Lookup com botão Info', () => {
    expect(paraBackend(D, { ...valoresIniciais(D), descricao: 'Varejo', idCategoriaPai: 1, idSinteticoAnalitico: 33 })).toEqual({
      descricao: 'Varejo', idCategoriaPai: 1, idSinteticoAnalitico: 33, ativo: true,
    });
    expect(CATALOGO_LOOKUP.categoria.cadastro.rota).toBe('/acesso-global/categoria');
    expect(new CadastroDinamicoConfig(D).getColunas().map((c) => c.header)).toEqual(['Id', 'Descrição', 'Categoria pai', 'Tipo', 'Ativo']);
  });
});
