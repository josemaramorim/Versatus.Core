import { describe, it, expect } from 'vitest';
import { alterarCampo, CadastroDinamicoConfig, editavel, paraBackend, validarRegistro, valoresIniciais } from '../../../components/crud/CadastroDinamico';
import { DESCRICAO_ESTADO as D } from './descricao';

/** Regras síncronas: o resultado já é o registro. */
const alterar = (...a: Parameters<typeof alterarCampo>) => alterarCampo(...a) as Record<string, any>;

// Estado — docs/spec_cadastro_dinamico.md §4. VAL-ES-01..05 e 07/08 são do servidor (EstadoService) e têm teste lá.

const uf = D.campos.find((c) => c.campo === 'uf')!;
const valido = { ...valoresIniciais(D), descricao: 'SAO PAULO', uf: 'SP', codigoIBGE: '35' };

describe('Estado', () => {
  it('OP-ES-01 — UF em maiúsculas ao digitar', () => {
    expect(alterar(D, valoresIniciais(D), 'uf', 'sp', 'insert').uf).toBe('SP');
  });

  it('OP-ES-02 — desmarcar "Exige identificação responsável técnico" desmarca "Exige registro sistema"', () => {
    const marcado = { ...valido, exigeIdentificacaoTecnico: true, exigeRegistroSistema: true };
    expect(alterar(D, marcado, 'exigeIdentificacaoTecnico', false, 'edit')).toMatchObject({
      exigeIdentificacaoTecnico: false,
      exigeRegistroSistema: false,
    });
    expect(alterar(D, marcado, 'exigeIdentificacaoTecnico', true, 'edit').exigeRegistroSistema).toBe(true);
  });

  it('OP-ES-03 — inclusão com "exterior" (qualquer caixa): EXTERIOR, EX e 99; na alteração, não', () => {
    expect(alterar(D, valoresIniciais(D), 'descricao', 'Exterior', 'insert')).toMatchObject({
      descricao: 'EXTERIOR',
      uf: 'EX',
      codigoIBGE: '99',
    });
    expect(alterar(D, valido, 'descricao', 'exterior', 'edit')).toMatchObject({ descricao: 'exterior', uf: 'SP', codigoIBGE: '35' });
  });

  it('VAL-ES-06 — UF só na inclusão (campo travado na alteração)', () => {
    expect(editavel(uf, 'insert')).toBe(true);
    expect(editavel(uf, 'edit')).toBe(false);
  });

  it('obrigatórios (descrição, UF na inclusão, VAL-ES-09 Cód. IBGE) e tamanhos do banco (GLOESTADO)', () => {
    expect(validarRegistro(D, valoresIniciais(D), 'insert')).toEqual([
      'O campo Descrição é obrigatório',
      'O campo UF é obrigatório',
      'O campo Cód. IBGE é obrigatório',
    ]);
    expect(validarRegistro(D, { ...valido, descricao: 'a'.repeat(31) }, 'edit')).toEqual(['O campo Descrição deve ter no máximo 30 caracteres.']);
    expect(validarRegistro(D, valido, 'insert')).toEqual([]);
  });

  it('a chave é a UF: alteração pela UF, sem coluna Id', () => {
    const config = new CadastroDinamicoConfig(D);
    expect(config.getRecordId({ uf: 'SP' })).toBe('SP');
    expect(config.getColunas().map((c) => c.header)[0]).toBe('Descrição');
  });

  it('DTO igual ao SalvarEstadoDto', () => {
    expect(Object.keys(paraBackend(D, valido)).sort()).toEqual(
      ['ativo', 'codigoIBGE', 'descricao', 'exigeIdentificacaoTecnico', 'exigeRegistroSistema', 'uf'].sort(),
    );
  });
});
