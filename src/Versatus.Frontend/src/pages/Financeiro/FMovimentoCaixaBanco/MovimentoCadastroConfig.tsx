import { Chip, Tooltip } from '@mui/material';
import { z } from 'zod';
import type { ZodTypeAny } from 'zod';
import type { IColunaConfig, IFiltroConfig } from '../../../types/cadastro';
import { BaseCadastroConfig } from '../../../types/cadastro';
import { buildApiEndpoint } from '../../../config/api';
import { formatarData, formatarMoeda } from '../FDocumento/formatacao';
import { paraEdicao, perguntaConfirmacaoSaldo } from './edicao';
import { NATUREZA, SITUACAO_MOVIMENTO, defaultValues } from './types';
import type { IMovimentoForm } from './types';

// Contrato: specs/modulos/MOD-05/contracts/movimento.md §Movimento — spec: docs/spec_fmovimentocaixabanco.md §4/§5.1.
// As regras de §6 ficam em schema.ts e são validadas no formulário (MovimentoEdicaoForm) antes do onSave.

export const ROTULO_NATUREZA: Record<number, string> = { [NATUREZA.Credora]: 'Credora', [NATUREZA.Devedora]: 'Devedora' };
export const ROTULO_SITUACAO: Record<number, string> = {
  [SITUACAO_MOVIMENTO.Normal]: 'Normal',
  [SITUACAO_MOVIMENTO.Cancelado]: 'Cancelado',
};

const inteiro = (valor: any): string | null => {
  const texto = String(valor ?? '').trim();
  return /^\d+$/.test(texto) && Number(texto) > 0 ? texto : null;
};

export class MovimentoCadastroConfig extends BaseCadastroConfig<IMovimentoForm> {
  getTitulo(): string {
    return 'Movimento de caixa/conta';
  }

  getApiEndpoint(): string {
    return buildApiEndpoint('/api/financeiro/movimento');
  }

  getDefaultValues(): IMovimentoForm {
    return defaultValues;
  }

  getValidationSchema(): ZodTypeAny {
    return z.any();
  }

  override getRecordId(record: any): any {
    return record?.idMovimentoFinanceiro || undefined;
  }

  override getExtraListParams(filters: Record<string, any>): Record<string, string> {
    const params: Record<string, string> = {};
    const caixa = inteiro(filters.idCaixaBanco);
    if (caixa) params.idCaixaBanco = caixa;
    for (const campo of ['dataInicial', 'dataFinal', 'situacao', 'natureza'])
      if (filters[campo] !== undefined && filters[campo] !== '') params[campo] = String(filters[campo]);
    if (filters.texto && String(filters.texto).trim()) params.texto = String(filters.texto).trim();
    return params;
  }

  /** Aceita a linha da lista (`MovimentoListaDto`) e o detalhe (`MovimentoDto`, que tem `conciliado`). */
  override mapBackendToForm(b: any): IMovimentoForm {
    if (!b) return defaultValues;
    const form: IMovimentoForm = { ...defaultValues };
    for (const chave of Object.keys(defaultValues) as (keyof IMovimentoForm)[])
      if (b[chave] !== undefined && chave !== 'edicao' && chave !== 'confirmarSaldo') (form as any)[chave] = b[chave];
    form.edicao = 'conciliado' in b ? paraEdicao(form) : null;
    return form;
  }

  /** `GravarMovimentoDto`. */
  override mapFormToBackend(form: IMovimentoForm): any {
    return { movimento: form.edicao, confirmarSaldo: form.confirmarSaldo, rateioInformado: false };
  }

  /** UI-M11 — VAL-E5-26: valor acima do saldo do período → pergunta do legado e reenvio com `ConfirmarSaldo`. */
  override getConfirmacaoAposErro(erro: any, record: IMovimentoForm) {
    if (record.confirmarSaldo) return null;
    const pergunta = perguntaConfirmacaoSaldo(erro);
    return pergunta ? { pergunta, registro: { ...record, confirmarSaldo: true } } : null;
  }

  getColunas(): IColunaConfig<IMovimentoForm>[] {
    return [
      { header: 'Id', field: 'idMovimentoFinanceiro', width: 80 },
      { header: 'Data', field: 'dataMovimento', width: 110, renderCell: (r) => formatarData(r.dataMovimento) },
      { header: 'Caixa/banco', field: 'descricaoCaixaBanco', renderCell: (r) => r.descricaoCaixaBanco ?? `#${r.idCaixaBanco}` },
      {
        header: 'Natureza',
        field: 'idNatureza',
        width: 120,
        renderCell: (r) => (
          <Chip
            size="small"
            variant="outlined"
            color={r.idNatureza === NATUREZA.Credora ? 'success' : 'error'}
            label={ROTULO_NATUREZA[r.idNatureza] ?? ''}
          />
        ),
      },
      { header: 'Valor', field: 'valor', width: 120, renderCell: (r) => formatarMoeda(r.valor) },
      { header: 'Documento', field: 'documento', width: 130 },
      {
        header: 'Histórico',
        field: 'historico',
        renderCell: (r) => (
          <Tooltip title={r.historico ?? ''}>
            <span>{(r.historico ?? '').length > 40 ? `${(r.historico ?? '').slice(0, 40)}…` : r.historico}</span>
          </Tooltip>
        ),
      },
      { header: 'Entidade', field: 'nomeEntidade', renderCell: (r) => r.nomeEntidade ?? (r.idEntidade ? `#${r.idEntidade}` : '') },
      { header: 'Origem', field: 'descricaoProcessoOrigem', width: 150 },
      {
        header: 'Situação',
        field: 'idSituacao',
        width: 120,
        renderCell: (r) => (
          <Chip
            size="small"
            color={r.idSituacao === SITUACAO_MOVIMENTO.Cancelado ? 'error' : 'info'}
            label={r.descricaoSituacao ?? ROTULO_SITUACAO[r.idSituacao ?? 0] ?? ''}
          />
        ),
      },
    ];
  }

  getFiltros(): IFiltroConfig[] {
    const opcoes = (rotulos: Record<number, string>) => [
      { label: 'Todos', value: '' },
      ...Object.entries(rotulos).map(([valor, label]) => ({ label, value: Number(valor) })),
    ];
    return [
      { field: 'texto', label: 'Documento ou histórico', type: 'text' },
      { field: 'idCaixaBanco', label: 'Código do caixa/banco', type: 'text' },
      { field: 'dataInicial', label: 'Data de', type: 'date' },
      { field: 'dataFinal', label: 'Data até', type: 'date' },
      { field: 'situacao', label: 'Situação', type: 'select', options: opcoes(ROTULO_SITUACAO) },
      { field: 'natureza', label: 'Natureza', type: 'select', options: opcoes(ROTULO_NATUREZA) },
    ];
  }
}
