import { z } from 'zod';
import { buildApiEndpoint, getApiHeaders } from '../../../config/api';
import type { IItemFinanceiroEdicao } from './edicao';
import { SITUACAO_DOCUMENTO } from './types';
import type { IDocumentoForm, IDocumentoParcela } from './types';

// Ações do documento aberto — docs/spec_fdocumento.md §5.5 (E4-T09a3).
// Cancelar espelha FCancelaDocumentoFinanceiro; Manutenção espelha FDocumentoManutencao. O servidor repete as travas.

export const MSG_ACOES = {
  // FCancelaDocumentoFinanceiro / FDocumentoManutencao — LangStringItemId 1
  situacao: "Deve ser selecionado somente documento com situação 'Aberto' ou 'Liquidado parcial'",
  // FCancelaDocumentoFinanceiro — itens 2, 3, 4, 6 e a linha 148
  jaCancelado: 'Este documento já foi cancelado.',
  confirmarCancelamento:
    'Este processo após executar o cancelamento da(s) parcela(s) não tem como ser refeito.\r\n' +
    'Confirma o cancelamento da(s) parcela(s) selecionada(s) do documento financeiro?',
  motivo: 'Deve ser informado o motivo do cancelamento.', // CAN-02
  dataMovimento: 'Deve ser informado a data do movimento do cancelamento.', // CAN-01
  parcelas: 'Deve ser selecionado a(s) parcela(s) a ser(em) cancelada(s).', // CAN-03
  // GlobalUtil.EmitirMensagemValidacaoData — aviso, não bloqueia
  dataFutura: "A data de {0} '{1}' informada está MAIOR que a data atual ({2}) do sistema.",
  // FCancelaDocumentoFinanceiro.CarregarParcelas (253-266)
  boletoCabecalho:
    'O processo de cancelamento de documento financeiro encontrou parcela(s) com boleto ou arquivo de remessa gerado(s).\r\n' +
    'Portanto, conforme o caso é preciso cancelar manualmente na instituição financeira ou entrar em contato com o cliente.',
  // FDocumentoManutencao.binderControlParcela_BeforeBizObjectUpdate (121-122)
  boletoNaoVolta:
    'NÃO é permitido marcar novamente o boleto, pois as informações referentes ao boleto já foram limpadas.\r\n' +
    'Caso queira restaurar as informações do boleto, cancelar e refazer novamente o processo de manutenção do documento.',
} as const;

const formatar = (modelo: string, ...valores: (string | number)[]) =>
  valores.reduce<string>((texto, valor, i) => texto.replace(`{${i}}`, String(valor)), modelo);

/** `yyyy-mm-dd[Thh:mm]` → `dd/mm/yyyy`. */
export const dataCurta = (data: string | null | undefined): string => {
  if (!data) return '';
  const [a, m, d] = data.slice(0, 10).split('-');
  return `${d}/${m}/${a}`;
};

const arredondar2 = (valor: number) => Math.sign(valor) * Math.round(Math.abs(valor) * 100 + Number.EPSILON) / 100;

/** CALC-E4-02 — Documento.ValorPendente: parcelado − liquidado − cancelado − revertido, em 2 casas. */
export const pendenteDocumento = (doc: IDocumentoForm): number =>
  arredondar2((doc.valorParcelado ?? 0) - (doc.valorLiquidado ?? 0) - (doc.valorCancelado ?? 0) - (doc.valorRevertido ?? 0));

/** CALC-E4-13 — DocumentoParcela.ValorPendente. */
export const pendenteParcela = (p: IDocumentoParcela): number =>
  arredondar2(p.valor - (p.valorLiquidado ?? 0) - (p.valorCancelado ?? 0));

const abertaOuParcial = (situacao: number | null | undefined) =>
  situacao === SITUACAO_DOCUMENTO.Aberto || situacao === SITUACAO_DOCUMENTO.LiquidadoParcial;

/** FCancelaDocumentoFinanceiro.ValidarDocumento (169-190): o motivo de não poder cancelar, ou null. */
export const motivoNaoCancelar = (doc: IDocumentoForm): string | null => {
  if (!abertaOuParcial(doc.idSituacao)) return MSG_ACOES.situacao;
  return pendenteDocumento(doc) > 0 ? null : MSG_ACOES.jaCancelado;
};

