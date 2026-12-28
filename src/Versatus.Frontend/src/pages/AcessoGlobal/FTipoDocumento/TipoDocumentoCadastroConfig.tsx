import { Chip } from '@mui/material';
import { z } from 'zod';
import type { ZodTypeAny } from 'zod';
import type { IColunaConfig, IFiltroConfig } from '../../../types/cadastro';
import { BaseCadastroConfig } from '../../../types/cadastro';
import { buildApiEndpoint } from '../../../config/api';
import { API } from './edicao';
import { defaultValues } from './types';
import type { ITipoDocumentoForm } from './types';

// Lista do tipo de documento — docs/spec_ftipodocumento.md §4/§5.1 (E5-T09b0b). As regras de §6 ficam em schema.ts
// e são conferidas no formulário (TipoDocumentoForm) antes do onSave.

const simNao = (v: boolean) => <Chip size="small" color={v ? 'success' : 'default'} label={v ? 'Sim' : 'Não'} />;

export class TipoDocumentoCadastroConfig extends BaseCadastroConfig<ITipoDocumentoForm> {
  getTitulo(): string {
    return 'Tipo de documento'; // this.Text do legado
  }

  getApiEndpoint(): string {
    return buildApiEndpoint(API);
  }

  getDefaultValues(): ITipoDocumentoForm {
    return defaultValues;
  }

  getValidationSchema(): ZodTypeAny {
    return z.any();
  }

  override getRecordId(record: any): any {
    return record?.idTipoDocumento || undefined;
  }

  override getExtraListParams(filters: Record<string, any>): Record<string, string> {
    const params: Record<string, string> = {};
    if (filters.texto && String(filters.texto).trim()) params.search = String(filters.texto).trim();
    if (filters.ativo !== undefined && filters.ativo !== '') params.ativo = String(filters.ativo);
    const disponibilidade = String(filters.idDisponibilidade ?? '').trim();
    if (/^\d+$/.test(disponibilidade)) params.idDisponibilidade = disponibilidade;
    return params;
  }

  override mapBackendToForm(b: any): ITipoDocumentoForm {
    if (!b) return defaultValues;
    return {
      idTipoDocumento: b.idTipoDocumento ?? 0,
      descricao: b.descricao ?? '',
      siglaDocumento: b.siglaDocumento ?? '',
      ativo: b.ativo ?? true,
      sequencial: b.sequencial ?? false,
      sequencialIniciado: b.sequencialIniciado ?? false,
      idDisponibilidade: b.idDisponibilidade ?? 468,
      descricaoDisponibilidade: b.descricaoDisponibilidade ?? null,
    };
  }

  /** SalvarTipoDocumentoDto. */
  override mapFormToBackend(form: ITipoDocumentoForm): any {
    return {
      descricao: form.descricao.trim(),
      siglaDocumento: form.siglaDocumento.trim(),
      ativo: form.ativo,
      sequencial: form.sequencial,
      idDisponibilidade: form.idDisponibilidade,
    };
  }

  getColunas(): IColunaConfig<ITipoDocumentoForm>[] {
    return [
      { header: 'Id', field: 'idTipoDocumento', width: 80 },
      { header: 'Descrição', field: 'descricao' },
      { header: 'Sigla', field: 'siglaDocumento', width: 100 },
      {
        header: 'Disponibilidade',
        field: 'descricaoDisponibilidade',
        renderCell: (r) => r.descricaoDisponibilidade ?? `#${r.idDisponibilidade}`,
      },
      { header: 'Gerar sequencial', field: 'sequencial', width: 150, renderCell: (r) => simNao(r.sequencial) },
      { header: 'Ativo', field: 'ativo', width: 100, renderCell: (r) => simNao(r.ativo) },
    ];
  }

  getFiltros(): IFiltroConfig[] {
    return [
      { field: 'texto', label: 'Descrição ou sigla', type: 'text' },
      {
        field: 'idDisponibilidade',
        label: 'Disponibilidade',
        type: 'select',
        // Códigos do GLOTIPOENUMERADO pai 465, na ORDEM do banco (Regra 19)
        options: [
          { label: 'Todas', value: '' },
          { label: 'Receber', value: '466' },
          { label: 'Pagar', value: '467' },
          { label: 'Movimento de cartão', value: '1193' },
          { label: 'Ambos', value: '468' },
        ],
      },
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
