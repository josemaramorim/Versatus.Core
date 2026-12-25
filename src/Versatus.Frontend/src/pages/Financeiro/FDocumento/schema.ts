import { z } from 'zod';
import { PAGAR_RECEBER } from './types';
import type { IDocumentoEdicao } from './edicao';

// Regras de campo da tela do documento — docs/spec_fdocumento.md §6 (E4-T09a2). O backend é a fonte da verdade e
// repete todas: aqui só o que a tela consegue conferir antes de gravar, com o texto exato do legado.

export const MSG = {
  numeroObrigatorio: "O campo 'Número do documento' é obrigatório.", // VAL-E4-02
  percentualComissionados: 'Valor inválido.\r\nVerifique os percentuais informado para os comissionados.', // VAL-E4-03
  bandeira: 'Deve ser informado a bandeira do cartão.', // VAL-E4-05
  autorizacao: 'Deve ser informado o número de autorização do cartão.', // VAL-E4-06
  tipoCartao: 'Deve ser informado o tipo do cartão.', // VAL-E4-07
  foraDaFaixa: 'Valor inválido.\r\nValor fora da faixa permitida.', // VAL-E4-17/20/23
  tributoRepetido: 'Este tributo já foi informado.', // VAL-E4-18
  itemRepetido: 'Este item financeiro já foi informado.', // VAL-E4-19
  comissionadoRepetido: 'Este comissionado já foi informado.', // VAL-E4-22
  totalParcelas: "O total de parcela(s) ({0}) está diferente do total do documento '{1}'.", // VAL-E4-27
  primeiroVencimento: "A data de vencimento para 1º parcela deve ser maior ou igual a data '{0}'.", // VAL-E4-30
  vencimentoSequencia: "Parc.: {0}   Data de vencimento deve ser maior que a data '{1}'.", // VAL-E4-31
  obrigatorio: 'Campo obrigatório.',
} as const;

const formatar = (modelo: string, ...valores: (string | number)[]) =>
  valores.reduce<string>((texto, valor, i) => texto.replace(`{${i}}`, String(valor)), modelo);

/** DocumentoValidador.FormatarValor — `###,###,###,##0.00` em pt-BR. */
export const formatarValor = (valor: number) =>
  valor.toLocaleString('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });

/** `yyyy-mm-dd` → `dd/mm/yyyy` (DateTime.ToShortDateString em pt-BR). */
const dataCurta = (data: string) => {
  const [a, m, d] = data.split('-');
  return `${d}/${m}/${a}`;
};

/** Arredondamento em 2 casas (ArredondamentoFinanceiro — meio para longe do zero). */
const arredondar2 = (valor: number) => Math.sign(valor) * Math.round(Math.abs(valor) * 100 + Number.EPSILON) / 100;

const repetido = (ids: number[]) => new Set(ids).size !== ids.length;

const foraDaFaixa = (valor: number | null | undefined) => valor != null && (valor < 0 || valor > 100);

/** Regras de §6. `tipoSequencial`: o tipo de documento gera o número sozinho (UI-D04). */
export const documentoSchema = (tipoSequencial: boolean) =>
  z.custom<IDocumentoEdicao>().superRefine((doc, ctx) => {
    const erro = (path: (string | number)[], message: string) => ctx.addIssue({ code: 'custom', path, message });

    // Obrigatórios da aba Principal (Lei 10).
    if (!doc.pagarReceber) erro(['pagarReceber'], MSG.obrigatorio);
    if (!doc.idOperacao) erro(['idOperacao'], MSG.obrigatorio);
    if (!doc.idEntidade) erro(['idEntidade'], MSG.obrigatorio);
    if (!doc.idTipoDocumento) erro(['idTipoDocumento'], MSG.obrigatorio);
    if (!doc.dataEmissao) erro(['dataEmissao'], MSG.obrigatorio);
    if (!doc.idIndiceEconomico) erro(['idIndiceEconomico'], MSG.obrigatorio);
    if (!doc.idCondicaoPagamento) erro(['idCondicaoPagamento'], MSG.obrigatorio);

    // VAL-E4-02
    if (!tipoSequencial && doc.idTipoDocumento && !doc.numeroDocumento.trim()) erro(['numeroDocumento'], MSG.numeroObrigatorio);

    // VAL-E4-17 / VAL-E4-18 — tributos
    doc.tributos.forEach((t, i) => foraDaFaixa(t.percentual) && erro(['tributos', i, 'percentual'], MSG.foraDaFaixa));
    if (repetido(doc.tributos.map((t) => t.idTributo))) erro(['tributos'], MSG.tributoRepetido);

    // VAL-E4-19 — itens financeiros
    if (repetido(doc.itensFinanceiros.map((i) => i.idItemFinanceiro))) erro(['itensFinanceiros'], MSG.itemRepetido);

    // VAL-E4-22 / VAL-E4-23 / VAL-E4-03 — comissionados (só a receber)
    if (doc.pagarReceber === PAGAR_RECEBER.Receber) {
      doc.comissionados.forEach((c, i) => foraDaFaixa(c.percentual) && erro(['comissionados', i, 'percentual'], MSG.foraDaFaixa));
      if (repetido(doc.comissionados.map((c) => c.idComissionado))) erro(['comissionados'], MSG.comissionadoRepetido);
      const soma = doc.comissionados.reduce((total, c) => total + (c.percentual ?? 0), 0);
      if (soma > 100) erro(['comissionados'], MSG.percentualComissionados);
    }

    // VAL-E4-05..07 / VAL-E4-20 — movimento de cartão
    if (doc.pagarReceber === PAGAR_RECEBER.MovimentoCartao) {
      const cartao = doc.cartao;
      if (!cartao?.idBandeiraCartao) erro(['cartao', 'idBandeiraCartao'], MSG.bandeira);
      if (!cartao?.numeroAutorizacao?.trim()) erro(['cartao', 'numeroAutorizacao'], MSG.autorizacao);
      if (!cartao?.tipoCartao) erro(['cartao', 'tipoCartao'], MSG.tipoCartao);
      if (foraDaFaixa(cartao?.taxa)) erro(['cartao', 'taxa'], MSG.foraDaFaixa);
    }

    // VAL-E4-27 / VAL-E4-30 / VAL-E4-31 — parcelas
    if (doc.parcelas.length > 0) {
      const total = arredondar2(doc.parcelas.reduce((soma, p) => soma + p.valor, 0));
      const parcelado = doc.valorParcelado ?? 0;
      if (total !== arredondar2(parcelado))
        erro(['parcelas'], formatar(MSG.totalParcelas, formatarValor(total), formatarValor(parcelado)));

      const [primeira, ...demais] = doc.parcelas;
      if (!primeira.dataVencimento || (doc.dataEmissao && primeira.dataVencimento < doc.dataEmissao)) {
        erro(['parcelas', 0, 'dataVencimento'], formatar(MSG.primeiroVencimento, dataCurta(doc.dataEmissao)));
      } else {
        let anterior = primeira.dataVencimento;
        demais.forEach((p, i) => {
          if (p.dataVencimento <= anterior)
            erro(['parcelas', i + 1, 'dataVencimento'], formatar(MSG.vencimentoSequencia, p.numeroParcela, dataCurta(anterior)));
          anterior = p.dataVencimento;
        });
      }
    }
  });
