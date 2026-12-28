import { z } from 'zod';

// Regras do tipo de documento — docs/spec_ftipodocumento.md §6 (E5-T09b0b). O servidor é a fonte da verdade e
// repete todas (TipoDocumentoService); aqui a tela confere antes de gravar, com o mesmo texto do servidor.

export const MSG = {
  descricaoObrigatoria: 'O campo Descrição é obrigatório', // VAL-TD-01 (ControleErro.cs:283, sem ponto)
  descricaoTamanho: 'A descrição deve ter no máximo 100 caracteres.', // VAL-TD-02
  siglaObrigatoria: 'O campo Sigla é obrigatório', // VAL-TD-03
  siglaTamanho: 'A sigla deve ter no máximo 5 caracteres.', // VAL-TD-04
  disponibilidadeInvalida: 'Disponibilidade inválida.', // VAL-TD-05 (Regra 19)
  sequencialIniciado: 'O sequencial deste tipo de documento já foi iniciado e não pode ser desligado.', // VAL-TD-06
} as const;

export const tipoDocumentoSchema = z
  .object({
    descricao: z.string().trim().min(1, MSG.descricaoObrigatoria).max(100, MSG.descricaoTamanho),
    siglaDocumento: z.string().trim().min(1, MSG.siglaObrigatoria).max(5, MSG.siglaTamanho),
    ativo: z.boolean(),
    sequencial: z.boolean(),
    idDisponibilidade: z.number().int(),
  })
  .passthrough();

/**
 * Todas as regras de §6 que a tela confere, na ordem do servidor. `disponiveis` = os códigos da lista do banco
 * (vazia enquanto não carregou: aí a conferência fica só no servidor). `original` = o registro aberto, para a VAL-TD-06.
 */
export function validarTipoDocumento(
  dados: { descricao: string; siglaDocumento: string; ativo: boolean; sequencial: boolean; idDisponibilidade: number },
  disponiveis: number[],
  original?: { sequencial: boolean; sequencialIniciado: boolean },
): string[] {
  const r = tipoDocumentoSchema.safeParse(dados);
  const mensagens = r.success ? [] : r.error.issues.map((i) => i.message);
  if (disponiveis.length > 0 && !disponiveis.includes(dados.idDisponibilidade)) mensagens.push(MSG.disponibilidadeInvalida);
  if (mensagens.length === 0 && original?.sequencial && original.sequencialIniciado && !dados.sequencial)
    mensagens.push(MSG.sequencialIniciado);
  return mensagens;
}

/** UI-T01 — binderControl_AfterAction (FTipoDocumento.cs:256-263): sequencial iniciado trava "Gerar sequencial". */
export function sequencialTravado(registro: { sequencialIniciado: boolean }): boolean {
  return registro.sequencialIniciado;
}
