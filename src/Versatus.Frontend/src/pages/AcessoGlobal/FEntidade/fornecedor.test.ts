// spec docs/spec_entidade_fornecedor_parte1.md v1.0 — OP-FN-01, OP-FN-04, VAL-FN-02..05, FN-D1, FN-D2, FN-D4..D6.
import { describe, expect, it } from 'vitest';
import {
  MSG, contaVazia, fornecedorDoBackend, fornecedorParaBackend, fornecedorVazio, mostraComplementoFornecedor, validarConta,
  validarRepresentante,
} from './fornecedor';

const fontes = import.meta.glob(
  ['./tabs/PapelFornecedorTab.tsx', './index.tsx', './types.ts', './schema.ts', '../../../components/common/Lookup/catalogo.ts'],
  { query: '?raw', import: 'default', eager: true },
) as Record<string, string>;

describe('papel Fornecedor', () => {
  it('fornecedor novo nasce ativo e de cotação, sem Complemento (OP-FN-01, FN-D6)', () => {
    const f = fornecedorDoBackend({ existe: false });
    expect(f.ativo).toBe(true);
    expect(f.fornecedorCotacao).toBe(true);
    expect(mostraComplementoFornecedor(f)).toBe(false);
    expect(mostraComplementoFornecedor({ ...fornecedorVazio(), existe: true })).toBe(true);
  });

  it('lê as listas do backend com os nomes (FN-D2)', () => {
    const f = fornecedorDoBackend({
      existe: true, fornecedorCotacao: false, representantes: [{ idRepresentante: 5, nome: 'Ana' }],
      contas: [{ idFornecedorConta: 9, idBanco: 341, descricaoBanco: 'Itaú', agencia: '1', digitoAgencia: '2', contaCorrente: '3', digitoConta: '4' }],
    });
    expect(f.fornecedorCotacao).toBe(false);
    expect(f.representantes).toEqual([{ idRepresentante: 5, nome: 'Ana', gravado: true }]);
    expect(f.contas[0]).toMatchObject({ idFornecedorConta: 9, idBanco: 341, descricaoBanco: 'Itaú', tipoConta: '' });
  });

  it('manda ao servidor só os ids dos representantes e as contas sem o nome do banco (FN-D2)', () => {
    const f = fornecedorDoBackend({ representantes: [{ idRepresentante: 5, nome: 'Ana' }] });
    f.contas = [{ ...contaVazia('X', ''), idBanco: 1, descricaoBanco: 'BB', agencia: ' 12 ', digitoAgencia: '1', contaCorrente: '9', digitoConta: '0' }];
    const b = fornecedorParaBackend({ ...f, codigoAlternativo: '  ' });
    expect(b.representantes).toEqual([5]);
    expect(b.codigoAlternativo).toBeNull();
    expect(b.contas[0]).toMatchObject({ idBanco: 1, agencia: '12', tipoConta: null, cpfCnpjFavorecido: null });
    expect(b.contas[0]).not.toHaveProperty('descricaoBanco');
  });

  it('conta nova vem com o favorecido e o CPF/CNPJ da entidade, nome cortado em 50 (OP-FN-04, VAL-FN-05)', () => {
    const c = contaVazia('N'.repeat(60), '12345678000199');
    expect(c.favorecido).toHaveLength(50);
    expect(c.cpfCnpjFavorecido).toBe('12345678000199');
  });

  it('campos obrigatórios da conta (FN-D4)', () => {
    expect(validarConta(contaVazia('', ''))).toEqual([MSG.banco, MSG.agencia, MSG.digitoAgencia, MSG.conta, MSG.digitoConta]);
    expect(validarConta({ ...contaVazia('', ''), idBanco: 1, agencia: '1', digitoAgencia: '1', contaCorrente: '1', digitoConta: '1' })).toEqual([]);
  });

  it('regras do representante (VAL-FN-02..04)', () => {
    const novo = { idRepresentante: null, nome: '', gravado: false };
    expect(validarRepresentante(novo, novo, [], 10)).toEqual([MSG.representante]);
    expect(validarRepresentante({ ...novo, idRepresentante: 10 }, novo, [], 10)).toEqual([
      'O representante informado deve ser diferente do cadastro da entidade (10) selecionada.',
    ]);
    expect(validarRepresentante({ ...novo, idRepresentante: 5 }, novo, [{ idRepresentante: 5, nome: 'A', gravado: true }], 10))
      .toEqual(['Este representante já foi informado.']);
    const gravado = { idRepresentante: 5, nome: 'A', gravado: true };
    expect(validarRepresentante({ ...gravado, idRepresentante: 6 }, gravado, [], 10)).toEqual(['NÃO é permitido alterar representante após ter sido salvo.']);
  });

  it('a aba usa a busca de representante e a de banco sem cadastro (Regra 20, FN-D5)', () => {
    const aba = fontes['./tabs/PapelFornecedorTab.tsx'];
    expect(aba).toContain('tipo="representante"');
    expect(aba).toContain('tipo="banco"');
    expect(aba).toContain('/api/Entidade/${idEntidade || 0}/fornecedor');
    expect(fontes['../../../components/common/Lookup/catalogo.ts']).toMatch(/banco: \{ busca: buscaLookup\('\/api\/Banco'\), pendencia: 'PX-12' \}/);
    expect(fontes['./index.tsx']).toMatch(/const PAPEIS_MIGRADOS = \[[^\]]*'fornecedor'/);
  });

  it('os campos inventados saíram (FN-D1)', () => {
    for (const f of ['./types.ts', './schema.ts', './index.tsx'])
      for (const c of ['idCentroCusto', 'fornContas', 'fornFiliais', 'fornCotacaoProd', 'idCategoriaFornecedor'])
        expect(fontes[f]).not.toContain(c);
  });
});
