import { Chip, Tooltip } from '@mui/material';
import { z } from 'zod';
import type { ZodTypeAny } from 'zod';
import type { IColunaConfig, IFiltroConfig } from '../../../types/cadastro';
import { BaseCadastroConfig } from '../../../types/cadastro';
import { buildApiEndpoint } from '../../../config/api';
import { API } from './edicao';
import { defaultValues } from './types';
import type { IHistoricoPadraoForm } from './types';

// Lista do histórico padrão — docs/spec_fhistoricopadrao.md §4/§5.1 (E5-T09b0a). As regras de §6 ficam em schema.ts
// e são conferidas no formulário (HistoricoPadraoForm) antes do onSave.

export class HistoricoPadraoCadastroConfig extends BaseCadastroConfig<IHistoricoPadraoForm> {
  getTitulo(): string {
    return 'Histórico padrão'; // this.Text do legado
  }

  getApiEndpoint(): string {
    return buildApiEndpoint(API);
  }

  getDefaultValues(): IHistoricoPadraoForm {
    return defaultValues;
  }

  getValidationSchema(): ZodTypeAny {
    return z.any();
  }

  override getRecordId(record: any): any {
    return record?.idHistoricoPadrao || undefined;
  }

  override getExtraListParams(filters: Record<string, any>): Record<string, string> {
    const params: Record<string, string> = {};
    if (filters.texto && String(filters.texto).trim()) params.search = String(filters.texto).trim();
    if (filters.ativo !== undefined && filters.ativo !== '') params.ativo = String(filters.ativo);
    const processo = String(filters.idProcesso ?? '').trim();
    if (/^\d+$/.test(processo)) params.idProcesso = processo;
    return params;
  }

  override mapBackendToForm(b: any): IHistoricoPadraoForm {
    if (!b) return defaultValues;
    return {
      idHistoricoPadrao: b.idHistoricoPadrao ?? 0,
      descricao: b.descricao ?? '',
      ativo: b.ativo ?? true,
      idProcesso: b.idProcesso ?? null,
      descricaoProcesso: b.descricaoProcesso ?? null,
      textoPadrao: b.textoPadrao ?? null,
    };
  }

  /** SalvarHistoricoPadraoDto. */
  override mapFormToBackend(form: IHistoricoPadraoForm): any {
    return {
      descricao: form.descricao.trim(),
      ativo: form.ativo,
      idProcesso: form.idProcesso,
      textoPadrao: form.textoPadrao,
    };
  }

  getColunas(): IColunaConfig<IHistoricoPadraoForm>[] {
    return [
      { header: 'Id', field: 'idHistoricoPadrao', width: 80 },
      { header: 'Descrição', field: 'descricao' },
      { header: 'Processo', field: 'descricaoProcesso', renderCell: (r) => r.descricaoProcesso ?? (r.idProcesso ? `#${r.idProcesso}` : '') },
      {
        header: 'Histórico',
        field: 'textoPadrao',
        renderCell: (r) => (
          <Tooltip title={r.textoPadrao ?? ''}>
            <span>{(r.textoPadrao ?? '').length > 50 ? `${(r.textoPadrao ?? '').slice(0, 50)}…` : r.textoPadrao}</span>
          </Tooltip>
        ),
      },
      {
        header: 'Ativo',
        field: 'ativo',
        width: 100,
        renderCell: (r) => <Chip size="small" color={r.ativo ? 'success' : 'default'} label={r.ativo ? 'Sim' : 'Não'} />,
      },
    ];
  }

  getFiltros(): IFiltroConfig[] {
    return [
      { field: 'texto', label: 'Descrição', type: 'text' },
      {
        field: 'ativo',
        label: 'Ativo',
        type: 'select',
        options: [
          { label: 'Todos', value: '' },
          { label: 'Sim', value: 'true' },
          { label: 'Não', value: 'false' },
        ],
      },
      { field: 'idProcesso', label: 'Código do processo', type: 'text' },
    ];
  }
}
