import { z } from 'zod';

// Regras do histórico padrão — docs/spec_fhistoricopadrao.md §6 (E5-T09b0a). O servidor é a fonte da verdade e
// repete todas (HistoricoPadraoService); aqui a tela confere antes de gravar, com o mesmo texto do servidor.

export const MSG = {
  descricaoObrigatoria: 'O campo Descrição é obrigatório', // VAL-HP-02 (ControleErro.cs:283, sem ponto)
  descricaoTamanho: 'A descrição deve ter no máximo 100 caracteres.', // VAL-HP-03
  regraInvalida: (marcacao: string) => `A propriedade ${marcacao} não é válida para a regra do Histórico Padrão.`, // VAL-HP-01
} as const;

export const historicoPadraoSchema = z
  .object({
    descricao: z.string().trim().min(1, MSG.descricaoObrigatoria).max(100, MSG.descricaoTamanho),
    ativo: z.boolean(),
    idProcesso: z.number().int().nullable(),
    textoPadrao: z.string().nullable(),
  })
  .passthrough();

/** HistoricoPadrao.cs:33 (regraHistoricoPattern). */
const MARCACAO = /{([^}]+)}/g;

/**
 * VAL-HP-01 — ValidarTextoPadrao (HistoricoPadrao.cs:98-112): a primeira marcação que não é campo do processo, com as
 * chaves, ou null. Texto nulo passa; processo 0 ou nulo torna inválida qualquer marcação; sem diferenciar maiúsculas.
 */
export function primeiraMarcacaoInvalida(idProcesso: number | null, texto: string | null, campos: string[]): string | null {
  if (texto == null) return null;
  const aceitos = (idProcesso ?? 0) === 0 ? [] : campos.map((c) => c.toLowerCase());
  for (const m of texto.matchAll(MARCACAO)) if (!aceitos.includes(m[1].toLowerCase())) return m[0];
  return null;
}

/** Todas as regras de §6 que a tela confere: devolve as mensagens, na ordem do servidor. */
export function validarHistorico(
  dados: { descricao: string; ativo: boolean; idProcesso: number | null; textoPadrao: string | null },
  campos: string[],
): string[] {
  const r = historicoPadraoSchema.safeParse(dados);
  const mensagens = r.success ? [] : r.error.issues.map((i) => i.message);
  const invalida = primeiraMarcacaoInvalida(dados.idProcesso, dados.textoPadrao, campos);
  if (invalida) mensagens.push(MSG.regraInvalida(invalida));
  return mensagens;
}