/** FDocumentoManutencao.ValidarDocumento (418-429). */
export const motivoNaoManter = (doc: IDocumentoForm): string | null =>
  abertaOuParcial(doc.idSituacao) ? null : MSG_ACOES.situacao;

/** CarregarParcelas (233-244) / binderControl_BinderEnableChanging (99-106): só Aberta ou Liquidada parcial. */
export const parcelaEditavel = (p: IDocumentoParcela): boolean => abertaOuParcial(p.idSituacao);

export const parcelasCancelaveis = (doc: IDocumentoForm): IDocumentoParcela[] => doc.parcelas.filter(parcelaEditavel);

// ---- Cancelamento ------------------------------------------------------------------------------------

export interface ICancelamento {
  dataMovimento: string;
  motivo: string;
  parcelas: number[];
}

/** ValidarCancelamento (129-156): data, motivo e parcelas, nessa ordem; o legado para na primeira. */
export const cancelamentoSchema = z.custom<ICancelamento>().superRefine((c, ctx) => {
  const erro = (path: string, message: string) => ctx.addIssue({ code: 'custom', path: [path], message });
  if (!c.dataMovimento) return erro('dataMovimento', MSG_ACOES.dataMovimento);
  if (!c.motivo) return erro('motivo', MSG_ACOES.motivo); // String.IsNullOrEmpty — sem trim, como o legado
  if (c.parcelas.length === 0) return erro('parcelas', MSG_ACOES.parcelas);
});

/** EmitirMensagemValidacaoData — aviso quando a data passa da data do sistema; null se não passa. */
export const avisoDataFutura = (tipo: string, data: string, hoje: string): string | null =>
  data && data > hoje ? formatar(MSG_ACOES.dataFutura, tipo, dataCurta(data), dataCurta(hoje)) : null;

/**
 * DocumentoParcela.GetInfoBoletoRemessa (2037-2061) e o aviso de CarregarParcelas: parcelas canceláveis com
 * remessa ou nosso número. Devolve null quando não há nenhuma.
 */
export const avisoBoletoRemessa = (doc: IDocumentoForm, nomeEntidade: string): string | null => {
  const nome = nomeEntidade.length > 30 ? nomeEntidade.slice(0, 30) : nomeEntidade;
  const comRemessa: string[] = [];
  const semRemessa: string[] = [];
  for (const p of parcelasCancelaveis(doc)) {
    const remessa = p.boleto?.nomeArquivoRemessa;
    const nosso = p.boleto?.nossoNumero;
    if (!remessa && !nosso) continue;
    const linha = `     Documento : ${doc.numeroDocumento}-${p.numeroParcela}(${doc.idDocumento}) - ${doc.idEntidade}-${nome}.`;
    if (remessa) comRemessa.push(`${linha} Remesssa gerada em: ${dataCurta(p.boleto.dataArquivoRemessa)}`);
    else semRemessa.push(`${linha} Nosso número: ${p.boleto.nossoNumeroFormatado ?? nosso}`);
  }
  if (comRemessa.length === 0 && semRemessa.length === 0) return null;

  const partes = [MSG_ACOES.boletoCabecalho, ''];
  if (comRemessa.length > 0) partes.push('Boleto(s) COM remessa:', ...comRemessa, '');
  if (semRemessa.length > 0) partes.push('Boleto(s) SEM remessa:', ...semRemessa);
  return partes.join('\r\n');
};

// ---- Manutenção --------------------------------------------------------------------------------------

/** `ParcelaManutencaoDto`. */
export interface IParcelaManutencao {
  idDocumentoParcela: number;
  boleto: boolean;
  remessa: boolean;
  idPortador: number;
  idFormaCobranca: number;
  idBanco: number | null;
  numeroAgencia: string | null;
  digitoAgencia: string | null;
  contaCorrente: string | null;
  digitoConta: string | null;
  favorecido: string | null;
  tipoConta: string | null;
  cpfCnpjFavorecido: string | null;
  complemento: string | null;
  aVista: boolean | null;
}

