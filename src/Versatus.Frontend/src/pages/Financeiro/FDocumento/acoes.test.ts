import { describe, it, expect } from 'vitest';
import {
  MSG_ACOES,
  avisoBoletoRemessa,
  avisoDataFutura,
  cancelamentoSchema,
  corpoManutencao,
  motivoNaoCancelar,
  motivoNaoManter,
  parcelaParaManutencao,
  parcelasCancelaveis,
  pendenteDocumento,
  recusaMarcarBoleto,
} from './acoes';
import { SITUACAO_DOCUMENTO, defaultValues } from './types';
import type { IDocumentoForm, IDocumentoParcela } from './types';

// E4-T09a3 — docs/spec_fdocumento.md §5.5 e §6 (CAN-01..03): 1 teste por regra, com o texto exato do legado.

const parcela = (n: number, situacao: number, parcial: Partial<IDocumentoParcela> = {}): IDocumentoParcela => ({
  idDocumentoParcela: 100 + n,
  numeroParcela: n,
  idSituacao: situacao,
  tipoRegistro: 223,
  idPortador: 1,
  idFormaCobranca: 2,
  dataVencimento: '2027-02-04T00:00:00',
  valor: 50,
  valorLiquidado: 0,
  valorCancelado: 0,
  complemento: null,
  boleto: { boleto: false, nossoNumero: null, linhaDigitavel: null, nomeArquivoRemessa: null, dataArquivoRemessa: null, remessa: null },
  movimentos: [],
  ...parcial,
});

const documento = (parcial: Partial<IDocumentoForm> = {}): IDocumentoForm => ({
  ...defaultValues,
  idDocumento: 9,
  numeroDocumento: 'NF-1',
  idEntidade: 2,
  idSituacao: SITUACAO_DOCUMENTO.Aberto,
  valorParcelado: 100,
  valorLiquidado: 0,
  valorCancelado: 0,
  valorRevertido: 0,
  parcelas: [parcela(1, SITUACAO_DOCUMENTO.Aberto), parcela(2, SITUACAO_DOCUMENTO.Aberto)],
  ...parcial,
});

