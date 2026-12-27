import { describe, it, expect } from 'vitest';
import { MSG, movimentoSchema } from './schema';
import { CAMPO_CONFIRMAR_SALDO, paraEdicao, perguntaConfirmacaoSaldo, tipoOperacaoDaConta, travaAlteracao } from './edicao';
import { MovimentoCadastroConfig } from './MovimentoCadastroConfig';
import { CONTA_TIPO, NATUREZA, PAPEL_POR_TIPO_ENTIDADE, PROCESSO_ORIGEM, defaultValues } from './types';
import type { IMovimentoEdicao, IMovimentoForm } from './types';

// E5-T09a — docs/spec_fmovimentocaixabanco.md §6 (1 teste por regra de campo, texto exato do servidor) e as regras de
// tela da §5 que não dependem de renderização (UI-M02, M06, M10, M11).

const valido = (parcial: Partial<IMovimentoEdicao> = {}): IMovimentoEdicao => ({
  idMovimentoFinanceiro: 0,
  idCaixaBanco: 1,
  idOperacao: 100,
  dataMovimento: '2026-12-20',
  historico: 'SUPRIMENTO',
  idNatureza: NATUREZA.Credora,
  valor: 10,
  documento: null,
  conciliado: false,
  dataConciliacao: null,
  idEntidade: null,
  lancaMovtoEntidade: false,
  idNaturezaEntidade: null,
  tipoEntidade: null,
  idProcessoOrigem: PROCESSO_ORIGEM.CaixaBanco,
  ...parcial,
});

const mensagens = (m: IMovimentoEdicao): string[] => {
  const r = movimentoSchema.safeParse(m);
  return r.success ? [] : r.error.issues.map((i) => i.message);
};

describe('movimentoSchema — regras de campo (spec §6)', () => {
  it('movimento válido passa', () => {
    expect(mensagens(valido())).toEqual([]);
  });

  it('VAL-E5-04 — caixa/banco obrigatório', () => {
    expect(mensagens(valido({ idCaixaBanco: 0 }))).toContain('Caixa ou Banco não informados.');
  });

  it('VAL-E5-05 — operação obrigatória', () => {
    expect(mensagens(valido({ idOperacao: 0 }))).toContain('Operação não informada.');
  });

  it('data, natureza e valor obrigatórios (Lei 10)', () => {
    expect(mensagens(valido({ dataMovimento: null, idNatureza: 0, valor: null })).filter((m) => m === MSG.obrigatorio)).toHaveLength(3);
  });

  it('VAL-E5-17 — valor negativo', () => {
    expect(mensagens(valido({ valor: -1 }))).toContain('Valor inválido.\r\nValor fora da faixa permitida.');
    expect(mensagens(valido({ valor: 0 }))).toEqual([]);
  });

  it('VAL-E5-13 — movimento de entidade sem tipo', () => {
    expect(mensagens(valido({ lancaMovtoEntidade: true }))).toEqual([
      'Para lançar movimento de entidade, deve ser informado o tipo da entidade.',
    ]);
  });

  it('VAL-E5-14 — movimento de entidade sem natureza da entidade', () => {
    expect(mensagens(valido({ lancaMovtoEntidade: true, tipoEntidade: 6 }))).toEqual([
      'Para lançar movimento de entidade, deve ser informado a natureza da entidade.',
    ]);
  });

  it('VAL-E5-15 — movimento de entidade sem entidade (sem ponto final, como o legado)', () => {
    expect(mensagens(valido({ lancaMovtoEntidade: true, tipoEntidade: 6, idNaturezaEntidade: NATUREZA.Devedora }))).toEqual([
      'Para lançar movimento de entidade, deve ser informado a entidade',
    ]);
    expect(mensagens(valido({ lancaMovtoEntidade: true, tipoEntidade: 6, idNaturezaEntidade: NATUREZA.Devedora, idEntidade: 9 })))
      .toEqual([]);
  });

  it('sem movimento de entidade, tipo, natureza e entidade são livres', () => {
    expect(mensagens(valido({ idEntidade: 9 }))).toEqual([]);
  });
});

