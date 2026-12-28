import { describe, it, expect } from 'vitest';
import { tipoPessoaPadrao, ehClienteConsumidor } from './parametrosEntidade';
import { EntidadeCadastroConfig } from './EntidadeCadastroConfig';

// docs/spec_entidade_parametros.md — EP-03, EP-04, EP-07 e o aviso do EP-01.
describe('EP-03 TipoPessoaPadraoEntidade', () => {
  it('sem valor: Física (2)', () => {
    expect(tipoPessoaPadrao(null)).toBe(2);
    expect(tipoPessoaPadrao('')).toBe(2);
  });
  it('Física: 2', () => {
    expect(tipoPessoaPadrao('Fisica')).toBe(2);
    expect(tipoPessoaPadrao('Física')).toBe(2);
    expect(tipoPessoaPadrao('2')).toBe(2);
  });
  it('Jurídica: 3', () => {
    expect(tipoPessoaPadrao('Juridica')).toBe(3);
    expect(tipoPessoaPadrao('Jurídica')).toBe(3);
    expect(tipoPessoaPadrao('3')).toBe(3);
  });
});

describe('EP-04 ClienteConsumidor', () => {
  it('sem valor: nenhuma entidade é o consumidor', () => {
    expect(ehClienteConsumidor(null, 9)).toBe(false);
    expect(ehClienteConsumidor('', 9)).toBe(false);
    expect(ehClienteConsumidor('0', 0)).toBe(false);
  });
  it('com valor: só a entidade do parâmetro', () => {
    expect(ehClienteConsumidor('9', 9)).toBe(true);
    expect(ehClienteConsumidor('9', '9')).toBe(true);
    expect(ehClienteConsumidor('9', 10)).toBe(false);
  });
});

describe('EP-07 Tipo Específico fora da tela', () => {
  const fontes = import.meta.glob('./**/*.{ts,tsx}', { query: '?raw', import: 'default', eager: true }) as Record<string, string>;
  it('nenhum arquivo da Entidade usa o campo inventado tipoEspecificoEntidade', () => {
    const usam = Object.entries(fontes)
      .filter(([p]) => !p.endsWith('parametrosEntidade.test.ts'))
      .filter(([, t]) => t.includes('tipoEspecificoEntidade'))
      .map(([p]) => p);
    expect(usam).toEqual([]);
  });
});

describe('EP-01 aviso do CPF/CNPJ duplicado depois de gravar', () => {
  const cfg = new EntidadeCadastroConfig();
  it('só o aviso do duplicado', () => {
    expect(cfg.getAvisoAposGravar({ avisoBloqueioCpfCnpj: 'CPF já informado' })).toBe('CPF já informado');
  });
  it('os dois avisos juntos', () => {
    expect(cfg.getAvisoAposGravar({ mensagemValidacaoCpfCnpj: 'A', avisoBloqueioCpfCnpj: 'B' })).toBe('A\r\nB');
  });
  it('sem aviso', () => {
    expect(cfg.getAvisoAposGravar({})).toBeNull();
  });
});
