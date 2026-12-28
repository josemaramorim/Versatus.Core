import type { CadastroModalMode } from '../../../types/cadastro';

// Cadastro em grade (cadastro dinâmico do legado) — docs/spec_cadastro_dinamico.md v1.0 §2 (Regra 22). O legado monta
// o cadastro sozinho a partir dos atributos FormGrade da classe (MostraForm.CriarCadastroDinamico); aqui a mesma ideia
// vem de uma descrição por cadastro.

export type RegistroDinamico = Record<string, any>;

export interface ICampoDinamico {
  /** Nome no DTO (camelCase). */
  campo: string;
  /** Título do FormGrade do legado. */
  titulo: string;
  tipo: 'texto' | 'booleano';
  /** Tamanho da coluna no banco (maxLength e a regra de tamanho). */
  tamanho?: number;
  /** Coluna NOT NULL: o campo é obrigatório. */
  obrigatorio?: boolean;
  /** Só editável na inclusão (ex.: UF do Estado). */
  somenteInclusao?: boolean;
  /** Grava em maiúsculas. */
  maiusculas?: boolean;
  /** Largura na lista (px). */
  largura?: number;
}

export interface IDescricaoCadastroDinamico {
  titulo: string;
  /** Rota da API, ex.: `/api/Pais`. */
  api: string;
  /** Campo da chave no DTO de resposta. */
  campoId: string;
  /** Título da coluna da chave na lista. */
  tituloId?: string;
  /** FormGrade(0, ..., true): primeiro campo, ao lado do Ativo. */
  campoPrincipal: ICampoDinamico;
  /** Os outros campos, na ordem do FormGrade. */
  campos: ICampoDinamico[];
  /** A classe tem Ativo. */
  temAtivo: boolean;
  /** Regras de tela próprias do cadastro (ex.: OP-ES-02): devolve o registro já com o campo trocado. */
  aoAlterar?: (campo: string, valor: any, registro: RegistroDinamico, modo: CadastroModalMode) => RegistroDinamico;
  /** Regras próprias que a tela confere antes de enviar (além de obrigatório e tamanho). O servidor repete todas. */
  validar?: (registro: RegistroDinamico, modo: CadastroModalMode) => string[];
}
