import type React from 'react';
import type { BaseCadastroConfig, CadastroModalMode } from '../../../types/cadastro';

// Componente Lookup (campo de FK) — docs/spec_componente_lookup.md v1.0 (Regra 20).

/** Item de uma busca de FK (`ItemLookupDto` das rotas `/lookups`). */
/** Chave da FK: número (a maioria) ou texto (ex.: UF do Estado, RV-49). */
export type ChaveLookup = number | string;

export interface IItemLookup {
  id: ChaveLookup;
  descricao: string;
}

export type BuscaLookup = (texto: string) => Promise<IItemLookup[]>;

/** Formulário de cadastro reaproveitado pelo botão Info: o mesmo `renderForm` da tela de cadastro. */
export type FormCadastro = React.ComponentType<{ mode: CadastroModalMode; record: any; onSave: (dados: any) => void }>;

export interface ICadastroLookup {
  /** Rota da tela de cadastro (menu do usuário): o botão Info só aparece se ela estiver no menu. */
  rota: string;
  /** Carregado sob demanda: evita ciclo de import entre telas e o componente. */
  carregar: () => Promise<{ config: BaseCadastroConfig<any>; Form: FormCadastro }>;
}

export interface IEntradaLookup {
  /** Busca padrão: rota relativa (`{rota}?texto=`) ou função própria. A tela pode trocar a busca, não o cadastro. */
  busca: string | BuscaLookup;
  /** Cadastro da FK no sistema novo. */
  cadastro?: ICadastroLookup;
  /** FK sem cadastro no sistema novo: a pendência registrada no tasks.md (Regra 18). */
  pendencia?: string;
}
