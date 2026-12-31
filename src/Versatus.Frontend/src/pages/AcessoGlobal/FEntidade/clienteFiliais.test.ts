// Papel Cliente, parte 3 — docs/spec_entidade_cliente_parte3.md v1.0: regras da aba Filial na tela.
import { describe, expect, it } from 'vitest';
import {
  MSG_FILIAL_ALTERADA, MSG_FILIAL_LOGADA, MSG_FILIAL_OBRIGATORIA, MSG_FILIAL_REPETIDA, filialVazia, listasDoBackend,
  motivoNaoExcluirFilial, msgFilialSemAcesso, validarFilial, type IFilialCliente,
} from './clienteListas';
import { clienteDoBackend, clienteParaBackend } from './cliente';

const linha = (idFilial: number | null, extra: Partial<IFilialCliente> = {}): IFilialCliente =>
  ({ ...filialVazia(), idFilial, ...extra });

describe('diálogo Filial', () => {
  it('OP-CF-01: linha nova nasce ativa', () => {
    expect(filialVazia()).toEqual({ idFilial: null, nomeFilial: '', ativo: true, gravada: false, logada: false });
  });
  it('VAL-CF-04: filial obrigatória', () => {
    expect(validarFilial(linha(null), [])).toEqual([MSG_FILIAL_OBRIGATORIA]);
  });
  it('VAL-CF-01: a mesma filial duas vezes', () => {
    expect(validarFilial(linha(2), [linha(2)])).toEqual([MSG_FILIAL_REPETIDA]);
    expect(validarFilial(linha(2), [linha(1)])).toEqual([]);
  });
  it('VAL-CF-02: a filial de uma linha gravada não muda; o Ativo muda', () => {
    const gravada = linha(1, { gravada: true });
    expect(validarFilial(linha(2), [], gravada)).toEqual([MSG_FILIAL_ALTERADA]);
    expect(validarFilial({ ...gravada, ativo: false }, [], gravada)).toEqual([]);
  });
});

describe('Excluir', () => {
  it('CL3-D1: a filial logada não sai', () => {
    expect(motivoNaoExcluirFilial(linha(1, { gravada: true, logada: true }), [1, 2], 7)).toBe(MSG_FILIAL_LOGADA);
  });
  it('VAL-CF-03: só sai a filial a que o usuário tem acesso', () => {
    expect(motivoNaoExcluirFilial(linha(3, { gravada: true }), [1, 2], 7)).toBe(msgFilialSemAcesso(7, 3));
    expect(msgFilialSemAcesso(7, 3)).toBe('O usuário 7 não tem acesso à filial 3; a filial não pode ser retirada do cliente.');
    expect(motivoNaoExcluirFilial(linha(2, { gravada: true }), [1, 2], 7)).toBeNull();
  });
  it('linha ainda não gravada sai sem conferir', () => {
    expect(motivoNaoExcluirFilial(linha(3), [1], 7)).toBeNull();
  });
});

describe('corpo enviado e lido', () => {
  const lido = {
    existe: true, filiaisUsuario: [1, 2], idUsuarioLogado: 7,
    filiais: [{ idFilial: 1, nomeFilial: 'Matriz', ativo: false, gravada: true, logada: true }],
  };
  it('lê as filiais, as do usuário e o usuário', () => {
    const c = clienteDoBackend(lido);
    expect(c.filiais).toEqual([{ idFilial: 1, nomeFilial: 'Matriz', ativo: false, gravada: true, logada: true }]);
    expect(c.filiaisUsuario).toEqual([1, 2]);
    expect(c.idUsuarioLogado).toBe(7);
    expect(listasDoBackend({}).filiais).toEqual([]);
  });
  it('envia só filial e Ativo', () => {
    const c = clienteDoBackend(lido);
    expect(clienteParaBackend({ ...c, filiais: [...c.filiais, linha(2)] }).filiais).toEqual([
      { idFilial: 1, ativo: false }, { idFilial: 2, ativo: true },
    ]);
  });
  it('CL3-D4: cliente ainda não gravado não envia a grade', () => {
    expect(clienteParaBackend(clienteDoBackend({ ...lido, existe: false })).filiais).toBeNull();
  });
});
