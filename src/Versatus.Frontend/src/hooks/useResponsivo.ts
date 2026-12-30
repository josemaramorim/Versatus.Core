import { useMediaQuery, useTheme } from '@mui/material';

/** Como o menu lateral se comporta em cada largura (FR-01, FR-04 da spec_front_responsivo). */
export type ModoMenu = 'temporario' | 'recolhido' | 'expandido';

/** Larguras de corte do MUI (padrão do tema): sm 600, md 900, lg 1200. */
export interface CortesTela {
  sm: number;
  md: number;
  lg: number;
}

export const CORTES_PADRAO: CortesTela = { sm: 600, md: 900, lg: 1200 };

/** Abaixo de md: menu por cima do conteúdo; de md a lg: começa recolhido; lg ou mais: começa expandido. */
export function modoMenu(largura: number, cortes: CortesTela = CORTES_PADRAO): ModoMenu {
  if (largura < cortes.md) return 'temporario';
  if (largura < cortes.lg) return 'recolhido';
  return 'expandido';
}

/** Celular estreito (abaixo de sm): a barra de cima mostra só ícones (FR-05). */
export function telaEstreita(largura: number, cortes: CortesTela = CORTES_PADRAO): boolean {
  return largura < cortes.sm;
}

/** Faixa de tela atual, pelos breakpoints do tema. `noSsr` dá o valor certo já na primeira renderização. */
export function useResponsivo() {
  const theme = useTheme();
  const abaixoMd = useMediaQuery(theme.breakpoints.down('md'), { noSsr: true });
  const abaixoLg = useMediaQuery(theme.breakpoints.down('lg'), { noSsr: true });
  const abaixoSm = useMediaQuery(theme.breakpoints.down('sm'), { noSsr: true });
  const modo: ModoMenu = abaixoMd ? 'temporario' : abaixoLg ? 'recolhido' : 'expandido';
  return { modoMenu: modo, estreita: abaixoSm };
}
