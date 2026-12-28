import { describe, it, expect } from 'vitest';
import { MSG, tipoCorrecaoTravado, validarIndiceEconomico } from './schema';
import { IndiceEconomicoCadastroConfig } from './IndiceEconomicoCadastroConfig';
import { defaultValues } from './types';

// E5-T09b0c0 — docs/spec_findiceeconomico.md §6 (1 teste por regra, texto exato do servidor) e a regra de tela UI-I01.

const LISTAS = { tiposIndice: [103, 104], tiposCorrecao: [109, 110], modosCorrecao: [210, 106, 107] };

const dados = (parcial: Partial<Parameters<typeof validarIndiceEconomico>[0]> = {}) => ({
  descricao: 'Dólar',
  sigla: 'US$',
  ativo: true,
  idTipoIndice: 104 as number | null,
  idTipoCorrecao: 109 as number | null,
  idModoCorrecao: 106 as number | null,
  casasDecimais: 2,
  ...parcial,
});

describe('validarIndiceEconomico — regras de §6', () => {
  it('índice válido passa', () => {
    expect(validarIndiceEconomico(dados(), LISTAS)).toEqual([]);
  });

  it('VAL-IE-01 — descrição obrigatória e até 50 caracteres', () => {
    expect(validarIndiceEconomico(dados({ descricao: ' ' }), LISTAS)).toEqual(['O campo Descrição é obrigatório']);
    expect(validarIndiceEconomico(dados({ descricao: 'a'.repeat(51) }), LISTAS)).toEqual([MSG.descricaoTamanho]);
    expect(validarIndiceEconomico(dados({ descricao: 'a'.repeat(50) }), LISTAS)).toEqual([]);
  });

  it('VAL-IE-02 — sigla obrigatória e até 10 caracteres', () => {
    expect(validarIndiceEconomico(dados({ sigla: '' }), LISTAS)).toEqual(['O campo Sigla é obrigatório']);
    expect(validarIndiceEconomico(dados({ sigla: 'a'.repeat(11) }), LISTAS)).toEqual([MSG.siglaTamanho]);
  });

  it('VAL-IE-03 — decimais entre 0 e 5', () => {
    expect(validarIndiceEconomico(dados({ casasDecimais: 6 }), LISTAS)).toEqual(['Decimais deve estar entre 0 e 5.']);
    expect(validarIndiceEconomico(dados({ casasDecimais: -1 }), LISTAS)).toEqual([MSG.decimais]);
    expect(validarIndiceEconomico(dados({ casasDecimais: 0 }), LISTAS)).toEqual([]);
    expect(validarIndiceEconomico(dados({ casasDecimais: 5 }), LISTAS)).toEqual([]);
  });

  it('VAL-IE-04 — código fora da lista do banco (Regra 19); 0/nulo e lista não carregada passam', () => {
    expect(validarIndiceEconomico(dados({ idTipoIndice: 109 }), LISTAS)).toEqual(['Tipo de índice inválido.']);
    expect(validarIndiceEconomico(dados({ idTipoCorrecao: 104 }), LISTAS)).toEqual(['Tipo de correção inválido.']);
    expect(validarIndiceEconomico(dados({ idModoCorrecao: 110 }), LISTAS)).toEqual(['Opção de dias não úteis inválida.']);
    expect(validarIndiceEconomico(dados({ idTipoCorrecao: 0, idModoCorrecao: null }), LISTAS)).toEqual([]);
    expect(validarIndiceEconomico(dados({ idTipoIndice: 999 }), { tiposIndice: [], tiposCorrecao: [], modosCorrecao: [] })).toEqual([]);
  });

  it('VAL-IE-05 — trocar o tipo de correção com valores lançados é recusado', () => {
    expect(validarIndiceEconomico(dados({ idTipoCorrecao: 110 }), LISTAS, { idTipoCorrecao: 0, possuiValores: true })).toEqual([
      MSG.tipoCorrecaoComValores,
    ]);
    expect(validarIndiceEconomico(dados({ idTipoCorrecao: 110 }), LISTAS, { idTipoCorrecao: 0, possuiValores: false })).toEqual([]);
    expect(validarIndiceEconomico(dados({ idTipoCorrecao: 0 }), LISTAS, { idTipoCorrecao: null, possuiValores: true })).toEqual([]);
  });
});

describe('regras de tela (§5.3)', () => {
  it('UI-I01 — com valores lançados, "Tipo correção" fica travado', () => {
    expect(tipoCorrecaoTravado({ possuiValores: true })).toBe(true);
    expect(tipoCorrecaoTravado({ possuiValores: false })).toBe(false);
  });

  it('novo registro: padrões do construtor do legado', () => {
    expect(defaultValues).toMatchObject({ ativo: true, idTipoIndice: 104, idTipoCorrecao: 109, idModoCorrecao: 106, casasDecimais: 0 });
  });
});

describe('IndiceEconomicoCadastroConfig', () => {
  const config = new IndiceEconomicoCadastroConfig();

  it('grava o SalvarIndiceEconomicoDto sem espaços nas pontas, preservando os zeros e sem os campos só de leitura', () => {
    expect(
      config.mapFormToBackend({ ...defaultValues, idIndiceEconomico: 1, descricao: ' Real ', sigla: ' R$ ', idTipoCorrecao: 0, idModoCorrecao: 0, casasDecimais: 2, possuiValores: true }),
    ).toEqual({ descricao: 'Real', sigla: 'R$', ativo: true, idTipoIndice: 104, idTipoCorrecao: 0, idModoCorrecao: 0, casasDecimais: 2 });
  });

  it('filtros da lista: texto e ativo', () => {
    expect(config.getExtraListParams({ texto: ' real ', ativo: 'true' })).toEqual({ search: 'real', ativo: 'true' });
    expect(config.getExtraListParams({ texto: '', ativo: '' })).toEqual({});
  });

  it('lê o registro da API (o Real do banco, com zeros) e usa o id do índice', () => {
    const form = config.mapBackendToForm({ idIndiceEconomico: 1, descricao: 'Real', sigla: 'R$', ativo: true, idTipoIndice: 104, idTipoCorrecao: 0, idModoCorrecao: 0, casasDecimais: 2, possuiValores: false });
    expect(form).toMatchObject({ idIndiceEconomico: 1, idTipoCorrecao: 0, idModoCorrecao: 0 });
    expect(config.getRecordId(form)).toBe(1);
  });
});
