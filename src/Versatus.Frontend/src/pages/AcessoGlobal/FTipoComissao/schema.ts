import { FILTROS_REGRA, type IRegraComissao, type ITipoComissaoForm } from './types';

// Regras do tipo de comissão — docs/spec_ftipocomissao.md §3. O servidor repete todas (TipoComissaoService), com os
// mesmos textos; aqui a tela confere antes de gravar.

export const MSG = {
  descricaoObrigatoria: 'O campo Descrição é obrigatório', // TC-05
  valorForaFaixa: 'Valor inválido.\r\nValor fora da faixa permitida.', // TC-02
  soma: 'A soma dos percentuais deve ser igual a 100%.', // TC-03
  filtroRegra: 'Deve ser marcado opção do filtro da regra de comissão.', // TR-02
} as const;

/** TR-03: soma dos valores do enum RegraComissao das marcas de filtro ligadas. */
export const valorBinario = (r: Partial<IRegraComissao>) =>
  FILTROS_REGRA.reduce((t, f) => (r[f.campo] ? t + f.valor : t), 0);

/** TR-02 (ValidarFiltroRegraComissao). */
export const temFiltro = (r: Partial<IRegraComissao>) => valorBinario(r) > 0;

/** Soma em centésimos de milésimo (4 casas do banco), sem erro de ponto flutuante. */
const soma4 = (...v: number[]) => v.reduce((t, x) => t + Math.round((Number(x) || 0) * 10000), 0);

export function validarTipoComissao(d: Pick<ITipoComissaoForm,
  'descricao' | 'percentualVenda' | 'percentualRecebimento' | 'percentualPedido' | 'regras'>): string[] {
  const m: string[] = [];
  if (!d.descricao?.trim()) m.push(MSG.descricaoObrigatoria);
  const valores = [d.percentualVenda, d.percentualRecebimento, d.percentualPedido].map((v) => Number(v) || 0);
  if (valores.some((v) => v < 0 || v > 100)) m.push(MSG.valorForaFaixa);
  else if (soma4(...valores) !== 100 * 10000) m.push(MSG.soma);
  if (d.regras.some((r) => !temFiltro(r))) m.push(MSG.filtroRegra);
  return m;
}