const gravado = (parcial: Partial<IMovimentoForm> = {}): IMovimentoForm => ({
  ...defaultValues,
  idMovimentoFinanceiro: 50,
  idCaixaBanco: 1,
  idOperacao: 100,
  idNatureza: NATUREZA.Credora,
  valor: 10,
  idProcessoOrigem: PROCESSO_ORIGEM.CaixaBanco,
  ...parcial,
});

describe('regras de tela (spec §5)', () => {
  it('UI-M10 — origem diferente de caixa/banco ou transação entre filiais trava tudo', () => {
    expect(travaAlteracao(gravado())).toBe('parcial');
    expect(travaAlteracao(gravado({ idProcessoOrigem: 133 }))).toBe('tudo');
    expect(travaAlteracao(gravado({ idProcessoOrigemTransacao: PROCESSO_ORIGEM.TransacaoFilial }))).toBe('tudo');
  });

  it('UI-M02 — operações do tipo da conta (sem conta = caixa)', () => {
    expect(tipoOperacaoDaConta(CONTA_TIPO.Banco)).toBe(2);
    expect(tipoOperacaoDaConta(CONTA_TIPO.Caixa)).toBe(1);
    expect(tipoOperacaoDaConta(null)).toBe(1);
  });

  it('UI-M06 — papel da busca de entidade por tipo (GetCampoTipoEntidade)', () => {
    expect(PAPEL_POR_TIPO_ENTIDADE[6]).toBe('iscliente');
    expect(PAPEL_POR_TIPO_ENTIDADE[5]).toBe('isfornecedor');
    expect(PAPEL_POR_TIPO_ENTIDADE[207]).toBe('isfinanceira');
    expect(PAPEL_POR_TIPO_ENTIDADE[719]).toBeUndefined(); // prospecto: o legado não filtra
  });

  it('UI-M11 — 400 com erro em ConfirmarSaldo vira pergunta e reenvio confirmando', () => {
    const config = new MovimentoCadastroConfig();
    const pergunta = 'O valor informado (50,00) é maior que o saldo disponível (10,00) do período.\r\nDeseja efetuar realmente este movimento ?';
    const erro = { message: pergunta, errors: [{ campo: CAMPO_CONFIRMAR_SALDO, mensagem: pergunta }] };
    const registro = gravado();

    expect(perguntaConfirmacaoSaldo(erro)).toBe(pergunta);
    expect(config.getConfirmacaoAposErro(erro, registro)).toEqual({ pergunta, registro: { ...registro, confirmarSaldo: true } });
    expect(config.getConfirmacaoAposErro(erro, { ...registro, confirmarSaldo: true })).toBeNull(); // só uma vez
    expect(config.getConfirmacaoAposErro({ errors: [{ campo: 'Valor', mensagem: 'x' }] }, registro)).toBeNull();
  });
});

describe('MovimentoCadastroConfig — lista e gravação (spec §4/§5.1)', () => {
  const config = new MovimentoCadastroConfig();

  it('linha da lista não traz estado de edição; o detalhe traz', () => {
    expect(config.mapBackendToForm({ idMovimentoFinanceiro: 1, descricaoCaixaBanco: 'CAIXA' }).edicao).toBeNull();
    const detalhe = config.mapBackendToForm({ idMovimentoFinanceiro: 3, idCaixaBanco: 1, conciliado: true, historico: 'H' });
    expect(detalhe.edicao).toEqual(paraEdicao(detalhe));
    expect(detalhe.edicao?.conciliado).toBe(true);
  });

  it('gravação envia GravarMovimentoDto sem rateio', () => {
    const form = { ...gravado(), edicao: valido(), confirmarSaldo: true };
    expect(config.mapFormToBackend(form)).toEqual({ movimento: form.edicao, confirmarSaldo: true, rateioInformado: false });
  });

  it('filtros da API (conta, período, situação, natureza, texto)', () => {
    expect(
      config.getExtraListParams({ idCaixaBanco: '2', dataInicial: '2026-12-01', situacao: 288, natureza: '', texto: ' NF ' }),
    ).toEqual({ idCaixaBanco: '2', dataInicial: '2026-12-01', situacao: '288', texto: 'NF' });
    expect(config.getExtraListParams({ idCaixaBanco: 'abc' })).toEqual({});
  });

  it('id do registro', () => {
    expect(config.getRecordId({ idMovimentoFinanceiro: 7 })).toBe(7);
    expect(config.getRecordId({})).toBeUndefined();
  });
});
