import { describe, it, expect } from 'vitest';
import { alterarCampo, CadastroDinamicoConfig, comOpcoesDoBanco, listasDoBanco, paraBackend, validarRegistro, valoresIniciais, visivelNo } from '../../../components/crud/CadastroDinamico';
import { DESCRICAO_NATUREZA_JURIDICA as ORIGINAL, ENTIDADE_GOVERNAMENTAL, PAI_TIPO_ENTE, PAI_TIPO_NATUREZA } from './descricao';

// Natureza jurídica — docs/spec_cadastro_natureza_grau.md §5.

const D = comOpcoesDoBanco(ORIGINAL, {
  [PAI_TIPO_NATUREZA]: [
    { value: 921, label: 'Administração pública' },
    { value: ENTIDADE_GOVERNAMENTAL, label: 'Entidade governamental' },
    { value: 2047, label: 'Outros' },
  ],
  [PAI_TIPO_ENTE]: [
    { value: 2042, label: 'União' },
    { value: 2045, label: 'Município' },
  ],
});
const alterar = (...a: Parameters<typeof alterarCampo>) => alterarCampo(...a) as Record<string, any>;
const ente = D.campos[2];

describe('Natureza jurídica', () => {
  it('E7 — as duas listas vêm do banco (920 e 2041)', () => {
    expect(listasDoBanco(ORIGINAL)).toEqual([PAI_TIPO_NATUREZA, PAI_TIPO_ENTE]);
    expect(D.campos[1].opcoes?.map((o) => o.rotulo)).toEqual(['Administração pública', 'Entidade governamental', 'Outros']);
  });

  it('VAL-NJ-01/02 — descrição e tipo obrigatórios; tipo fora da lista vale como vazio', () => {
    expect(validarRegistro(D, valoresIniciais(D), 'insert')).toEqual(['O campo Descrição é obrigatório', 'O campo Tipo natureza é obrigatório']);
    expect(validarRegistro(D, { ...valoresIniciais(D), descricao: 'X', tipoNaturezaJuridica: 2 }, 'insert')).toEqual(['O campo Tipo natureza é obrigatório']);
  });

  it('VAL-NJ-03 — ente obrigatório só com "Entidade governamental"', () => {
    const r = { ...valoresIniciais(D), descricao: 'Órgão', tipoNaturezaJuridica: ENTIDADE_GOVERNAMENTAL };
    expect(validarRegistro(D, r, 'insert')).toEqual(['O campo Tipo ente governamental é obrigatório']);
    expect(validarRegistro(D, { ...r, idTipoEnteGovernamental: 2045 }, 'insert')).toEqual([]);
    expect(validarRegistro(D, { ...r, tipoNaturezaJuridica: 921 }, 'insert')).toEqual([]);
  });

  it('VAL-CD-01 — tamanhos 100 e 5', () => {
    const r = { ...valoresIniciais(D), descricao: 'a'.repeat(101), classificacao: '101-55', tipoNaturezaJuridica: 921 };
    expect(validarRegistro(D, r, 'edit')).toEqual([
      'O campo Descrição deve ter no máximo 100 caracteres.',
      'O campo Classificação deve ter no máximo 5 caracteres.',
    ]);
  });

  it('NJ-D1 — o ente só aparece com "Entidade governamental" e é limpo ao trocar o tipo', () => {
    expect(visivelNo(ente, { tipoNaturezaJuridica: ENTIDADE_GOVERNAMENTAL })).toBe(true);
    expect(visivelNo(ente, { tipoNaturezaJuridica: 921 })).toBe(false);
    const r = { ...valoresIniciais(D), tipoNaturezaJuridica: ENTIDADE_GOVERNAMENTAL, idTipoEnteGovernamental: 2042 };
    expect(alterar(D, r, 'tipoNaturezaJuridica', 2047, 'edit').idTipoEnteGovernamental).toBeNull();
    expect(alterar(D, r, 'tipoNaturezaJuridica', ENTIDADE_GOVERNAMENTAL, 'edit').idTipoEnteGovernamental).toBe(2042);
  });

  it('DTO igual ao SalvarNaturezaJuridicaDto; lista com os rótulos do banco', () => {
    expect(paraBackend(D, { ...valoresIniciais(D), descricao: 'Órgão', classificacao: '101-5', tipoNaturezaJuridica: ENTIDADE_GOVERNAMENTAL, idTipoEnteGovernamental: 2042 }))
      .toEqual({ descricao: 'Órgão', classificacao: '101-5', tipoNaturezaJuridica: ENTIDADE_GOVERNAMENTAL, idTipoEnteGovernamental: 2042, ativo: true });
    expect(paraBackend(D, { ...valoresIniciais(D), descricao: 'X', tipoNaturezaJuridica: 921 }).classificacao).toBeNull();
    const colunas = new CadastroDinamicoConfig(D).getColunas();
    expect(colunas.map((c) => c.header)).toEqual(['Id', 'Descrição', 'Classificação', 'Tipo natureza', 'Tipo ente governamental', 'Ativo']);
    expect(colunas[3].renderCell!({ tipoNaturezaJuridica: 2047 } as any, 0 as any)).toBe('Outros');
  });
});
