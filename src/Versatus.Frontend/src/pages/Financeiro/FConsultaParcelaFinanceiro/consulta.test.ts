import { describe, expect, it } from 'vitest';
import { PAGAR_RECEBER } from '../FDocumento/types';
import { MSG_SEM_RESULTADO, filtrosPadrao, infoParcela, paraParametros } from './consulta';

// docs/spec_fconsultaparcelafinanceiro.md §6 (E4-T09b).

describe('FConsultaParcelaFinanceiro — consulta', () => {
  it('UI-P01: filtros padrão com ação Receber e situação "Todos"', () => {
    const f = filtrosPadrao();
    expect(f.pagarReceber).toBe(PAGAR_RECEBER.Receber);
    expect(f.idSituacao).toBe(0);
    expect(f.idEntidade).toBeNull();
  });

  it('UI-P03: mensagem do legado quando não há resultado', () => {
    expect(MSG_SEM_RESULTADO).toBe('Nenhum registro encontrado para este filtro.');
  });

  it('UI-P05: informação da parcela no formato do legado', () => {
    expect(infoParcela({ idDocumento: 12, numeroParcela: 3, numeroDocumento: 'NF-45' })).toBe('12 - 3 (NF-45)');
    expect(infoParcela({ idDocumento: 12, numeroParcela: 1, numeroDocumento: null })).toBe('12 - 1 ()');
  });

  it('parâmetros: só a ação e a página quando os filtros estão vazios ("Todos" não filtra)', () => {
    const p = paraParametros(filtrosPadrao(), 1, 25);
    expect(p.toString()).toBe(`page=1&limit=25&pagarReceber=${PAGAR_RECEBER.Receber}`);
  });

  it('parâmetros: situação, entidade, datas e número sem espaços', () => {
    const p = paraParametros(
      {
        ...filtrosPadrao(),
        idSituacao: 84,
        idEntidade: 7,
        vencimentoDe: '2026-01-01',
        vencimentoAte: '2026-01-31',
        emissaoDe: '2025-12-01',
        emissaoAte: '2025-12-31',
        numeroDocumento: '  NF-45 ',
      },
      2,
      10,
    );
    expect(p.get('idSituacao')).toBe('84');
    expect(p.get('idEntidade')).toBe('7');
    expect(p.get('vencimentoDe')).toBe('2026-01-01');
    expect(p.get('vencimentoAte')).toBe('2026-01-31');
    expect(p.get('emissaoDe')).toBe('2025-12-01');
    expect(p.get('emissaoAte')).toBe('2025-12-31');
    expect(p.get('numeroDocumento')).toBe('NF-45');
    expect(p.get('page')).toBe('2');
  });

  it('parâmetros: número só com espaços não filtra', () => {
    expect(paraParametros({ ...filtrosPadrao(), numeroDocumento: '   ' }, 1, 25).has('numeroDocumento')).toBe(false);
  });
});