describe('Cancelar parcelas (FCancelaDocumentoFinanceiro)', () => {
  it('abre com documento Aberto ou Liquidado parcial e pendente > 0', () => {
    expect(motivoNaoCancelar(documento())).toBeNull();
    expect(motivoNaoCancelar(documento({ idSituacao: SITUACAO_DOCUMENTO.LiquidadoParcial, valorLiquidado: 40 }))).toBeNull();
  });

  it('item 1 — situação diferente de Aberto/Liquidado parcial', () => {
    expect(motivoNaoCancelar(documento({ idSituacao: SITUACAO_DOCUMENTO.Liquidado }))).toBe(
      "Deve ser selecionado somente documento com situação 'Aberto' ou 'Liquidado parcial'",
    );
  });

  it('item 2 — sem pendente: já cancelado', () => {
    expect(motivoNaoCancelar(documento({ valorCancelado: 60, valorLiquidado: 40 }))).toBe('Este documento já foi cancelado.');
  });

  it('CALC-E4-02 — pendente do documento em 2 casas', () => {
    expect(pendenteDocumento(documento({ valorLiquidado: 33.333, valorCancelado: 33.333, valorRevertido: 0.001 }))).toBe(33.33);
  });

  it('só parcelas Abertas ou Liquidadas parcial entram na grade', () => {
    const doc = documento({
      parcelas: [parcela(1, SITUACAO_DOCUMENTO.Liquidado), parcela(2, SITUACAO_DOCUMENTO.LiquidadoParcial), parcela(3, SITUACAO_DOCUMENTO.Cancelado)],
    });
    expect(parcelasCancelaveis(doc).map((p) => p.numeroParcela)).toEqual([2]);
  });

  it('CAN-01 — data do movimento obrigatória (primeira a ser conferida)', () => {
    const r = cancelamentoSchema.safeParse({ dataMovimento: '', motivo: '', parcelas: [] });
    expect(r.success ? [] : r.error.issues.map((i) => i.message)).toEqual(['Deve ser informado a data do movimento do cancelamento.']);
  });

  it('CAN-02 — motivo obrigatório', () => {
    const r = cancelamentoSchema.safeParse({ dataMovimento: '2027-01-04', motivo: '', parcelas: [101] });
    expect(r.success ? [] : r.error.issues.map((i) => i.message)).toEqual(['Deve ser informado o motivo do cancelamento.']);
  });

  it('CAN-03 — ao menos uma parcela', () => {
    const r = cancelamentoSchema.safeParse({ dataMovimento: '2027-01-04', motivo: 'Erro', parcelas: [] });
    expect(r.success ? [] : r.error.issues.map((i) => i.message)).toEqual(['Deve ser selecionado a(s) parcela(s) a ser(em) cancelada(s).']);
  });

  it('cancelamento completo passa', () => {
    expect(cancelamentoSchema.safeParse({ dataMovimento: '2027-01-04', motivo: 'Erro', parcelas: [101] }).success).toBe(true);
  });

  it('item 3 — confirmação com o texto do legado', () => {
    expect(MSG_ACOES.confirmarCancelamento).toBe(
      'Este processo após executar o cancelamento da(s) parcela(s) não tem como ser refeito.\r\n' +
        'Confirma o cancelamento da(s) parcela(s) selecionada(s) do documento financeiro?',
    );
  });

  it('EmitirMensagemValidacaoData — aviso só para data depois da data do sistema', () => {
    expect(avisoDataFutura('movimento', '2027-01-05', '2027-01-04')).toBe(
      "A data de movimento '05/01/2027' informada está MAIOR que a data atual (04/01/2027) do sistema.",
    );
    expect(avisoDataFutura('movimento', '2027-01-04', '2027-01-04')).toBeNull();
  });

  it('GetInfoBoletoRemessa — aviso com e sem remessa; nome cortado em 30', () => {
    const doc = documento({
      parcelas: [
        parcela(1, SITUACAO_DOCUMENTO.Aberto, {
          boleto: { boleto: true, nossoNumero: '123', nossoNumeroFormatado: '000123-4', linhaDigitavel: null, nomeArquivoRemessa: null, dataArquivoRemessa: null, remessa: false },
        }),
        parcela(2, SITUACAO_DOCUMENTO.Aberto, {
          boleto: { boleto: true, nossoNumero: '124', linhaDigitavel: null, nomeArquivoRemessa: 'REM01.txt', dataArquivoRemessa: '2027-01-10T00:00:00', remessa: true },
        }),
        parcela(3, SITUACAO_DOCUMENTO.Liquidado, {
          boleto: { boleto: true, nossoNumero: '125', linhaDigitavel: null, nomeArquivoRemessa: null, dataArquivoRemessa: null, remessa: false },
        }),
      ],
    });
    const nome = 'Cliente com um nome bem comprido demais';
    expect(avisoBoletoRemessa(doc, nome)).toBe(
      [
        MSG_ACOES.boletoCabecalho,
        '',
        'Boleto(s) COM remessa:',
        '     Documento : NF-1-2(9) - 2-Cliente com um nome bem compri. Remesssa gerada em: 10/01/2027',
        '',
        'Boleto(s) SEM remessa:',
        '     Documento : NF-1-1(9) - 2-Cliente com um nome bem compri. Nosso número: 000123-4',
      ].join('\r\n'),
    );
    expect(avisoBoletoRemessa(documento(), nome)).toBeNull();
  });
});

describe('Manutenção (FDocumentoManutencao)', () => {
  it('item 1 — só documento Aberto ou Liquidado parcial', () => {
    expect(motivoNaoManter(documento())).toBeNull();
    expect(motivoNaoManter(documento({ idSituacao: SITUACAO_DOCUMENTO.Cancelado }))).toBe(MSG_ACOES.situacao);
  });

  it('boleto desmarcado não volta (BeforeBizObjectUpdate)', () => {
    expect(recusaMarcarBoleto(false, true)).toBe(
      'NÃO é permitido marcar novamente o boleto, pois as informações referentes ao boleto já foram limpadas.\r\n' +
        'Caso queira restaurar as informações do boleto, cancelar e refazer novamente o processo de manutenção do documento.',
    );
    expect(recusaMarcarBoleto(true, false)).toBeNull();
    expect(recusaMarcarBoleto(true, true)).toBeNull();
  });

  it('corpo leva só as parcelas alteradas e itens só se a lista mudou', () => {
    const doc = documento();
    const originais = doc.parcelas.map(parcelaParaManutencao);
    const editadas = originais.map((p, i) => (i === 1 ? { ...p, idPortador: 7 } : p));
    const base = { numeroDocumento: 'NF-2', numeroCedente: '', historico: 'h' };

    const corpo = corpoManutencao(base, originais, editadas, [], []);
    expect(corpo.parcelas?.map((p) => p.idDocumentoParcela)).toEqual([102]);
    expect(corpo.itensFinanceiros).toBeNull();
    expect(corpo.alterarRateio).toBe(false);

    const semMudanca = corpoManutencao(base, originais, originais, [], []);
    expect(semMudanca.parcelas).toBeNull();
  });
});
