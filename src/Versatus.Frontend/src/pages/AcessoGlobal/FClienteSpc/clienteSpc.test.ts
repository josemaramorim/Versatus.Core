import { describe, expect, it } from 'vitest';
import {
  MSG_CLIENTE_OBRIGATORIO,
  MSG_TIPO_OBRIGATORIO,
  TIPO_BAIXA,
  TIPO_CONSULTA,
  TIPO_REGISTRO,
  aplicarTipo,
  camposVisiveis,
  dataCurta,
  lancamentoVazio,
  paraBackend,
  validarIr,
  validarLancamento,
} from './clienteSpc';

// spec docs/spec_entidade_cliente_parte4.md v1.0 — tela Cliente SPC.

const hoje = '2026-12-31T00:00:00';

describe('Cliente SPC — OP-SPC-03: campos por tipo', () => {
  it('Consulta mostra só a restrição', () => expect(camposVisiveis(TIPO_CONSULTA)).toEqual({ restricao: true, conceito: false }));
  it('Baixa mostra só o conceito', () => expect(camposVisiveis(TIPO_BAIXA)).toEqual({ restricao: false, conceito: true }));
  it('Registro e sem tipo não mostram nenhum', () => {
    expect(camposVisiveis(TIPO_REGISTRO)).toEqual({ restricao: false, conceito: false });
    expect(camposVisiveis(null)).toEqual({ restricao: false, conceito: false });
  });
});

describe('Cliente SPC — OP-SPC-01/02: padrões e troca do tipo', () => {
  it('lançamento novo: meio Manual, sem restrição, data de hoje', () => {
    const l = lancamentoVazio(hoje);
    expect(l).toMatchObject({ tipoSpc: null, meioSpc: 570, restricao: false, idConceito: null, data: hoje });
  });
  it('Baixa usa o conceito sugerido pelo servidor (ConceitoBaixadoClienteSPC)', () => {
    const l = aplicarTipo({ ...lancamentoVazio(hoje), restricao: true }, TIPO_BAIXA, { data: hoje, meioSpc: 570, restricao: false, idConceito: 20 });
    expect(l).toMatchObject({ tipoSpc: TIPO_BAIXA, restricao: false, idConceito: 20 });
  });
  it('fora da Baixa zera o conceito', () => {
    const l = aplicarTipo({ ...lancamentoVazio(hoje), idConceito: 20 }, TIPO_CONSULTA, null);
    expect(l.idConceito).toBeNull();
  });
});

describe('Cliente SPC — VAL-SPC-01 e CL4-D3', () => {
  it('Ir sem cliente', () => {
    expect(validarIr(null)).toBe(MSG_CLIENTE_OBRIGATORIO);
    expect(validarIr(5)).toBeNull();
  });
  it('Confirmar sem tipo', () => {
    expect(validarLancamento(lancamentoVazio(hoje))).toBe(MSG_TIPO_OBRIGATORIO);
    expect(validarLancamento({ ...lancamentoVazio(hoje), tipoSpc: TIPO_REGISTRO })).toBeNull();
  });
});

describe('Cliente SPC — CL4-D2: corpo do POST', () => {
  it('manda só tipo, restrição (Consulta), conceito (Baixa) e observação', () => {
    expect(paraBackend(9, { ...lancamentoVazio(hoje), tipoSpc: TIPO_REGISTRO, restricao: true, idConceito: 3, observacao: ' ' }))
      .toEqual({ idCliente: 9, tipoSpc: TIPO_REGISTRO, restricao: false, idConceito: null, observacao: null });
    expect(paraBackend(9, { ...lancamentoVazio(hoje), tipoSpc: TIPO_CONSULTA, restricao: true, observacao: 'x' }))
      .toEqual({ idCliente: 9, tipoSpc: TIPO_CONSULTA, restricao: true, idConceito: null, observacao: 'x' });
    expect(paraBackend(9, { ...lancamentoVazio(hoje), tipoSpc: TIPO_BAIXA, idConceito: 3 }).idConceito).toBe(3);
  });
  it('data curta', () => expect(dataCurta('2026-06-01T00:00:00')).toBe('01/06/2026'));
});

describe('Cliente SPC — Regra 20 e rota', () => {
  const pagina = Object.values(import.meta.glob('./index.tsx', { query: '?raw', import: 'default', eager: true }) as Record<string, string>)[0];
  it('cliente e conceito usam o Lookup do catálogo', () => {
    expect(pagina).toContain('<Lookup tipo="cliente"');
    expect(pagina).toContain('<Lookup tipo="clienteConceito"');
    expect(pagina).not.toMatch(/<Autocomplete\b/);
  });
  it('o tipo vem do banco (grupo 565)', () => expect(pagina).toContain('useEnumOptions(GRUPO_TIPO_SPC)'));
  it('a rotina 162 está no AppShell', () => {
    const shell = Object.values(
      import.meta.glob('../../../components/layout/AppShell.tsx', { query: '?raw', import: 'default', eager: true }) as Record<string, string>,
    )[0];
    expect(shell).toContain("'/acesso-global/clientespc': FClienteSpc");
  });
});
