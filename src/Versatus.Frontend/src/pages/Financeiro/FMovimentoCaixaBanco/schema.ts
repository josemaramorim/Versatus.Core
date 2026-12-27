import { z } from 'zod';
import type { IMovimentoEdicao } from './types';

// Regras de campo do lançamento manual — docs/spec_fmovimentocaixabanco.md §6 (E5-T09a). O backend é a fonte da
// verdade e repete todas: aqui só o que a tela confere antes de gravar, com o texto exato do servidor.

export const MSG = {
  caixaBanco: 'Caixa ou Banco não informados.', // VAL-E5-04
  operacao: 'Operação não informada.', // VAL-E5-05
  foraDaFaixa: 'Valor inválido.\r\nValor fora da faixa permitida.', // VAL-E5-17
  tipoEntidade: 'Para lançar movimento de entidade, deve ser informado o tipo da entidade.', // VAL-E5-13
  naturezaEntidade: 'Para lançar movimento de entidade, deve ser informado a natureza da entidade.', // VAL-E5-14
  entidade: 'Para lançar movimento de entidade, deve ser informado a entidade', // VAL-E5-15 (sem ponto, como o legado)
  obrigatorio: 'Campo obrigatório.',
} as const;

export const movimentoSchema = z
  .object({
    idCaixaBanco: z.number().int().positive(MSG.caixaBanco),
    idOperacao: z.number().int().positive(MSG.operacao),
    dataMovimento: z.string({ error: MSG.obrigatorio }).min(1, MSG.obrigatorio),
    idNatureza: z.number().int().positive(MSG.obrigatorio),
    valor: z.number({ error: MSG.obrigatorio }).min(0, MSG.foraDaFaixa),
    lancaMovtoEntidade: z.boolean(),
    tipoEntidade: z.number().nullable(),
    idNaturezaEntidade: z.number().nullable(),
    idEntidade: z.number().nullable(),
  })
  .passthrough()
  .superRefine((m, ctx) => {
    if (!m.lancaMovtoEntidade) return;
    if (!m.tipoEntidade) ctx.addIssue({ code: 'custom', path: ['tipoEntidade'], message: MSG.tipoEntidade });
    else if (!m.idNaturezaEntidade) ctx.addIssue({ code: 'custom', path: ['idNaturezaEntidade'], message: MSG.naturezaEntidade });
    else if (!m.idEntidade) ctx.addIssue({ code: 'custom', path: ['idEntidade'], message: MSG.entidade });
  });

export type MovimentoValidado = z.infer<typeof movimentoSchema> & IMovimentoEdicao;
