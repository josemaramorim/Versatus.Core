import { describe, it, expect, vi } from 'vitest';
import { CadastroDinamicoConfig, editavel, MSG, paraBackend, validarRegistro, valoresIniciais } from '../../../components/crud/CadastroDinamico';
import { MSG_REGISTRO_SISTEMA } from '../FCidade/schema';
import { DESCRICAO_BAIRRO as D } from './descricao';
import { aoAlterarBairro } from './schema';

// Bairro — docs/spec_cadastro_cidade_bairro.md v1.0. VAL-BA-01..04 são do servidor (BairroService) e têm teste lá.

const valido = { ...valoresIniciais(D), descricao: 'Centro', idCidade: 1, uf: 'SP' };

describe('Bairro', () => {
  it('obrigatórios da tela: Descrição e Cidade; a UF não é conferida (só mostrada)', () => {
    expect(validarRegistro(D, valoresIniciais(D), 'insert')).toEqual([MSG.obrigatorio('Descrição'), MSG.obrigatorio('Cidade')]);
    expect(validarRegistro(D, valido, 'insert')).toEqual([]);
    expect(validarRegistro(D, { ...valido, descricao: 'x'.repeat(101) }, 'insert')).toEqual([MSG.tamanho('Descrição', 100)]);
  });

  it('OP-BA-02 — UF só mostrada: não editável e fora do SalvarBairroDto', () => {
    expect(editavel(D.campos[1], 'insert')).toBe(false);
    expect(paraBackend(D, valido)).toEqual({ descricao: 'Centro', idCidade: 1, ativo: true });
  });

  it('OP-BA-02 — trocar a cidade traz a UF dela; sem cidade, UF vazia', async () => {
    const consultar = vi.fn(async () => 'RJ');
    expect(await aoAlterarBairro('idCidade', 3, valido, 'edit', consultar)).toMatchObject({ uf: 'RJ' });
    expect(consultar).toHaveBeenCalledWith(3);
    expect(aoAlterarBairro('idCidade', null, valido, 'edit', consultar)).toMatchObject({ uf: '' });
  });

  it('OP-BA-03 / CB-D1 — bairro do sistema para quem não é master: só ver e sem excluir', () => {
    const doSistema = { ...valido, idBairro: 2, permiteAlterar: false };
    expect(validarRegistro(D, doSistema, 'edit')).toEqual([MSG_REGISTRO_SISTEMA]);
    expect(new CadastroDinamicoConfig(D).getBloqueioExclusao(doSistema)).toBe(MSG_REGISTRO_SISTEMA);
  });

  it('lista: Id, Descrição, Cidade (descrição), UF e Ativo', () => {
    expect(new CadastroDinamicoConfig(D).getColunas().map((c) => c.header)).toEqual(['Id', 'Descrição', 'Cidade', 'UF', 'Ativo']);
  });
});
