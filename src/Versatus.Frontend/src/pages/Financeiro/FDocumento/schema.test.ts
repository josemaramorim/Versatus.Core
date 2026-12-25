import { describe, it, expect } from 'vitest';
import { MSG, documentoSchema } from './schema';
import { MSG_BOLETO, exigeConfirmacaoBoleto, motivoBloqueio, novaParcela, novoDocumento, paraEdicao, PROCESSO_ORIGEM_DOCUMENTO } from './edicao';
import type { IDocumentoEdicao } from './edicao';
import { PAGAR_RECEBER, SITUACAO_DOCUMENTO } from './types';

// E4-T09a2 — docs/spec_fdocumento.md §6: 1 teste por regra de campo, com o texto exato do legado.

/** Documento válido: a receber, uma parcela de 100 vencendo na emissão. */
const valido = (parcial: Partial<IDocumentoEdicao> = {}): IDocumentoEdicao => {
  const base = { ...novoDocumento(1, 1), idOperacao: 5, idEntidade: 2, idTipoDocumento: 3, numeroDocumento: 'NF-1',
    dataEmissao: '2027-01-04', idCondicaoPagamento: 2, valor: 100, valorParcelado: 100 };
  const parcela = { ...novaParcela(base, 1), valor: 100, dataVencimento: '2027-01-04' };
  return { ...base, parcelas: [parcela], ...parcial };
};

const mensagens = (doc: IDocumentoEdicao, sequencial = false): string[] => {
  const r = documentoSchema(sequencial).safeParse(doc);
  return r.success ? [] : r.error.issues.map((i) => i.message);
};

const parcelas = (doc: IDocumentoEdicao, itens: [string, number][]) =>
  itens.map(([dataVencimento, valor], i) => ({ ...novaParcela(doc, i + 1), dataVencimento, valor }));

describe('documentoSchema — regras de campo (spec §6)', () => {
  it('documento válido passa', () => {
    expect(mensagens(valido())).toEqual([]);
  });

  it('obrigatórios da aba Principal (Lei 10)', () => {
    const doc = valido({ idOperacao: 0, idEntidade: 0, idCondicaoPagamento: 0, idIndiceEconomico: 0 });
    expect(mensagens(doc).filter((m) => m === MSG.obrigatorio)).toHaveLength(4);
  });

  it('VAL-E4-02 — número obrigatório quando o tipo não é sequencial', () => {
    expect(mensagens(valido({ numeroDocumento: '  ' }))).toContain("O campo 'Número do documento' é obrigatório.");
    expect(mensagens(valido({ numeroDocumento: '' }), true)).toEqual([]);
  });

  it('VAL-E4-03 — soma dos percentuais dos comissionados acima de 100', () => {
    const doc = valido({ comissionados: [{ idComissionado: 1, percentual: 60 }, { idComissionado: 2, percentual: 50 }] });
    expect(mensagens(doc)).toEqual(['Valor inválido.\r\nVerifique os percentuais informado para os comissionados.']);
  });

  it('VAL-E4-03 — comissionado só vale a receber', () => {
    const doc = valido({ pagarReceber: PAGAR_RECEBER.Pagar, comissionados: [{ idComissionado: 1, percentual: 150 }] });
    expect(mensagens(doc)).toEqual([]);
  });

  it('VAL-E4-05/06/07 — cartão sem bandeira, autorização e tipo', () => {
    const doc = valido({
      pagarReceber: PAGAR_RECEBER.MovimentoCartao,
      cartao: { idBandeiraCartao: 0, numeroAutorizacao: '   ', tipoCartao: 0, taxa: null },
    });
    expect(mensagens(doc)).toEqual([MSG.bandeira, MSG.autorizacao, MSG.tipoCartao]);
    expect(MSG.bandeira).toBe('Deve ser informado a bandeira do cartão.');
    expect(MSG.autorizacao).toBe('Deve ser informado o número de autorização do cartão.');
    expect(MSG.tipoCartao).toBe('Deve ser informado o tipo do cartão.');
  });

  it('VAL-E4-17 — percentual do tributo fora de 0..100', () => {
    const doc = valido({ tributos: [{ idTributo: 1, idClasse: null, baseCalculo: 100, percentual: 101, valor: 0 }] });
    expect(mensagens(doc)).toEqual(['Valor inválido.\r\nValor fora da faixa permitida.']);
  });

  it('VAL-E4-18 — tributo repetido', () => {
    const t = { idTributo: 1, idClasse: null, baseCalculo: 100, percentual: 5, valor: 5 };
    expect(mensagens(valido({ tributos: [t, { ...t }] }))).toEqual(['Este tributo já foi informado.']);
  });

  it('VAL-E4-19 — item financeiro repetido', () => {
    const item = { idItemFinanceiro: 7 } as IDocumentoEdicao['itensFinanceiros'][number];
    expect(mensagens(valido({ itensFinanceiros: [item, { ...item }] }))).toEqual(['Este item financeiro já foi informado.']);
  });

  it('VAL-E4-20 — taxa do cartão fora de 0..100', () => {
    const doc = valido({
      pagarReceber: PAGAR_RECEBER.MovimentoCartao,
      cartao: { idBandeiraCartao: 1, numeroAutorizacao: '123', tipoCartao: 563, taxa: -1 },
    });
    expect(mensagens(doc)).toEqual([MSG.foraDaFaixa]);
  });

  it('VAL-E4-22 — comissionado repetido', () => {
    const doc = valido({ comissionados: [{ idComissionado: 1, percentual: 10 }, { idComissionado: 1, percentual: 10 }] });
    expect(mensagens(doc)).toEqual(['Este comissionado já foi informado.']);
  });

  it('VAL-E4-23 — percentual do comissionado fora de 0..100', () => {
    expect(mensagens(valido({ comissionados: [{ idComissionado: 1, percentual: -5 }] }))).toEqual([MSG.foraDaFaixa]);
  });

  it('VAL-E4-27 — total das parcelas diferente do valor parcelado', () => {
    const doc = valido();
    doc.parcelas = parcelas(doc, [['2027-01-04', 33.33], ['2027-02-04', 33.33], ['2027-03-04', 33.33]]);
    expect(mensagens(doc)).toEqual(["O total de parcela(s) (99,99) está diferente do total do documento '100,00'."]);
  });

  it('VAL-E4-27 — soma comparada em 2 casas', () => {
    const doc = valido();
    doc.parcelas = parcelas(doc, [['2027-01-04', 33.334], ['2027-02-04', 33.333], ['2027-03-04', 33.333]]);
    expect(mensagens(doc)).toEqual([]);
  });

  it('VAL-E4-30 — 1ª parcela antes da emissão', () => {
    const doc = valido();
    doc.parcelas = parcelas(doc, [['2027-01-03', 100]]);
    expect(mensagens(doc)).toEqual(["A data de vencimento para 1º parcela deve ser maior ou igual a data '04/01/2027'."]);
  });

  it('VAL-E4-31 — vencimentos fora de ordem', () => {
    const doc = valido();
    doc.parcelas = parcelas(doc, [['2027-01-10', 50], ['2027-01-10', 50]]);
    expect(mensagens(doc)).toEqual(["Parc.: 2   Data de vencimento deve ser maior que a data '10/01/2027'."]);
  });
});

