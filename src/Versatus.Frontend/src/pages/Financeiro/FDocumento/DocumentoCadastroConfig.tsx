import { Chip } from '@mui/material';
import { z } from 'zod';
import type { ZodTypeAny } from 'zod';
import { paraEdicao } from './edicao';
import type { IColunaConfig, IFiltroConfig } from '../../../types/cadastro';
import { BaseCadastroConfig } from '../../../types/cadastro';
import { buildApiEndpoint } from '../../../config/api';
import { PAGAR_RECEBER, SITUACAO_DOCUMENTO, defaultValues } from './types';
import type { IDocumentoForm } from './types';
import { formatarData, formatarMoeda } from './formatacao';

// Contrato: specs/modulos/MOD-05/contracts/documento.md — spec: docs/spec_fdocumento.md §4/§5.1.
// E4-T09a1: lista e consulta. E4-T09a2: Novo/Alterar/Excluir; as regras de §6 ficam em schema.ts e são
// validadas no próprio formulário (DocumentoEdicaoForm), que conhece o tipo de documento sequencial.

export const ROTULO_PAGAR_RECEBER: Record<number, string> = {
  [PAGAR_RECEBER.Pagar]: 'A Pagar',
  [PAGAR_RECEBER.Receber]: 'A Receber',
  [PAGAR_RECEBER.MovimentoCartao]: 'Mov. cartão',
};

export const ROTULO_SITUACAO: Record<number, string> = {
  [SITUACAO_DOCUMENTO.Aberto]: 'Aberto',
  [SITUACAO_DOCUMENTO.LiquidadoParcial]: 'Liquidado parcial',
  [SITUACAO_DOCUMENTO.Liquidado]: 'Liquidado',
  [SITUACAO_DOCUMENTO.Cancelado]: 'Cancelado',
};

const COR_SITUACAO: Record<number, 'info' | 'warning' | 'success' | 'error'> = {
  [SITUACAO_DOCUMENTO.Aberto]: 'info',
  [SITUACAO_DOCUMENTO.LiquidadoParcial]: 'warning',
  [SITUACAO_DOCUMENTO.Liquidado]: 'success',
  [SITUACAO_DOCUMENTO.Cancelado]: 'error',
};

/** Filtro de texto → número inteiro positivo, ou nada. */
const inteiro = (valor: any): string | null => {
  const texto = String(valor ?? '').trim();
  return /^\d+$/.test(texto) && Number(texto) > 0 ? texto : null;
};

export class DocumentoCadastroConfig extends BaseCadastroConfig<IDocumentoForm> {
  getTitulo(): string {
    return 'Documento financeiro';
  }

  getApiEndpoint(): string {
    return buildApiEndpoint('/api/financeiro/documento');
  }

  getDefaultValues(): IDocumentoForm {
    return defaultValues;
  }

  /** As regras de §6 dependem do tipo sequencial: o formulário valida com `documentoSchema` antes do onSave. */
  getValidationSchema(): ZodTypeAny {
    return z.any();
  }

  override getRecordId(record: any): any {
    return record?.idDocumento || record?.documento?.idDocumento || undefined;
  }

  /** `GET /documento/{id}/completo` — a filial vem do usuário logado. */
  override getDetalheUrl(id: any): string | null {
    return `${this.getApiEndpoint()}/${id}/completo`;
  }

  override getExtraListParams(filters: Record<string, any>): Record<string, string> {
    const params: Record<string, string> = {};
    const selecao = (campo: string) => {
      if (filters[campo] !== undefined && filters[campo] !== '') params[campo] = String(filters[campo]);
    };
    selecao('pagarReceber');
    selecao('idSituacao');
    const idEntidade = inteiro(filters.idEntidade);
    if (idEntidade) params.idEntidade = idEntidade;
    const idOperacao = inteiro(filters.idOperacao);
    if (idOperacao) params.idOperacao = idOperacao;
    if (filters.numeroDocumento && String(filters.numeroDocumento).trim())
      params.numeroDocumento = String(filters.numeroDocumento).trim();
    for (const data of ['emissaoDe', 'emissaoAte', 'vencimentoDe', 'vencimentoAte']) selecao(data);
    return params;
  }

