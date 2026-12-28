import { describe, it, expect } from 'vitest';
import { MSG, primeiraMarcacaoInvalida, validarHistorico } from './schema';
import { camposDoProcesso, inserirMarcacao, trocarProcesso } from './edicao';
import { HistoricoPadraoCadastroConfig } from './HistoricoPadraoCadastroConfig';
import type { IProcessoHistorico } from './types';

// E5-T09b0a — docs/spec_fhistoricopadrao.md §6 (1 teste por regra, texto exato do servidor) e as regras de tela de
// §5.3 (UI-H01..H03) que não dependem de renderização.

const CAIXA = ['DataMovimento', 'Documento', 'Entidade', 'EntidadeRazao', 'EntidadeNomeRazao', 'CaixaBanco'];

const PROCESSOS: IProcessoHistorico[] = [
  { idProcesso: 0, descricao: 'Não informado', campos: [] },
  { idProcesso: 196, descricao: 'Lançamento caixa/banco', campos: CAIXA },
  { idProcesso: 723, descricao: 'Projeção de fluxo de caixa', campos: [] },
];

const dados = (parcial: Partial<{ descricao: string; ativo: boolean; idProcesso: number | null; textoPadrao: string | null }> = {}) => ({
  descricao: 'Debito em caixa',
  ativo: true,
  idProcesso: 196 as number | null,
  textoPadrao: 'Debito no caixa {CaixaBanco} em {DataMovimento}' as string | null,
  ...parcial,
});

describe('validarHistorico — regras de §6', () => {
  it('histórico válido passa', () => {
    expect(validarHistorico(dados(), CAIXA)).toEqual([]);
  });

  it('VAL-HP-01 — marcação que não é do processo, com o texto do legado', () => {
    expect(validarHistorico(dados({ textoPadrao: 'Pago {Numero}' }), CAIXA)).toEqual([
      'A propriedade {Numero} não é válida para a regra do Histórico Padrão.',
    ]);
  });

  it('VAL-HP-01 — sem diferenciar maiúsculas', () => {
    expect(primeiraMarcacaoInvalida(196, '{caixabanco} {ENTIDADE}', CAIXA)).toBeNull();
  });

  it('VAL-HP-01 — processo 0 ou nulo: qualquer marcação é inválida; sem marcação passa', () => {
    expect(primeiraMarcacaoInvalida(0, 'Pagamento a {Entidade}', CAIXA)).toBe('{Entidade}');
    expect(primeiraMarcacaoInvalida(null, 'Pagamento a {Entidade}', CAIXA)).toBe('{Entidade}');
    expect(primeiraMarcacaoInvalida(0, 'Sangria de caixa', [])).toBeNull();
    expect(primeiraMarcacaoInvalida(196, null, CAIXA)).toBeNull();
  });

  it('VAL-HP-01 — reporta só a primeira inválida; chaves vazias não são marcação', () => {
    expect(primeiraMarcacaoInvalida(196, '{Folha} {Competencia}', CAIXA)).toBe('{Folha}');
    expect(primeiraMarcacaoInvalida(196, 'texto {} vazio', CAIXA)).toBeNull();
  });

  it('VAL-HP-02 — descrição obrigatória (texto do legado, sem ponto)', () => {
    expect(validarHistorico(dados({ descricao: '  ' }), CAIXA)).toEqual(['O campo Descrição é obrigatório']);
  });

  it('VAL-HP-03 — descrição até 100 caracteres', () => {
    expect(validarHistorico(dados({ descricao: 'a'.repeat(101) }), CAIXA)).toEqual([MSG.descricaoTamanho]);
    expect(validarHistorico(dados({ descricao: 'a'.repeat(100) }), CAIXA)).toEqual([]);
  });
});

describe('regras de tela (§5.3)', () => {
  it('UI-H01 — trocar o processo limpa o texto; escolher o mesmo não', () => {
    const atual = dados();
    expect(trocarProcesso(atual, 130)).toMatchObject({ idProcesso: 130, textoPadrao: null });
    expect(trocarProcesso(atual, 196)).toBe(atual);
  });

  it('UI-H02 — campos do processo escolhido; sem processo ou sem classe, vazio', () => {
    expect(camposDoProcesso(PROCESSOS, 196)).toEqual(CAIXA);
    expect(camposDoProcesso(PROCESSOS, 723)).toEqual([]);
    expect(camposDoProcesso(PROCESSOS, null)).toEqual([]);
  });

  it('UI-H03 — insere {campo} no cursor, sem apagar a seleção, e o cursor fica depois da marcação', () => {
    expect(inserirMarcacao('Debito no caixa  em', 16, 'CaixaBanco')).toEqual({ texto: 'Debito no caixa {CaixaBanco} em', cursor: 28 });
    expect(inserirMarcacao(null, 0, 'Entidade')).toEqual({ texto: '{Entidade}', cursor: 10 });
    expect(inserirMarcacao('abc', 99, 'Documento')).toEqual({ texto: 'abc{Documento}', cursor: 14 });
    expect(inserirMarcacao('abc', 1, null)).toEqual({ texto: 'abc', cursor: 1 });
  });
});

describe('HistoricoPadraoCadastroConfig', () => {
  const config = new HistoricoPadraoCadastroConfig();

  it('grava o SalvarHistoricoPadraoDto com a descrição sem espaços nas pontas', () => {
    expect(
      config.mapFormToBackend({ idHistoricoPadrao: 5, descricao: ' Venda ', ativo: false, idProcesso: 130, textoPadrao: null }),
    ).toEqual({ descricao: 'Venda', ativo: false, idProcesso: 130, textoPadrao: null });
  });

  it('filtros da lista: texto, ativo e processo só quando numérico', () => {
    expect(config.getExtraListParams({ texto: ' caixa ', ativo: 'true', idProcesso: '196' })).toEqual({
      search: 'caixa',
      ativo: 'true',
      idProcesso: '196',
    });
    expect(config.getExtraListParams({ texto: '', ativo: '', idProcesso: 'abc' })).toEqual({});
  });

  it('lê o registro da API e usa o id do histórico', () => {
    const form = config.mapBackendToForm({ idHistoricoPadrao: 9, descricao: 'Revertido', ativo: true, idProcesso: 294, textoPadrao: 'x' });
    expect(form).toMatchObject({ idHistoricoPadrao: 9, idProcesso: 294, textoPadrao: 'x' });
    expect(config.getRecordId(form)).toBe(9);
  });
});
