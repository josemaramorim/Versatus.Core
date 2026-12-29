import React from 'react';
import type { ZodTypeAny } from 'zod';

export type CadastroState = 'browse' | 'insert' | 'edit';
export type CadastroModalMode = 'insert' | 'edit' | 'delete' | 'view' | 'none';
/** Controla se a área de conteúdo da aba exibe a grid (list) ou o formulário (form) */
export type CadastroViewMode = 'list' | 'form';

export interface BaseCadastroProps {
  titulo: string;
  state: CadastroState;
  onAdicionar: () => void;
  onEditar?: () => void;
  onSalvar: () => void;
  onDesfazer: () => void;
  onExcluir?: () => void;
  onSair?: () => void;
  /** Formulário só de consulta: sem Salvar/Desfazer (ex.: FDocumento, E4-T09a1). */
  somenteLeitura?: boolean;
  children: React.ReactNode;
}

export interface UseCadastroOptions<T> {
  defaultValues: T;
  apiEndpoint?: string;
  onSaveSuccess?: (data: T) => void;
}

export interface ISortConfig {
  column: string;
  direction: 'asc' | 'desc';
}

export interface IColunaConfig<T> {
  header: string;
  field: keyof T | string;
  width?: string | number;
  sortable?: boolean;
  renderCell?: (record: T, index: number) => React.ReactNode;
}

export interface IFiltroConfig {
  field: string;
  label: string;
  type: 'text' | 'select' | 'date' | 'boolean';
  options?: { label: string; value: any }[];
  multiple?: boolean;
}

// Classe abstrata para configuração de qualquer tela de cadastro no ERP (OOP)
export abstract class BaseCadastroConfig<T> {
  hasCompletoEndpoint?: boolean = false;
  abstract getTitulo(): string;
  abstract getApiEndpoint(): string;
  abstract getDefaultValues(): T;
  abstract getColunas(): IColunaConfig<T>[];
  abstract getFiltros(): IFiltroConfig[];
  abstract getValidationSchema(): ZodTypeAny;

  /**
   * Obtém a chave primária / ID do registro dinamicamente.
   */
  getRecordId(record: any): any {
    if (!record) return undefined;
    return record.idCondicaoPagamento ?? record.idEntidade ?? record.idParametro ?? record.id ?? record.codigo;
  }

  /**
   * Transforma o objeto retornado pela API no formato do formulário/estado do front-end.
   * Implementação padrão: retorna os dados como recebidos (sem transformação).
   * Sobrescreva em subclasses quando a API usar uma estrutura diferente do formulário.
   */
  mapBackendToForm(backend: any): T {
    return backend as T;
  }

  /**
   * Transforma o objeto do formulário no formato esperado pela API para POST/PUT.
   * Implementação padrão: retorna os dados como estão.
   * Sobrescreva em subclasses quando necessário.
   */
  mapFormToBackend(form: T): any {
    return form;
  }

  /**
   * Parâmetros extras da query da listagem paginada (GET /paginado), montados a partir dos
   * filtros aplicados. Implementação padrão: nenhum. Sobrescreva quando a API da tela usar
   * nomes de filtro próprios (ex.: Caixa/Banco usa `texto`, `idTipoConta`, `ativo`).
   */
  getExtraListParams(_filters: Record<string, any>): Record<string, string> {
    return {};
  }

  // Gancho opcional para processamento antes de salvar
  beforeSave(record: T): T {
    return record;
  }

  /** Tela só de consulta: sem Novo, sem Excluir, formulário sem Salvar. Padrão: false. */
  somenteLeitura(): boolean {
    return false;
  }

  /** URL do detalhe ao abrir um registro, quando difere de `/completo/{id}` e `/{id}`. Padrão: null. */
  getDetalheUrl(_id: any): string | null {
    return null;
  }

  /**
   * Confirmação depois de um 400 do POST/PUT (ex.: saldo insuficiente do lançamento manual, VAL-E5-26): devolve a
   * pergunta e o registro a reenviar se o usuário confirmar. Padrão: null (o erro vai direto ao usuário).
   */
  getConfirmacaoAposErro(_erro: any, _record: T): { pergunta: string; registro: T } | null {
    return null;
  }

  /** Registro que não pode ser excluído (ex.: registro do sistema): a mensagem vai ao usuário sem pedir confirmação. */
  getBloqueioExclusao(_record: T): string | null {
    return null;
  }

  /** Aviso que o servidor devolve com a gravação bem-sucedida (ex.: CpfCnpjObrigatorio = Avisar). */
  getAvisoAposGravar(_dados: any): string | null {
    return null;
  }
}
