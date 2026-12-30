import type { CadastroModalMode } from '../../../types/cadastro';
import type { TipoLookup } from '../../common/Lookup/catalogo';

// Cadastro em grade (cadastro dinâmico do legado) — docs/spec_cadastro_dinamico.md v1.0 §2 (Regra 22). O legado monta
// o cadastro sozinho a partir dos atributos FormGrade da classe (MostraForm.CriarCadastroDinamico); aqui a mesma ideia
// vem de uma descrição por cadastro.

export type RegistroDinamico = Record<string, any>;

export interface ICampoDinamico {
  /** Nome no DTO (camelCase). */
  campo: string;
  /** Título do FormGrade do legado. */
  titulo: string;
  /**
   * `fk`: campo de chave estrangeira, com o componente Lookup (Regra 20) — extensão E1. `enumerado`: lista fixa de
   * opções (coluna de enum, Regra 19) — extensão E5. `inteiro`: só dígitos, gravado como número — extensão E8.
   * `listaEnumerado`: vários valores de uma lista de opções (E5/E7), gravados pelo servidor numa tabela filha, um por
   * linha (ex.: tipos de forma de pagamento do Conceito do cliente) — extensão E9.
   */
  tipo: 'texto' | 'booleano' | 'fk' | 'enumerado' | 'inteiro' | 'listaEnumerado';
  /** Opções do `enumerado` (E5): o valor gravado e o rótulo do legado. */
  opcoes?: { valor: number | string; rotulo: string }[];
  /**
   * E7: as opções do `enumerado` vêm do banco (GLOTIPOENUMERADO, filhos deste idPai — Regra 19), pela rota
   * /api/TipoEnumerado/{idPai}. A tela as carrega ao abrir e preenche `opcoes`.
   */
  opcoesDoBanco?: number;
  /** E6: o campo só aparece quando a condição é verdadeira (ex.: o legado esconde o controle). Escondido, não é conferido. */
  visivel?: (registro: RegistroDinamico) => boolean;
  /** Tipo do catálogo de lookups (obrigatório em `fk`). */
  lookup?: TipoLookup;
  /** Só mostrado, nunca editado nem enviado (ex.: UF do Bairro, que vem da cidade) — extensão E2. */
  somenteLeitura?: boolean;
  /** Campo do DTO mostrado na lista no lugar deste (ex.: `descricaoPais` para `idPais`). */
  colunaLista?: string;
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
  /**
   * Regras de tela próprias do cadastro (ex.: OP-ES-02): devolve o registro já com o campo trocado. Pode consultar o
   * servidor e devolver uma Promise (ex.: país da Cidade) — extensão E3.
   */
  aoAlterar?: (
    campo: string,
    valor: any,
    registro: RegistroDinamico,
    modo: CadastroModalMode,
  ) => RegistroDinamico | Promise<RegistroDinamico>;
  /** Regras próprias que a tela confere antes de enviar (além de obrigatório e tamanho). O servidor repete todas. */
  validar?: (registro: RegistroDinamico, modo: CadastroModalMode) => string[];
  /**
   * Trava de registro — extensão E4: campo booleano do DTO de resposta (ex.: `permiteAlterar`). Falso → o registro só
   * pode ser visto: nada editável, sem gravar e sem excluir. O servidor confere de novo.
   */
  campoPermiteAlterar?: string;
  /** Mensagem da trava (E4). */
  mensagemBloqueio?: string;
}
