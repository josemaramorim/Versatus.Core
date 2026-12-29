import { describe, it, expect } from 'vitest';
import { alterarCampo, CadastroDinamicoConfig, paraBackend, validarRegistro, valoresIniciais, visivelNo } from '../../../components/crud/CadastroDinamico';
import { DESCRICAO_TIPO_ESPECIFICO as D, FISICA, JURIDICA } from './descricao';

// Tipo específico de entidade — docs/spec_cadastro_tipo_especifico.md §5.

const alterar = (...a: Parameters<typeof alterarCampo>) => alterarCampo(...a) as Record<string, any>;
const sugerir = D.campos[1];

describe('Tipo específico de entidade', () => {
  it('VAL-TE-01/02 — descrição e "Disponível pessoa" obrigatórios (texto do servidor)', () => {
    expect(validarRegistro(D, valoresIniciais(D), 'insert')).toEqual([
      'O campo Descrição é obrigatório',
      'O campo Disponível pessoa é obrigatório',
    ]);
    expect(validarRegistro(D, { ...valoresIniciais(D), descricao: 'Produtor rural', fisicaJuridica: 1 }, 'insert')).toEqual([
      'O campo Disponível pessoa é obrigatório', // Regra 19: só 2 ou 3
    ]);
    expect(validarRegistro(D, { ...valoresIniciais(D), descricao: 'Produtor rural', fisicaJuridica: FISICA }, 'insert')).toEqual([]);
  });

  it('VAL-CD-01 — descrição com no máximo 100', () => {
    expect(validarRegistro(D, { ...valoresIniciais(D), descricao: 'a'.repeat(101), fisicaJuridica: JURIDICA }, 'edit')).toEqual([
      'O campo Descrição deve ter no máximo 100 caracteres.',
    ]);
  });

  it('OP-TE-02 — novo: ativo, "Sugerir" desmarcado, "Disponível pessoa" vazio', () => {
    const novo = valoresIniciais(D);
    expect(novo.ativo).toBe(true);
    expect(novo.autoMarcarEntidadeFisicaJuridica).toBe(false);
    expect(novo.fisicaJuridica).toBeNull();
  });

  it('OP-TE-03 — Jurídica desmarca o "Sugerir"; Física mantém', () => {
    const r = { ...valoresIniciais(D), descricao: 'X', fisicaJuridica: FISICA, autoMarcarEntidadeFisicaJuridica: true };
    expect(alterar(D, r, 'fisicaJuridica', JURIDICA, 'edit').autoMarcarEntidadeFisicaJuridica).toBe(false);
    expect(alterar(D, { ...r, fisicaJuridica: JURIDICA }, 'fisicaJuridica', FISICA, 'edit').autoMarcarEntidadeFisicaJuridica).toBe(true);
  });

  it('OP-TE-04 — "Sugerir" só aparece com Física', () => {
    expect(visivelNo(sugerir, { fisicaJuridica: FISICA })).toBe(true);
    expect(visivelNo(sugerir, { fisicaJuridica: JURIDICA })).toBe(false);
    expect(visivelNo(sugerir, { fisicaJuridica: null })).toBe(false);
  });

  it('DTO igual ao SalvarTipoEspecificoEntidadeDto; lista com o rótulo do enum', () => {
    expect(paraBackend(D, { ...valoresIniciais(D), descricao: 'Produtor rural', fisicaJuridica: FISICA, autoMarcarEntidadeFisicaJuridica: true }))
      .toEqual({ descricao: 'Produtor rural', fisicaJuridica: FISICA, autoMarcarEntidadeFisicaJuridica: true, ativo: true });
    const colunas = new CadastroDinamicoConfig(D).getColunas();
    expect(colunas.map((c) => c.header)).toEqual(['Id', 'Descrição', 'Disponível pessoa', 'Sugerir física do tipo jurídica ?', 'Ativo']);
    expect(colunas[2].renderCell!({ fisicaJuridica: JURIDICA } as any, 0 as any)).toBe('Jurídica');
  });
});
