import { Chip } from '@mui/material';
import { z } from 'zod';
import type { ZodTypeAny } from 'zod';
import type { IColunaConfig, IFiltroConfig } from '../../../types/cadastro';
import { BaseCadastroConfig } from '../../../types/cadastro';
import { buildApiEndpoint } from '../../../config/api';
import { API } from './edicao';
import { defaultValues } from './types';
import type { IIndiceEconomicoForm } from './types';

// Lista do índice econômico — docs/spec_findiceeconomico.md §4/§5.1 (E5-T09b0c0). As regras de §6 ficam em schema.ts
// e são conferidas no formulário (IndiceEconomicoForm) antes do onSave.

const simNao = (v: boolean) => <Chip size="small" color={v ? 'success' : 'default'} label={v ? 'Sim' : 'Não'} />;

export class IndiceEconomicoCadastroConfig extends BaseCadastroConfig<IIndiceEconomicoForm> {
  getTitulo(): string {
    return 'Índice econômico';
  }

  getApiEndpoint(): string {
    return buildApiEndpoint(API);
  }

  getDefaultValues(): IIndiceEconomicoForm {
    return defaultValues;
  }

  getValidationSchema(): ZodTypeAny {
    return z.any();
  }

  override getRecordId(record: any): any {
    return record?.idIndiceEconomico || undefined;
  }

  override getExtraListParams(filters: Record<string, any>): Record<string, string> {
    const params: Record<string, string> = {};
    if (filters.texto && String(filters.texto).trim()) params.search = String(filters.texto).trim();
    if (filters.ativo !== undefined && filters.ativo !== '') params.ativo = String(filters.ativo);
    return params;
  }

  override mapBackendToForm(b: any): IIndiceEconomicoForm {
    if (!b) return defaultValues;
    return {
      idIndiceEconomico: b.idIndiceEconomico ?? 0,
      descricao: b.descricao ?? '',
      sigla: b.sigla ?? '',
      ativo: b.ativo ?? true,
      idTipoIndice: b.idTipoIndice ?? null,
      idTipoCorrecao: b.idTipoCorrecao ?? null,
      idModoCorrecao: b.idModoCorrecao ?? null,
      casasDecimais: b.casasDecimais ?? 0,
      possuiValores: b.possuiValores ?? false,
      descricaoTipoIndice: b.descricaoTipoIndice ?? null,
      descricaoTipoCorrecao: b.descricaoTipoCorrecao ?? null,
      descricaoModoCorrecao: b.descricaoModoCorrecao ?? null,
    };
  }

  /** SalvarIndiceEconomicoDto — moeda singular/plural não vão: o servidor as preserva. */
  override mapFormToBackend(form: IIndiceEconomicoForm): any {
    return {
      descricao: form.descricao.trim(),
      sigla: form.sigla.trim(),
      ativo: form.ativo,
      idTipoIndice: form.idTipoIndice,
      idTipoCorrecao: form.idTipoCorrecao,
      idModoCorrecao: form.idModoCorrecao,
      casasDecimais: form.casasDecimais,
    };
  }

  getColunas(): IColunaConfig<IIndiceEconomicoForm>[] {
    return [
      { header: 'Id', field: 'idIndiceEconomico', width: 80 },
      { header: 'Descrição', field: 'descricao' },
      { header: 'Sigla', field: 'sigla', width: 100 },
      { header: 'Tipo índice', field: 'descricaoTipoIndice', renderCell: (r) => r.descricaoTipoIndice ?? 'Não informado' },
      { header: 'Tipo correção', field: 'descricaoTipoCorrecao', renderCell: (r) => r.descricaoTipoCorrecao ?? 'Não informado' },
      { header: 'Decimais', field: 'casasDecimais', width: 100 },
      { header: 'Ativo', field: 'ativo', width: 100, renderCell: (r) => simNao(r.ativo) },
    ];
  }

  getFiltros(): IFiltroConfig[] {
    return [
      { field: 'texto', label: 'Descrição ou sigla', type: 'text' },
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
    ];
  }
}
