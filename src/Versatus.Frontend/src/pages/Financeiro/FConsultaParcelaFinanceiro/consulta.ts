import { buildApiEndpoint, getApiHeaders } from '../../../config/api';
import { PAGAR_RECEBER } from '../FDocumento/types';

// Pesquisa parcela doc. financeiro — docs/spec_fconsultaparcelafinanceiro.md (E4-T09b). IDs UI-Pxx: spec §6.

export const MSG_SEM_RESULTADO = 'Nenhum registro encontrado para este filtro.'; // FConsultaParcelaFinanceiro.Filtrar (UI-P03)

/** `DocumentoParcelaListaDto`. */
export interface IParcelaLinha {
  idDocumentoParcela: number;
  idFilial: number;
  idDocumento: number;
  numeroDocumento: string | null;
  idEntidade: number;
  pagarReceber: number;
  numeroParcela: number;
  idSituacao: number;
  idPortador: number;
  dataVencimento: string;
  valor: number;
  valorLiquidado: number | null;
  valorCancelado: number | null;
  boleto: boolean;
  complemento: string | null;
  valorPendente: number;
  siglaTipoDocumento: string | null;
  nomeEntidade: string | null;
}

export interface IFiltrosParcela {
  pagarReceber: number;
  /** 0 = "Todos". */
  idSituacao: number;
  idEntidade: number | null;
  vencimentoDe: string;
  vencimentoAte: string;
  emissaoDe: string;
  emissaoAte: string;
  numeroDocumento: string;
}

/** LimparControles: ação padrão = Receber enquanto o parâmetro de Perfil não existe (UI-P01); situação "Todos". */
export const filtrosPadrao = (): IFiltrosParcela => ({
  pagarReceber: PAGAR_RECEBER.Receber,
  idSituacao: 0,
  idEntidade: null,
  vencimentoDe: '',
  vencimentoAte: '',
  emissaoDe: '',
  emissaoAte: '',
  numeroDocumento: '',
});

/** Filtros → query do `GET /parcela/paginado` (SelecaoDocumento.AdicionarFiltros). */
export const paraParametros = (f: IFiltrosParcela, page: number, limit: number): URLSearchParams => {
  const p = new URLSearchParams({ page: String(page), limit: String(limit), pagarReceber: String(f.pagarReceber) });
  if (f.idSituacao > 0) p.set('idSituacao', String(f.idSituacao));
  if (f.idEntidade) p.set('idEntidade', String(f.idEntidade));
  if (f.vencimentoDe) p.set('vencimentoDe', f.vencimentoDe);
  if (f.vencimentoAte) p.set('vencimentoAte', f.vencimentoAte);
  if (f.emissaoDe) p.set('emissaoDe', f.emissaoDe);
  if (f.emissaoAte) p.set('emissaoAte', f.emissaoAte);
  if (f.numeroDocumento.trim()) p.set('numeroDocumento', f.numeroDocumento.trim());
  return p;
};

/** SelecaoDocumento.InfoParcela (1043-1060): `"{IdDocumento} - {NumeroParcela} ({NumeroDocumento})"` (UI-P05). */
export const infoParcela = (l: Pick<IParcelaLinha, 'idDocumento' | 'numeroParcela' | 'numeroDocumento'>): string =>
  `${l.idDocumento} - ${l.numeroParcela} (${l.numeroDocumento ?? ''})`;

export interface IPaginaParcelas {
  items: IParcelaLinha[];
  total: number;
}

export const buscarParcelas = async (f: IFiltrosParcela, page: number, limit: number): Promise<IPaginaParcelas> => {
  const r = await fetch(buildApiEndpoint(`/api/financeiro/parcela/paginado?${paraParametros(f, page, limit).toString()}`), {
    headers: getApiHeaders(),
  });
  if (!r.ok) throw new Error('Não foi possível pesquisar as parcelas.');
  const dados = await r.json();
  return { items: dados?.items ?? [], total: dados?.total ?? 0 };
};
