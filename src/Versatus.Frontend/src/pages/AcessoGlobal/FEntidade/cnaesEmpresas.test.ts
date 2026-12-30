import { describe, expect, it } from 'vitest';
import {
  MSG_CNAE_REPETIDO, MSG_CNAE_SEM_PRINCIPAL, MSG_CNAE_VARIOS_PRINCIPAIS, MSG_CNAE_NAO_INFORMADO, MSG_EMPRESA_REPETIDA,
  MSG_TROCAR_EMPRESA, MSG_EMPRESA_NAO_INFORMADA, aoExcluirCnae, aoIncluirCnae, cnaeDoBackend, cnaeParaBackend,
  empresaDoBackend, empresaParaBackend, validarCnae, validarEmpresa, validarListaCnaes, type ICnaeEntidade,
  type IEmpresaVinculada,
} from './cnaesEmpresas';

const cn = (idCnae: number, principal = false): ICnaeEntidade => ({ idCnae, cnae: `C${idCnae}`, principal });
const em = (idEmpresa: number, gravada = false): IEmpresaVinculada => ({ idEmpresa, empresa: `E${idEmpresa}`, ativo: true, gravada });

describe('CNAEs da Entidade (spec_entidade_cnaes_empresas)', () => {
  it('VAL-CN-01: CNAE repetido é recusado; obrigatório', () => {
    expect(validarCnae(cn(5), [cn(5, true)])).toEqual([MSG_CNAE_REPETIDO]);
    expect(validarCnae(cn(6), [cn(5, true)])).toEqual([]);
    expect(validarCnae({ idCnae: null, cnae: '', principal: false }, [])).toEqual([MSG_CNAE_NAO_INFORMADO]);
  });

  it('VAL-CN-02/03: exatamente um principal; lista vazia passa', () => {
    expect(validarListaCnaes([])).toBeNull();
    expect(validarListaCnaes([cn(1), cn(2)])).toBe(MSG_CNAE_SEM_PRINCIPAL);
    expect(validarListaCnaes([cn(1, true), cn(2, true)])).toBe(MSG_CNAE_VARIOS_PRINCIPAIS);
    expect(validarListaCnaes([cn(1, true), cn(2)])).toBeNull();
  });

  it('OP-CN-01: o primeiro CNAE fica principal, os seguintes não mudam', () => {
    const um = aoIncluirCnae([], cn(1));
    expect(um[0].principal).toBe(true);
    expect(aoIncluirCnae(um, cn(2))[1].principal).toBe(false);
  });

  it('OP-CN-02: ao sobrar um só CNAE não principal, ele passa a principal', () => {
    expect(aoExcluirCnae([cn(1, true), cn(2)], 0)).toEqual([{ ...cn(2), principal: true }]);
    expect(aoExcluirCnae([cn(1, true), cn(2), cn(3)], 1)).toEqual([cn(1, true), cn(3)]);
  });

  it('mapeia de e para o servidor', () => {
    const c = cnaeDoBackend({ idEntidadeJuridicaCnae: 9, idCnae: 3, cnaePrincipal: true, cnae: { classificacao: '4711-3/02', descricao: 'Comércio' } });
    expect(c).toEqual({ id: 9, idCnae: 3, cnae: '4711-3/02 - Comércio', principal: true });
    expect(cnaeParaBackend(c)).toEqual({ idEntidadeJuridicaCnae: 9, idCnae: 3, cnaePrincipal: true });
  });
});

describe('Empresas vinculadas (spec_entidade_cnaes_empresas)', () => {
  it('VAL-EE-04: empresa repetida é recusada; obrigatória', () => {
    expect(validarEmpresa(em(2), [em(1, true), em(2, true)], null)).toEqual([MSG_EMPRESA_REPETIDA]);
    expect(validarEmpresa(em(3), [em(1, true)], null)).toEqual([]);
    expect(validarEmpresa(empresaVaziaSemId(), [], null)).toEqual([MSG_EMPRESA_NAO_INFORMADA]);
  });

  it('VAL-EE-05: a empresa de um vínculo gravado não pode ser trocada; o Ativo pode', () => {
    expect(validarEmpresa(em(2), [], em(1, true))).toEqual([MSG_TROCAR_EMPRESA]);
    expect(validarEmpresa({ ...em(1, true), ativo: false }, [], em(1, true))).toEqual([]);
    expect(validarEmpresa(em(2), [], em(1, false))).toEqual([]);
  });

  it('PAR-18 / mapeamento: a empresa lida vem como gravada; vai só id e Ativo', () => {
    const e = empresaDoBackend({ idEmpresa: 1, ativo: false, empresa: { nome: 'Matriz' } });
    expect(e).toEqual({ idEmpresa: 1, empresa: 'Matriz', ativo: false, gravada: true });
    expect(empresaParaBackend(e)).toEqual({ idEmpresa: 1, ativo: false });
  });
});

function empresaVaziaSemId(): IEmpresaVinculada {
  return { idEmpresa: null, empresa: '', ativo: true, gravada: false };
}