/** `ManutencaoDocumentoDto`. `itensFinanceiros` null = não mexer; `parcelas` = só as editadas. */
export interface IManutencao {
  numeroDocumento: string;
  numeroCedente: string;
  historico: string;
  parcelas: IParcelaManutencao[] | null;
  itensFinanceiros: IItemFinanceiroEdicao[] | null;
  alterarRateio: boolean;
}

export const parcelaParaManutencao = (p: IDocumentoParcela): IParcelaManutencao => ({
  idDocumentoParcela: p.idDocumentoParcela,
  boleto: Boolean(p.boleto?.boleto),
  remessa: Boolean(p.boleto?.remessa),
  idPortador: p.idPortador,
  idFormaCobranca: p.idFormaCobranca,
  idBanco: p.idBanco ?? null,
  numeroAgencia: p.numeroAgencia ?? null,
  digitoAgencia: p.digitoAgencia ?? null,
  contaCorrente: p.contaCorrente ?? null,
  digitoConta: p.digitoConta ?? null,
  favorecido: p.favorecido ?? null,
  tipoConta: p.tipoConta ?? null,
  cpfCnpjFavorecido: p.cpfCnpjFavorecido ?? null,
  complemento: p.complemento ?? null,
  aVista: p.aVista ?? null,
});

/**
 * BeforeBizObjectUpdate (112-130): marcar o boleto de uma parcela que está sem boleto é recusado — os dados já
 * foram limpos. Desmarcar sempre pode. Devolve a mensagem da recusa, ou null.
 */
export const recusaMarcarBoleto = (atual: boolean, novo: boolean): string | null =>
  !atual && novo ? MSG_ACOES.boletoNaoVolta : null;

/** Monta o corpo da manutenção: só as parcelas alteradas; itens só se a lista mudou. */
export const corpoManutencao = (
  base: { numeroDocumento: string; numeroCedente: string; historico: string },
  parcelasOriginais: IParcelaManutencao[],
  parcelas: IParcelaManutencao[],
  itensOriginais: IItemFinanceiroEdicao[],
  itens: IItemFinanceiroEdicao[],
): IManutencao => {
  const alteradas = parcelas.filter((p) => {
    const original = parcelasOriginais.find((o) => o.idDocumentoParcela === p.idDocumentoParcela);
    return !original || JSON.stringify(original) !== JSON.stringify(p);
  });
  const itensMudaram = JSON.stringify(itensOriginais) !== JSON.stringify(itens);
  return {
    ...base,
    parcelas: alteradas.length > 0 ? alteradas : null,
    itensFinanceiros: itensMudaram ? itens : null,
    alterarRateio: false,
  };
};

// ---- API ---------------------------------------------------------------------------------------------

export type RespostaAcao = { ok: true } | { ok: false; mensagem: string };

const enviar = async (metodo: 'POST' | 'PUT', rota: string, corpo: unknown): Promise<RespostaAcao> => {
  try {
    const resposta = await fetch(buildApiEndpoint(`/api/financeiro/documento/${rota}`), {
      method: metodo,
      headers: getApiHeaders({ 'Content-Type': 'application/json' }),
      body: JSON.stringify(corpo),
    });
    if (resposta.ok) return { ok: true };
    const dados = await resposta.json().catch(() => ({}));
    return { ok: false, mensagem: dados?.message ?? 'Não foi possível concluir a operação.' };
  } catch {
    return { ok: false, mensagem: 'Não foi possível falar com o servidor.' };
  }
};

/** `POST /documento/{id}/cancelar` — OP-E4-10. */
export const cancelarParcelas = (idDocumento: number, c: ICancelamento) =>
  enviar('POST', `${idDocumento}/cancelar`, { parcelas: c.parcelas, motivo: c.motivo, dataMovimento: c.dataMovimento });

/** `PUT /documento/{id}/manutencao` — OP-E4-12/22. */
export const gravarManutencao = (idDocumento: number, m: IManutencao) => enviar('PUT', `${idDocumento}/manutencao`, m);