  /** Aceita a linha da grade (`DocumentoListaDto`) e o completo (`DocumentoCompletoDto`). */
  override mapBackendToForm(backend: any): IDocumentoForm {
    if (!backend) return defaultValues;
    const d = backend.documento ?? backend;

    return {
      ...defaultValues,
      idDocumento: d.idDocumento ?? 0,
      idFilial: d.idFilial ?? 0,
      pagarReceber: d.pagarReceber ?? null,
      idOperacao: d.idOperacao ?? null,
      idEntidade: d.idEntidade ?? null,
      idTipoDocumento: d.idTipoDocumento ?? null,
      numeroDocumento: d.numeroDocumento ?? '',
      dataEmissao: d.dataEmissao ?? null,
      valor: d.valor ?? null,
      valorParcelado: d.valorParcelado ?? null,
      valorLiquidado: d.valorLiquidado ?? null,
      valorCancelado: d.valorCancelado ?? null,
      valorRevertido: d.valorRevertido ?? null,
      idSituacao: d.idSituacao ?? null,
      idIndiceEconomico: d.idIndiceEconomico ?? null,
      idCondicaoPagamento: d.idCondicaoPagamento ?? null,
      numeroCedente: d.numeroCedente ?? '',
      historico: d.historico ?? '',
      idOrigem: d.idOrigem ?? null,
      idUsuarioInclusao: d.idUsuarioInclusao ?? null,
      dataInclusao: d.dataInclusao ?? null,
      idUsuarioAlteracao: d.idUsuarioAlteracao ?? null,
      dataAlteracao: d.dataAlteracao ?? null,
      documentoLiberado: d.documentoLiberado ?? false,
      dataLiberacao: d.dataLiberacao ?? null,
      nomeEntidade: d.nomeEntidade ?? null,
      descricaoOperacao: d.descricaoOperacao ?? null,
      parcelas: backend.parcelas ?? [],
      tributos: backend.tributos ?? [],
      itensFinanceiros: backend.itensFinanceiros ?? [],
      comissionados: backend.comissionados ?? [],
      cartao: backend.cartao ?? null,
      // Só o completo (com `documento`) carrega o estado de edição; a linha da grade não tem as abas.
      edicao: backend.documento ? paraEdicao(backend) : null,
    };
  }

  /** `GravarDocumentoDto`: o documento em edição, sem ajuste de parcelas (a tela já mandou as parcelas). */
  override mapFormToBackend(form: IDocumentoForm): any {
    return { documento: form.edicao, parcelas: 0 };
  }

  getColunas(): IColunaConfig<IDocumentoForm>[] {
    return [
      { header: 'Id', field: 'idDocumento', width: 80 },
      {
        header: 'Ação',
        field: 'pagarReceber',
        width: 120,
        renderCell: (r) => (
          <Chip
            size="small"
            variant="outlined"
            color={r.pagarReceber === PAGAR_RECEBER.Pagar ? 'secondary' : 'primary'}
            label={ROTULO_PAGAR_RECEBER[r.pagarReceber ?? 0] ?? ''}
          />
        ),
      },
      { header: 'Número', field: 'numeroDocumento', width: 120 },
      { header: 'Entidade', field: 'nomeEntidade', renderCell: (r) => r.nomeEntidade ?? `#${r.idEntidade}` },
      { header: 'Operação', field: 'descricaoOperacao', renderCell: (r) => r.descricaoOperacao ?? `#${r.idOperacao}` },
      { header: 'Emissão', field: 'dataEmissao', width: 110, renderCell: (r) => formatarData(r.dataEmissao) },
      { header: 'Valor', field: 'valor', width: 120, renderCell: (r) => formatarMoeda(r.valor) },
      { header: 'Liquidado', field: 'valorLiquidado', width: 120, renderCell: (r) => formatarMoeda(r.valorLiquidado) },
      { header: 'Cancelado', field: 'valorCancelado', width: 120, renderCell: (r) => formatarMoeda(r.valorCancelado) },
      {
        header: 'Situação',
        field: 'idSituacao',
        width: 140,
        renderCell: (r) => (
          <Chip size="small" color={COR_SITUACAO[r.idSituacao ?? 0] ?? 'default'} label={ROTULO_SITUACAO[r.idSituacao ?? 0] ?? ''} />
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
      { field: 'numeroDocumento', label: 'Número do documento', type: 'text' },
      { field: 'pagarReceber', label: 'Ação', type: 'select', options: opcoes(ROTULO_PAGAR_RECEBER) },
      { field: 'idSituacao', label: 'Situação', type: 'select', options: opcoes(ROTULO_SITUACAO) },
      { field: 'idEntidade', label: 'Código da entidade', type: 'text' },
      { field: 'idOperacao', label: 'Código da operação', type: 'text' },
      { field: 'emissaoDe', label: 'Emissão de', type: 'date' },
      { field: 'emissaoAte', label: 'Emissão até', type: 'date' },
      { field: 'vencimentoDe', label: 'Vencimento de', type: 'date' },
      { field: 'vencimentoAte', label: 'Vencimento até', type: 'date' },
    ];
  }
}
