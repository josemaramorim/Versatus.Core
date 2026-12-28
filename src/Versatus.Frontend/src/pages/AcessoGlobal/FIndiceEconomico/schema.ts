import { z } from 'zod';

// Regras do índice econômico — docs/spec_findiceeconomico.md §6 (E5-T09b0c0). O servidor é a fonte da verdade e
// repete todas (IndiceEconomicoService); aqui a tela confere antes de gravar, com o mesmo texto do servidor.

export const MSG = {
  descricaoObrigatoria: 'O campo Descrição é obrigatório', // VAL-IE-01 (ControleErro.cs:283, sem ponto)
  descricaoTamanho: 'A descrição deve ter no máximo 50 caracteres.', // VAL-IE-01
  siglaObrigatoria: 'O campo Sigla é obrigatório', // VAL-IE-02
  siglaTamanho: 'A sigla deve ter no máximo 10 caracteres.', // VAL-IE-02
  decimais: 'Decimais deve estar entre 0 e 5.', // VAL-IE-03
  tipoIndiceInvalido: 'Tipo de índice inválido.', // VAL-IE-04 (Regra 19)
  tipoCorrecaoInvalido: 'Tipo de correção inválido.',
  modoCorrecaoInvalido: 'Opção de dias não úteis inválida.',
  // VAL-IE-05 — ValorInvalidoException do legado (prefixo + item 1 do idioma)
  tipoCorrecaoComValores:
    'Valor inválido.\r\nPara alterar o tipo de correção deve ser excluído os lançamentos de valor para este índice econômico.',
} as const;

export const indiceEconomicoSchema = z
  .object({
    descricao: z.string().trim().min(1, MSG.descricaoObrigatoria).max(50, MSG.descricaoTamanho),
    sigla: z.string().trim().min(1, MSG.siglaObrigatoria).max(10, MSG.siglaTamanho),
    ativo: z.boolean(),
    casasDecimais: z.number().int(MSG.decimais).min(0, MSG.decimais).max(5, MSG.decimais),
  })
  .passthrough();

export interface IListasBanco {
  tiposIndice: number[];
  tiposCorrecao: number[];
  modosCorrecao: number[];
}

type Dados = {
  descricao: string;
  sigla: string;
  ativo: boolean;
  idTipoIndice: number | null;
  idTipoCorrecao: number | null;
  idModoCorrecao: number | null;
  casasDecimais: number;
};

/** 0 e nulo são "não informado" (o Real do banco tem 0); uma lista vazia (não carregou) fica para o servidor. */
const foraDaLista = (codigo: number | null, lista: number[]) => !!codigo && lista.length > 0 && !lista.includes(codigo);

/**
 * Todas as regras de §6 que a tela confere, na ordem do servidor. `original` = o registro aberto, para a VAL-IE-05.
 */
export function validarIndiceEconomico(
  dados: Dados,
  listas: IListasBanco,
  original?: { idTipoCorrecao: number | null; possuiValores: boolean },
): string[] {
  const r = indiceEconomicoSchema.safeParse(dados);
  const mensagens = r.success ? [] : [...new Set(r.error.issues.map((i) => i.message))];
  if (foraDaLista(dados.idTipoIndice, listas.tiposIndice)) mensagens.push(MSG.tipoIndiceInvalido);
  if (foraDaLista(dados.idTipoCorrecao, listas.tiposCorrecao)) mensagens.push(MSG.tipoCorrecaoInvalido);
  if (foraDaLista(dados.idModoCorrecao, listas.modosCorrecao)) mensagens.push(MSG.modoCorrecaoInvalido);
  if (
    mensagens.length === 0 &&
    original?.possuiValores &&
    (original.idTipoCorrecao ?? 0) !== (dados.idTipoCorrecao ?? 0)
  )
    mensagens.push(MSG.tipoCorrecaoComValores);
  return mensagens;
}

/** UI-I01 — com valores lançados, "Tipo correção" fica travado (o servidor recusa a troca, VAL-IE-05). */
export function tipoCorrecaoTravado(registro: { possuiValores: boolean }): boolean {
  return registro.possuiValores;
}
