import { describe, it, expect } from 'vitest';
import { DocumentoCadastroConfig } from './DocumentoCadastroConfig';
import { formatarData, formatarMoeda } from './formatacao';
import { PAGAR_RECEBER, SITUACAO_DOCUMENTO } from './types';

// E4-T09a1 (consulta) — docs/spec_fdocumento.md §5.1 / C1 / C2. As regras de §6 (schema) entram na E4-T09a2.

const config = new DocumentoCadastroConfig();

describe('DocumentoCadastroConfig — consulta (E4-T09a1) e edição (E4-T09a2)', () => {
  it('tem Novo/Excluir e o detalhe vem de /{id}/completo', () => {
    expect(config.somenteLeitura()).toBe(false);
    expect(config.getDetalheUrl(7)).toMatch(/\/api\/financeiro\/documento\/7\/completo$/);
  });

  it('gravação envia GravarDocumentoDto com o estado da edição e sem ajuste de parcelas', () => {
    const doc = config.mapBackendToForm({ documento: { idDocumento: 3, idOrigem: 3 }, parcelas: [] });
    expect(doc.edicao?.idDocumento).toBe(3);
    expect(config.mapFormToBackend(doc)).toEqual({ documento: doc.edicao, parcelas: 0 });
  });

  it('linha da grade não traz estado de edição (só o completo)', () => {
    expect(config.mapBackendToForm({ idDocumento: 1 }).edicao).toBeNull();
  });

  it('id do registro vem da linha da grade e do completo', () => {
    expect(config.getRecordId({ idDocumento: 5 })).toBe(5);
    expect(config.getRecordId({ documento: { idDocumento: 9 } })).toBe(9);
    expect(config.getRecordId({})).toBeUndefined();
  });

  it('C1 — filtros viram os parâmetros do GET paginado', () => {
    expect(
      config.getExtraListParams({
        pagarReceber: PAGAR_RECEBER.Pagar,
        idSituacao: SITUACAO_DOCUMENTO.Aberto,
        idEntidade: ' 12 ',
        idOperacao: 'abc',
        numeroDocumento: '  NF-1 ',
        emissaoDe: '2027-01-01',
        vencimentoAte: '',
      }),
    ).toEqual({ pagarReceber: '172', idSituacao: '83', idEntidade: '12', numeroDocumento: 'NF-1', emissaoDe: '2027-01-01' });
  });

  it('C1 — linha da grade traz nome da entidade e descrição da operação (DÚVIDA-FD1)', () => {
    const linha = config.mapBackendToForm({
      idDocumento: 1, idFilial: 1, numeroDocumento: 'NF-1', idEntidade: 2, pagarReceber: 173, idSituacao: 83,
      idOperacao: 9, dataEmissao: '2027-01-04T00:00:00', valor: 400, valorParcelado: 400, valorLiquidado: 0,
      valorCancelado: 0, nomeEntidade: 'Cliente', descricaoOperacao: 'Venda',
    });
    expect(linha.nomeEntidade).toBe('Cliente');
    expect(linha.descricaoOperacao).toBe('Venda');
    expect(linha.parcelas).toEqual([]);
  });

  it('C2 — documento completo preenche cabeçalho e abas', () => {
    const doc = config.mapBackendToForm({
      documento: { idDocumento: 3, idFilial: 1, idTipoDocumento: 3, numeroDocumento: null, historico: null, pagarReceber: 172 },
      parcelas: [{ idDocumentoParcela: 10, numeroParcela: 1, movimentos: [] }],
      tributos: [{ idTributo: 1, baseCalculo: 100, percentual: 5, valor: 5 }],
      itensFinanceiros: [],
      comissionados: [],
      cartao: null,
    });
    expect(doc.idDocumento).toBe(3);
    expect(doc.numeroDocumento).toBe('');
    expect(doc.historico).toBe('');
    expect(doc.parcelas).toHaveLength(1);
    expect(doc.tributos).toHaveLength(1);
    expect(doc.cartao).toBeNull();
  });

  it('formatação pt-BR de data e moeda', () => {
    expect(formatarData('2027-01-04T00:00:00')).toBe('04/01/2027');
    expect(formatarData(null)).toBe('');
    expect(formatarMoeda(1234.5)).toBe('1.234,50');
    expect(formatarMoeda(null)).toBe('');
  });
});
