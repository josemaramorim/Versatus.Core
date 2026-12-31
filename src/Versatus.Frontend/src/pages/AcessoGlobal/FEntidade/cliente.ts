// Papel Cliente, parte 1 — docs/spec_entidade_cliente_parte1.md v1.0 (PX-26 / RV-31); parte 2 (listas) em clienteListas.ts.
import { listasDoBackend, listasParaBackend, type IClienteListas } from './clienteListas';

/** Grupos do GLOTIPOENUMERADO (Regra 19): a lista vem do banco e o servidor confere o código. */
export const GRUPO_TIPO_FRETE = 18;
export const GRUPO_DIA_SEMANA = 163;
export const GRUPO_IMOVEL = 543;

/** Disponibilidade da condição de pagamento aceita no cliente (CL-07): Recebimento e Ambas. */
export const DISPONIBILIDADE_RECEBIMENTO = 57;
export const DISPONIBILIDADE_AMBAS = 101;

/** Campos do papel Cliente no formulário: o que o servidor devolve em `GET api/Entidade/{id}/cliente`. */
export interface IClienteForm extends IClienteListas {
  existe: boolean;
  idCategoria: number | null;
  idClienteConceito: number | null;
  codigoAlternativo: string;
  inscricaoProdutor: string;
  ativo: boolean;
  // 1 Informação
  idAreaVenda: number | null;
  idRotaVenda: number | null;
  idRotaEntrega: number | null;
  idComissionado: number | null;
  idProjetos: number | null;
  idCondicaoPagamento: number | null;
  idMeioPublicidade: number | null;
  idTipoFrete: number | null;
  enviarCNDNFe: boolean;
  obrigatorioReceberPedidoCompraB2B: boolean;
  // 2 Financeiro
  idPortador: number | null;
  idRotaCobranca: number | null;
  idDiaSemanaCobranca: number | null;
  horaCobranca: string;
  itemFinanceiroPadrao: boolean;
  idImovel: number | null;
  valorAluguel: number | null;
  tipoOutraReceita: string;
  valorOutraReceita: number | null;
  // 6 Profissional
  localTrabalho: string;
  telefoneTrabalho: string;
  profissao: string;
  dataAdmissao: string;
  rendaMensal: number | null;
  // Estado da tela
  filialEditavel: boolean;
  avisoFilial: string | null;
  conceitoTravado: boolean;
  usaProjeto: boolean;
  /** Parte 3 (VAL-CF-03): filiais do usuário logado e o código dele, para a mensagem. */
  filiaisUsuario: number[];
  idUsuarioLogado: number;
  // 8 Complemento
  idUsuarioInclusao: number | null;
  dataInclusao: string | null;
  horaInclusao: string | null;
  idUsuarioAlteracao: number | null;
  dataAlteracao: string | null;
  horaAlteracao: string | null;
}

const num = (v: unknown): number | null => (v === null || v === undefined || v === '' ? null : Number(v));
const txt = (v: unknown): string => (v === null || v === undefined ? '' : String(v));
/** `2026-12-30T10:20:00` → `2026-12-30`. */
const soData = (v: unknown): string => txt(v).slice(0, 10);
/** `1900-01-01T08:30:00` → `08:30`. */
const soHora = (v: unknown): string => {
  const m = /T(\d{2}:\d{2})/.exec(txt(v));
  return m ? m[1] : '';
};

/** Resposta do servidor → formulário. */
export const clienteDoBackend = (d: any): IClienteForm => ({
  existe: !!d?.existe,
  idCategoria: num(d?.idCategoria),
  idClienteConceito: num(d?.idClienteConceito),
  codigoAlternativo: txt(d?.codigoAlternativo),
  inscricaoProdutor: txt(d?.inscricaoProdutor),
  ativo: d?.ativo ?? true,
  idAreaVenda: num(d?.idAreaVenda),
  idRotaVenda: num(d?.idRotaVenda),
  idRotaEntrega: num(d?.idRotaEntrega),
  idComissionado: num(d?.idComissionado),
  idProjetos: num(d?.idProjetos),
  idCondicaoPagamento: num(d?.idCondicaoPagamento),
  idMeioPublicidade: num(d?.idMeioPublicidade),
  idTipoFrete: num(d?.idTipoFrete),
  enviarCNDNFe: !!d?.enviarCNDNFe,
  obrigatorioReceberPedidoCompraB2B: !!d?.obrigatorioReceberPedidoCompraB2B,
  idPortador: num(d?.idPortador),
  idRotaCobranca: num(d?.idRotaCobranca),
  idDiaSemanaCobranca: num(d?.idDiaSemanaCobranca),
  horaCobranca: soHora(d?.horaCobranca),
  itemFinanceiroPadrao: d?.itemFinanceiroPadrao ?? true,
  idImovel: num(d?.idImovel),
  valorAluguel: num(d?.valorAluguel),
  tipoOutraReceita: txt(d?.tipoOutraReceita),
  valorOutraReceita: num(d?.valorOutraReceita),
  localTrabalho: txt(d?.localTrabalho),
  telefoneTrabalho: txt(d?.telefoneTrabalho),
  profissao: txt(d?.profissao),
  dataAdmissao: soData(d?.dataAdmissao),
  rendaMensal: num(d?.rendaMensal),
  filialEditavel: d?.filialEditavel ?? true,
  avisoFilial: d?.avisoFilial ?? null,
  conceitoTravado: !!d?.conceitoTravado,
  usaProjeto: !!d?.usaProjeto,
  filiaisUsuario: (d?.filiaisUsuario ?? []).map(Number),
  idUsuarioLogado: Number(d?.idUsuarioLogado ?? 0),
  idUsuarioInclusao: num(d?.idUsuarioInclusao),
  dataInclusao: d?.dataInclusao ?? null,
  horaInclusao: d?.horaInclusao ?? null,
  idUsuarioAlteracao: num(d?.idUsuarioAlteracao),
  dataAlteracao: d?.dataAlteracao ?? null,
  horaAlteracao: d?.horaAlteracao ?? null,
  ...listasDoBackend(d),
});