describe('edição — bloqueio e boleto (spec §5)', () => {
  it('UI-D06 — documento novo nunca é bloqueado', () => {
    expect(motivoBloqueio(novoDocumento(1, 1), true)).toBeNull();
  });

  it('UI-D06 — gravado: outro processo, não Aberto ou parcela movimentada', () => {
    const proprio = { ...valido(), idDocumento: 9, idOrigem: 9 };
    expect(motivoBloqueio(proprio, false)).toBeNull();
    expect(motivoBloqueio({ ...proprio, idOrigem: 50 }, false)).toBe('o documento foi gerado por outro processo');
    expect(motivoBloqueio({ ...proprio, idSituacao: SITUACAO_DOCUMENTO.LiquidadoParcial }, false)).toBe('o documento não está Aberto');
    expect(motivoBloqueio(proprio, true)).toBe('o documento tem parcela movimentada');
  });

  it('UI-D08 — confirmação só no documento gravado, a receber, Aberto, origem Documento, com boleto', () => {
    const doc = { ...valido(), idDocumento: 9, idProcessoOrigem: PROCESSO_ORIGEM_DOCUMENTO };
    expect(exigeConfirmacaoBoleto(doc, true)).toBe(true);
    expect(exigeConfirmacaoBoleto(doc, false)).toBe(false);
    expect(exigeConfirmacaoBoleto({ ...doc, idDocumento: 0 }, true)).toBe(false);
    expect(exigeConfirmacaoBoleto({ ...doc, pagarReceber: PAGAR_RECEBER.Pagar }, true)).toBe(false);
    expect(MSG_BOLETO.startsWith("Este documento possui 'BOLETO' gerado.\r\n")).toBe(true);
  });

  it('documento novo: emissão hoje, a receber, Aberto, origem Documento e índice/portador padrão', () => {
    const doc = novoDocumento(4, 6);
    expect(doc).toMatchObject({
      pagarReceber: PAGAR_RECEBER.Receber, idSituacao: SITUACAO_DOCUMENTO.Aberto, idProcessoOrigem: 133,
      idIndiceEconomico: 4, idIndiceConversao: 4, idPortador: 6,
    });
    expect(doc.dataEmissao).toMatch(/^\d{4}-\d{2}-\d{2}$/);
  });

  it('completo → edição: datas curtas e portador/forma do cabeçalho vindos da 1ª parcela', () => {
    const doc = paraEdicao({
      documento: { idDocumento: 3, dataEmissao: '2027-01-04T00:00:00', pagarReceber: 172, idOrigem: 3 },
      parcelas: [{ numeroParcela: 1, dataVencimento: '2027-02-04T00:00:00', valor: 10, idPortador: 8, idFormaCobranca: 2 }],
    });
    expect(doc.dataEmissao).toBe('2027-01-04');
    expect(doc.parcelas[0].dataVencimento).toBe('2027-02-04');
    expect(doc.idPortador).toBe(8);
    expect(doc.idFormaCobranca).toBe(2);
  });
});
