import { Chip } from '@mui/material';
import { z } from 'zod';
import type { ZodTypeAny } from 'zod';
import type { IColunaConfig, IFiltroConfig } from '../../../types/cadastro';
import { BaseCadastroConfig } from '../../../types/cadastro';
import { buildApiEndpoint } from '../../../config/api';
import { bloqueado, chaveEhCampo, doBackend, mensagemBloqueio, paraBackend, rotuloOpcao, rotulosDaLista, valoresIniciais } from './logica';
import type { IDescricaoCadastroDinamico, RegistroDinamico } from './tipos';

// Configuração da lista do cadastro em grade, montada a partir da descrição — docs/spec_cadastro_dinamico.md §2.
// Lista: Id, campo principal, os outros campos na ordem e Ativo. Filtros: texto (campo principal) e Ativo.

export class CadastroDinamicoConfig extends BaseCadastroConfig<RegistroDinamico> {
  private readonly descricao: IDescricaoCadastroDinamico;

  constructor(descricao: IDescricaoCadastroDinamico) {
    super();
    this.descricao = descricao;
  }

  getTitulo(): string {
    return this.descricao.titulo;
  }

  getApiEndpoint(): string {
    return buildApiEndpoint(this.descricao.api);
  }

  getDefaultValues(): RegistroDinamico {
    return valoresIniciais(this.descricao);
  }

  getValidationSchema(): ZodTypeAny {
    return z.any(); // as regras ficam em logica.ts, conferidas no formulário antes do onSave
  }

  override getRecordId(record: any): any {
    return record?.[this.descricao.campoId] || undefined;
  }

  override getExtraListParams(filters: Record<string, any>): Record<string, string> {
    const params: Record<string, string> = {};
    if (filters.texto && String(filters.texto).trim()) params.search = String(filters.texto).trim();
    if (this.descricao.temAtivo && filters.ativo !== undefined && filters.ativo !== '') params.ativo = String(filters.ativo);
    return params;
  }

  override mapBackendToForm(b: any): RegistroDinamico {
    return doBackend(this.descricao, b);
  }

  override mapFormToBackend(form: RegistroDinamico): any {
    return paraBackend(this.descricao, form);
  }

  getColunas(): IColunaConfig<RegistroDinamico>[] {
    const d = this.descricao;
    const sim = (v: boolean) => <Chip size="small" color={v ? 'success' : 'default'} label={v ? 'Sim' : 'Não'} />;
    const colunas: IColunaConfig<RegistroDinamico>[] = [
      ...(chaveEhCampo(d) ? [] : [{ header: d.tituloId ?? 'Id', field: d.campoId, width: 80 }]),
      ...[d.campoPrincipal, ...d.campos].map((c) => ({
        header: c.titulo,
        field: c.colunaLista ?? c.campo,
        ...(c.largura ? { width: c.largura } : {}),
        ...(c.tipo === 'booleano' ? { renderCell: (r: RegistroDinamico) => sim(Boolean(r[c.campo])) } : {}),
        ...(c.tipo === 'enumerado' ? { renderCell: (r: RegistroDinamico) => rotuloOpcao(c, r[c.campo]) } : {}),
        ...(c.tipo === 'listaEnumerado' ? { renderCell: (r: RegistroDinamico) => rotulosDaLista(c, r[c.campo]) } : {}),
      })),
    ];
    if (d.temAtivo) colunas.push({ header: 'Ativo', field: 'ativo', width: 100, renderCell: (r) => sim(Boolean(r.ativo)) });
    return colunas;
  }

  /** E4: registro travado não é excluído (o servidor recusa de novo). */
  override getBloqueioExclusao(record: RegistroDinamico): string | null {
    return bloqueado(this.descricao, record) ? mensagemBloqueio(this.descricao) : null;
  }

  getFiltros(): IFiltroConfig[] {
    const filtros: IFiltroConfig[] = [{ field: 'texto', label: this.descricao.campoPrincipal.titulo, type: 'text' }];
    if (this.descricao.temAtivo)
      filtros.push({
        field: 'ativo',
        label: 'Ativo',
        type: 'select',
        options: [
          { label: 'Todos', value: '' },
          { label: 'Sim', value: 'true' },
          { label: 'Não', value: 'false' },
        ],
      });
    return filtros;
  }
}
