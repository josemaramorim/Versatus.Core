import { describe, it, expect, vi } from 'vitest';
import { CadastroDinamicoConfig, MSG, paraBackend, validarRegistro, valoresIniciais } from '../../../components/crud/CadastroDinamico';
import { DESCRICAO_CIDADE as D } from './descricao';
import { aoAlterarCidade, aplicarInfoPais, MSG_REGISTRO_SISTEMA } from './schema';

// Cidade — docs/spec_cadastro_cidade_bairro.md v1.0. VAL-CI-01..09 são do servidor (CidadeService) e têm teste lá
// (CidadeBairroServicesTests); aqui ficam as regras de tela.

const valido = { ...valoresIniciais(D), descricao: 'Campinas', idPais: 1, uf: 'SP' };

describe('Cidade', () => {
  it('obrigatórios da tela: Descrição, País e UF; tamanhos do banco', () => {
    expect(validarRegistro(D, valoresIniciais(D), 'insert')).toEqual([
      MSG.obrigatorio('Descrição'),
      MSG.obrigatorio('País'),
      MSG.obrigatorio('UF'),
    ]);
    expect(validarRegistro(D, valido, 'insert')).toEqual([]);
    expect(validarRegistro(D, { ...valido, cep: '123456789' }, 'insert')).toEqual([MSG.tamanho('CEP', 8)]);
    expect(validarRegistro(D, { ...valido, codigoIBGE: '12345678' }, 'insert')).toEqual([MSG.tamanho('Cód. IBGE', 7)]);
  });

  it('DTO de gravação: o SalvarCidadeDto (UF como texto, CEP/IBGE vazios como null)', () => {
    expect(paraBackend(D, valido)).toEqual({ descricao: 'Campinas', idPais: 1, uf: 'SP', cep: null, codigoIBGE: null, ativo: true });
  });

  it('OP-CI-01 / CB-D3 — país da filial: limpa CEP, Cód. IBGE e UF', () => {
    expect(aplicarInfoPais({ ...valido, cep: '13000000', codigoIBGE: '3509502' }, { cep: null, codigoIBGE: null, uf: null }))
      .toMatchObject({ cep: '', codigoIBGE: '', uf: null });
  });

  it('OP-CI-01 — país estrangeiro: CEP 00000000, Cód. IBGE 9999999 e UF EX', () => {
    expect(aplicarInfoPais(valido, { cep: '00000000', codigoIBGE: '9999999', uf: 'EX' })).toMatchObject({
      cep: '00000000',
      codigoIBGE: '9999999',
      uf: 'EX',
    });
  });

  it('OP-CI-01 — trocar o país consulta o servidor; sem país limpa sem consultar', async () => {
    const consultar = vi.fn(async () => ({ cep: '00000000', codigoIBGE: '9999999', uf: 'EX' }));
    expect(await aoAlterarCidade('idPais', 2, valido, 'insert', consultar)).toMatchObject({ uf: 'EX' });
    expect(consultar).toHaveBeenCalledWith(2);
    consultar.mockClear();
    expect(aoAlterarCidade('idPais', null, { ...valido, cep: '1' }, 'insert', consultar)).toMatchObject({ cep: '', uf: null });
    expect(consultar).not.toHaveBeenCalled();
    expect(aoAlterarCidade('descricao', 'X', valido, 'insert', consultar)).toBe(valido);
  });

  it('OP-CI-04 / CB-D1 — cidade do sistema para quem não é master: só ver e sem excluir', () => {
    const doSistema = { ...valido, idCidade: 2, permiteAlterar: false };
    expect(validarRegistro(D, doSistema, 'edit')).toEqual([MSG_REGISTRO_SISTEMA]);
    expect(new CadastroDinamicoConfig(D).getBloqueioExclusao(doSistema)).toBe(MSG_REGISTRO_SISTEMA);
    expect(new CadastroDinamicoConfig(D).getBloqueioExclusao({ ...doSistema, permiteAlterar: true })).toBeNull();
  });

  it('lista: Id, Descrição, País (descrição), UF, CEP, Cód. IBGE e Ativo', () => {
    expect(new CadastroDinamicoConfig(D).getColunas().map((c) => c.header)).toEqual([
      'Id', 'Descrição', 'País', 'UF', 'CEP', 'Cód. IBGE', 'Ativo',
    ]);
  });
});
