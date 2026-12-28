import { describe, it, expect } from 'vitest';
import { MSG, sequencialTravado, validarTipoDocumento } from './schema';
import { TipoDocumentoCadastroConfig } from './TipoDocumentoCadastroConfig';
import { defaultValues } from './types';

// E5-T09b0b — docs/spec_ftipodocumento.md §6 (1 teste por regra, texto exato do servidor) e a regra de tela UI-T01.

const DISPONIVEIS = [466, 467, 1193, 468];

const dados = (parcial: Partial<{ descricao: string; siglaDocumento: string; ativo: boolean; sequencial: boolean; idDisponibilidade: number }> = {}) => ({
  descricao: 'Duplicata',
  siglaDocumento: 'DUP',
  ativo: true,
  sequencial: false,
  idDisponibilidade: 468,
  ...parcial,
});

describe('validarTipoDocumento — regras de §6', () => {
  it('tipo válido passa', () => {
    expect(validarTipoDocumento(dados(), DISPONIVEIS)).toEqual([]);
  });

  it('VAL-TD-01 — descrição obrigatória (texto do legado, sem ponto)', () => {
    expect(validarTipoDocumento(dados({ descricao: '  ' }), DISPONIVEIS)).toEqual(['O campo Descrição é obrigatório']);
  });

  it('VAL-TD-02 — descrição até 100 caracteres', () => {
    expect(validarTipoDocumento(dados({ descricao: 'a'.repeat(101) }), DISPONIVEIS)).toEqual([MSG.descricaoTamanho]);
    expect(validarTipoDocumento(dados({ descricao: 'a'.repeat(100) }), DISPONIVEIS)).toEqual([]);
  });

  it('VAL-TD-03 — sigla obrigatória', () => {
    expect(validarTipoDocumento(dados({ siglaDocumento: '' }), DISPONIVEIS)).toEqual(['O campo Sigla é obrigatório']);
  });

  it('VAL-TD-04 — sigla até 5 caracteres', () => {
    expect(validarTipoDocumento(dados({ siglaDocumento: 'ABCDEF' }), DISPONIVEIS)).toEqual([MSG.siglaTamanho]);
    expect(validarTipoDocumento(dados({ siglaDocumento: 'NFeC' }), DISPONIVEIS)).toEqual([]);
  });

  it('VAL-TD-05 — disponibilidade fora da lista do banco (Regra 19); lista não carregada fica para o servidor', () => {
    expect(validarTipoDocumento(dados({ idDisponibilidade: 469 }), DISPONIVEIS)).toEqual(['Disponibilidade inválida.']);
    expect(validarTipoDocumento(dados({ idDisponibilidade: 1193 }), DISPONIVEIS)).toEqual([]);
    expect(validarTipoDocumento(dados({ idDisponibilidade: 469 }), [])).toEqual([]);
  });

  it('VAL-TD-06 — desligar um sequencial iniciado é recusado; não iniciado ou mantido passa', () => {
    expect(validarTipoDocumento(dados({ sequencial: false }), DISPONIVEIS, { sequencial: true, sequencialIniciado: true })).toEqual([
      'O sequencial deste tipo de documento já foi iniciado e não pode ser desligado.',
    ]);
    expect(validarTipoDocumento(dados({ sequencial: false }), DISPONIVEIS, { sequencial: true, sequencialIniciado: false })).toEqual([]);
    expect(validarTipoDocumento(dados({ sequencial: true }), DISPONIVEIS, { sequencial: true, sequencialIniciado: true })).toEqual([]);
  });
});

describe('regras de tela (§5.3)', () => {
  it('UI-T01 — sequencial iniciado trava "Gerar sequencial"', () => {
    expect(sequencialTravado({ sequencialIniciado: true })).toBe(true);
    expect(sequencialTravado({ sequencialIniciado: false })).toBe(false);
  });

  it('novo registro: ativo, sem sequencial, disponibilidade Ambos (468)', () => {
    expect(defaultValues).toMatchObject({ ativo: true, sequencial: false, idDisponibilidade: 468 });
  });
});

describe('TipoDocumentoCadastroConfig', () => {
  const config = new TipoDocumentoCadastroConfig();

  it('grava o SalvarTipoDocumentoDto sem espaços nas pontas e sem os campos só de leitura', () => {
    expect(
      config.mapFormToBackend({ ...defaultValues, idTipoDocumento: 9, descricao: ' Duplicata ', siglaDocumento: ' DUP ', sequencialIniciado: true }),
    ).toEqual({ descricao: 'Duplicata', siglaDocumento: 'DUP', ativo: true, sequencial: false, idDisponibilidade: 468 });
  });

  it('filtros da lista: texto, ativo e disponibilidade só quando numérica', () => {
    expect(config.getExtraListParams({ texto: ' nota ', ativo: 'false', idDisponibilidade: '466' })).toEqual({
      search: 'nota',
      ativo: 'false',
      idDisponibilidade: '466',
    });
    expect(config.getExtraListParams({ texto: '', ativo: '', idDisponibilidade: '' })).toEqual({});
  });

  it('lê o registro da API e usa o id do tipo', () => {
    const form = config.mapBackendToForm({ idTipoDocumento: 7, descricao: 'Documento (autonumerado)', siglaDocumento: 'DOC', ativo: true, sequencial: true, sequencialIniciado: false, idDisponibilidade: 468 });
    expect(form).toMatchObject({ idTipoDocumento: 7, sequencial: true, sequencialIniciado: false });
    expect(config.getRecordId(form)).toBe(7);
  });
});
