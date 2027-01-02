// spec docs/spec_ftipocomissao.md v1.0 — TC-01..06, TR-02/03, TC-D2, TC-D6, TC-D7(tela), TC-D8.
import { describe, expect, it } from 'vitest';
import { MSG, temFiltro, validarTipoComissao, valorBinario } from './schema';
import { defaultValues, FILTROS_REGRA, regraVazia } from './types';
import { TipoComissaoCadastroConfig } from './TipoComissaoCadastroConfig';
import { CATALOGO_LOOKUP } from '../../../components/common/Lookup/catalogo';

const fontes = import.meta.glob(['./TipoComissaoForm.tsx', '../../../components/layout/AppShell.tsx'],
  { query: '?raw', import: 'default', eager: true }) as Record<string, string>;

const base = { ...defaultValues, descricao: 'Venda' };

describe('tipo de comissão', () => {
  it('novo: ativo e 100% na venda (TC-01)', () => {
    expect(defaultValues).toMatchObject({ ativo: true, percentualVenda: 100, percentualRecebimento: 0, percentualPedido: 0 });
    expect(validarTipoComissao(base)).toEqual([]);
  });

  it('descrição obrigatória (TC-05)', () => {
    expect(validarTipoComissao({ ...base, descricao: '  ' })).toEqual([MSG.descricaoObrigatoria]);
  });

  it('percentual fora de 0..100 (TC-02) e soma diferente de 100 (TC-03), com o pedido escondido (TC-06)', () => {
    expect(validarTipoComissao({ ...base, percentualVenda: 101 })).toEqual([MSG.valorForaFaixa]);
    expect(validarTipoComissao({ ...base, percentualVenda: -1, percentualRecebimento: 101 })).toEqual([MSG.valorForaFaixa]);
    expect(validarTipoComissao({ ...base, percentualVenda: 50, percentualRecebimento: 40 })).toEqual([MSG.soma]);
    expect(validarTipoComissao({ ...base, percentualVenda: 50, percentualRecebimento: 50, percentualPedido: 10 })).toEqual([MSG.soma]);
    expect(validarTipoComissao({ ...base, percentualVenda: 33.3333, percentualRecebimento: 33.3333, percentualPedido: 33.3334 })).toEqual([]);
    expect(validarTipoComissao({ ...base, percentualVenda: 0.1, percentualRecebimento: 99.9 })).toEqual([]);
  });

  it('valor binário de cada filtro e da soma; marcas de aplicação não contam (TR-03)', () => {
    for (const f of FILTROS_REGRA) expect(valorBinario({ ...regraVazia(), [f.campo]: true })).toBe(f.valor);
    expect(FILTROS_REGRA.map((f) => f.valor)).toEqual([2, 4, 8, 16, 32, 64, 128, 256, 512, 1024, 2048, 4096, 8192, 16384]);
    expect(valorBinario({ ...regraVazia(), usaComissionado: true, usaFabricante: true, assumirPercentual: true })).toBe(16386);
    expect(temFiltro({ ...regraVazia(), sairRegraComissao: true, utilizaPercentualPadrao: true })).toBe(false);
  });

  it('regra sem filtro não grava (TR-02)', () => {
    expect(validarTipoComissao({ ...base, regras: [regraVazia()] })).toEqual([MSG.filtroRegra]);
    expect(validarTipoComissao({ ...base, regras: [{ ...regraVazia(), usaGrupo: true }] })).toEqual([]);
  });

  it('a gravação leva o % no pedido, as regras com o valor binário e mostra o aviso do servidor (TC-D2, TC-D6, TC-08)', () => {
    const c = new TipoComissaoCadastroConfig();
    const corpo = c.mapFormToBackend({ ...base, percentualVenda: 90, percentualPedido: 10,
      regras: [{ ...regraVazia(), prioridade: 1, usaEstado: true, usaValor: true }] });
    expect(corpo).toMatchObject({ descricao: 'Venda', percentualVenda: 90, percentualRecebimento: 0, percentualPedido: 10 });
    expect(corpo.regras[0]).toMatchObject({ prioridade: 1, valorBinario: 160 });
    expect(c.getAvisoAposGravar({ aviso: 'x' })).toBe('x');
    expect(c.getAvisoAposGravar({ aviso: null })).toBeNull();
    expect(c.mapBackendToForm({ idTipoComissao: 3, descricao: 'V', percentualVenda: '50.0000', regras: [{ prioridade: 2, usaGrupo: true }] }))
      .toMatchObject({ percentualVenda: 50, percentualRecebimento: 0, regras: [{ prioridade: 2, usaGrupo: true, usaLinha: false }] });
  });

  it('a aba Tipo regra depende do contexto (CalculoComissao = Avançado) e o diálogo recusa sem filtro (TC-07, TR-02)', () => {
    const form = fontes['./TipoComissaoForm.tsx'];
    expect(form).toContain('{mostraRegras && <Tab label="Tipo regra"');
    expect(form).toContain('setMostraRegras(c.mostraRegras)');
    expect(form).toContain('if (!temFiltro(r))');
    expect(form).not.toContain("'percentualPedido', '% no pedido'"); // TC-D2: fica escondido
  });

  it('rota da rotina 97 e busca com botão Info (TC-D1, TC-D8)', () => {
    expect(fontes['../../../components/layout/AppShell.tsx']).toContain("'/acesso-global/tipocomissao': FTipoComissao");
    const e = CATALOGO_LOOKUP.tipoComissao as { cadastro?: { rota: string }; pendencia?: string };
    expect(e.cadastro?.rota).toBe('/acesso-global/tipocomissao');
    expect(e.pendencia).toBeUndefined();
  });
});