/**
 * Formulário → `SalvarClienteDto`. O comissionado não vai (CL-D8: só leitura). A hora de cobrança vai na data base do
 * SQL (01/01/1900), porque o banco de dev não tem nenhuma hora gravada para conferir a do legado (RV-60).
 */
export const clienteParaBackend = (c: IClienteForm) => ({
  idCategoria: c.idCategoria,
  idClienteConceito: c.idClienteConceito,
  codigoAlternativo: c.codigoAlternativo || null,
  inscricaoProdutor: c.inscricaoProdutor || null,
  ativo: c.ativo,
  idAreaVenda: c.idAreaVenda,
  idRotaVenda: c.idRotaVenda,
  idRotaEntrega: c.idRotaEntrega,
  idProjetos: c.idProjetos,
  idCondicaoPagamento: c.idCondicaoPagamento,
  idMeioPublicidade: c.idMeioPublicidade,
  idTipoFrete: c.idTipoFrete,
  enviarCNDNFe: c.enviarCNDNFe,
  obrigatorioReceberPedidoCompraB2B: c.obrigatorioReceberPedidoCompraB2B,
  idPortador: c.idPortador,
  idRotaCobranca: c.idRotaCobranca,
  idDiaSemanaCobranca: c.idDiaSemanaCobranca,
  horaCobranca: c.horaCobranca ? `1900-01-01T${c.horaCobranca}:00` : null,
  itemFinanceiroPadrao: c.itemFinanceiroPadrao,
  idImovel: c.idImovel,
  valorAluguel: c.valorAluguel,
  tipoOutraReceita: c.tipoOutraReceita || null,
  valorOutraReceita: c.valorOutraReceita,
  localTrabalho: c.localTrabalho || null,
  telefoneTrabalho: c.telefoneTrabalho || null,
  profissao: c.profissao || null,
  dataAdmissao: c.dataAdmissao || null,
  rendaMensal: c.rendaMensal,
  ...listasParaBackend(c),
  // Parte 3 (CL3-D4): a grade só vale para um cliente já gravado; no cliente novo o servidor cria a filial logada.
  filiais: c.existe ? listasParaBackend(c).filiais : null,
});

export interface IRotas {
  idRotaVenda: number | null;
  idRotaEntrega: number | null;
  idRotaCobranca: number | null;
}

/**
 * CL-06 (legado SetRotaVendaDefault / SetRotaCobrancaDefault): ao trocar a rota de venda, a de entrega e a de cobrança
 * vazias recebem a de venda; ao trocar a de cobrança, a de venda e a de entrega vazias recebem a de cobrança. Rota já
 * preenchida não muda. O servidor aplica a mesma regra ao gravar.
 */
export const rotasAoTrocar = (campo: 'idRotaVenda' | 'idRotaCobranca', valor: number | null, atual: IRotas): IRotas => {
  const r: IRotas = { ...atual, [campo]: valor };
  if (valor === null) return r;
  if (campo === 'idRotaVenda') {
    r.idRotaEntrega ??= valor;
    r.idRotaCobranca ??= valor;
  } else {
    r.idRotaVenda ??= valor;
    r.idRotaEntrega ??= valor;
  }
  return r;
};

/** Campos gravados na linha da filial logada (GLOCLIENTEFILIAL): ficam só leitura quando `filialEditavel` é falso (CL-D3). */
export const CAMPOS_FILIAL = ['idAreaVenda', 'idRotaVenda', 'idRotaEntrega', 'idProjetos', 'idPortador', 'idRotaCobranca'] as const;

/** CL-03 (PAR-04): conceito travado; CL-D3: campo da filial sem a linha da filial logada; e o modo consulta. */
export const campoBloqueado = (campo: keyof IClienteForm, c: IClienteForm | undefined, isBrowse: boolean): boolean => {
  if (isBrowse) return true;
  if (!c) return false;
  if (campo === 'idComissionado') return true; // CL-D8
  if (campo === 'idClienteConceito') return c.conceitoTravado;
  return !c.filialEditavel && (CAMPOS_FILIAL as readonly string[]).includes(campo);
};

/** CL-08 (PAR-58): o projeto só aparece com o parâmetro UsaProjeto ligado. */
export const mostraProjeto = (c: IClienteForm | undefined): boolean => !!c?.usaProjeto;

/** CL-09: o Complemento (auditoria) só tem conteúdo para um cliente já gravado. */
export const mostraComplemento = (c: IClienteForm | undefined): boolean => !!c?.existe;
