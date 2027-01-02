import { Chip } from '@mui/material';
import { z } from 'zod';
import type { ZodTypeAny } from 'zod';
import type { IColunaConfig, IFiltroConfig } from '../../../types/cadastro';
import { BaseCadastroConfig } from '../../../types/cadastro';
import { buildApiEndpoint } from '../../../config/api';
import { API } from './edicao';
import { valorBinario } from './schema';
import { defaultValues, regraVazia } from './types';
import type { IRegraComissao, ITipoComissaoForm } from './types';

// Lista do tipo de comissão — docs/spec_ftipocomissao.md §5. As regras ficam em schema.ts e são conferidas no formulário.

const simNao = (v: boolean) => <Chip size="small" color={v ? 'success' : 'default'} label={v ? 'Sim' : 'Não'} />;
const pct = (v: number) => `${(Number(v) || 0).toLocaleString('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}%`;

export class TipoComissaoCadastroConfig extends BaseCadastroConfig<ITipoComissaoForm> {
  getTitulo(): string {
    return 'Tipo comissão';
  }

  getApiEndpoint(): string {
    return buildApiEndpoint(API);
  }

  getDefaultValues(): ITipoComissaoForm {
    return defaultValues;
  }

  getValidationSchema(): ZodTypeAny {
    return z.any();
  }

  override getRecordId(record: any): any {
    return record?.idTipoComissao || undefined;
  }

  override getExtraListParams(filters: Record<string, any>): Record<string, string> {
    const params: Record<string, string> = {};
    if (filters.texto && String(filters.texto).trim()) params.search = String(filters.texto).trim();
    if (filters.ativo !== undefined && filters.ativo !== '') params.ativo = String(filters.ativo);
    return params;
  }

  override mapBackendToForm(b: any): ITipoComissaoForm {
    if (!b) return defaultValues;
    return {
      idTipoComissao: b.idTipoComissao ?? 0,
      descricao: b.descricao ?? '',
      ativo: b.ativo ?? true,
      percentualVenda: Number(b.percentualVenda ?? 0),
      percentualRecebimento: Number(b.percentualRecebimento ?? 0),
      percentualPedido: Number(b.percentualPedido ?? 0),
      usuarioInclusao: b.usuarioInclusao ?? null,
      dataInclusao: b.dataInclusao ?? null,
      horaInclusao: b.horaInclusao ?? null,
      usuarioAlteracao: b.usuarioAlteracao ?? null,
      dataAlteracao: b.dataAlteracao ?? null,
      horaAlteracao: b.horaAlteracao ?? null,
      regras: (b.regras ?? []).map((r: any) => ({ ...regraVazia(), ...r }) as IRegraComissao),
    };
  }

  /** SalvarTipoComissaoDto — TC-D2: o % no pedido vai, mesmo escondido; TC-D6: a lista substitui a gravada. */
  override mapFormToBackend(form: ITipoComissaoForm): any {
    return {
      descricao: form.descricao.trim(),
      ativo: form.ativo,
      percentualVenda: Number(form.percentualVenda) || 0,
      percentualRecebimento: Number(form.percentualRecebimento) || 0,
      percentualPedido: Number(form.percentualPedido) || 0,
      regras: form.regras.map((r) => ({ ...r, valorBinario: valorBinario(r) })),
    };
  }

  /** TC-08: o servidor avisa quando CalculoComissao está vazio ou em Simples (não impede). */
  override getAvisoAposGravar(dados: any): string | null {
    return dados?.aviso ?? null;
  }

  getColunas(): IColunaConfig<ITipoComissaoForm>[] {
    return [
      { header: 'Id', field: 'idTipoComissao', width: 80 },
      { header: 'Descrição', field: 'descricao' },
      { header: '% na venda', field: 'percentualVenda', width: 120, renderCell: (r) => pct(r.percentualVenda) },
      { header: '% na liquidação', field: 'percentualRecebimento', width: 140, renderCell: (r) => pct(r.percentualRecebimento) },
      { header: 'Ativo', field: 'ativo', width: 100, renderCell: (r) => simNao(r.ativo) },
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
    ];
  }
}
