// Formatação de exibição da tela do documento (pt-BR). Só apresentação: nenhum cálculo.

const moeda = new Intl.NumberFormat('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
const percentual = new Intl.NumberFormat('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 4 });

/** `2027-01-04T00:00:00` → `04/01/2027`; vazio → ''. */
export const formatarData = (valor: string | null | undefined): string => {
  if (!valor) return '';
  const [data] = valor.split('T');
  const partes = data.split('-');
  return partes.length === 3 ? `${partes[2]}/${partes[1]}/${partes[0]}` : valor;
};

/** 1234.5 → `1.234,50`; nulo → ''. */
export const formatarMoeda = (valor: number | null | undefined): string => (valor == null ? '' : moeda.format(valor));

/** 12.5 → `12,50`; nulo → ''. */
export const formatarPercentual = (valor: number | null | undefined): string => (valor == null ? '' : percentual.format(valor));
