import { describe, it, expect, vi } from 'vitest';
import { deveLimparCpfCnpj, MSG_CPF_CNPJ_INVALIDO } from './cpfCnpj';
import { EntidadeCadastroConfig } from './EntidadeCadastroConfig';

// Legado VerificaEntidade.EmitirMsgCpfCnpjInvalido (parâmetro AceitaCnpjCpfInvalido).
describe('CPF/CNPJ ao sair do campo', () => {
  it('número válido ou vazio: mantém e não pergunta', () => {
    const confirmar = vi.fn();
    expect(deveLimparCpfCnpj('529.982.247-25', true, confirmar)).toBe(false);
    expect(deveLimparCpfCnpj('', true, confirmar)).toBe(false);
    expect(confirmar).not.toHaveBeenCalled();
  });

  it('inválido com o parâmetro desligado: mantém sem perguntar (o servidor recusa ao gravar)', () => {
    const confirmar = vi.fn();
    expect(deveLimparCpfCnpj('111.111.111-11', false, confirmar)).toBe(false);
    expect(confirmar).not.toHaveBeenCalled();
  });

  it('inválido com o parâmetro ligado: pergunta com o texto do legado; aceitar mantém, recusar limpa', () => {
    const sim = vi.fn(() => true);
    expect(deveLimparCpfCnpj('111.111.111-11', true, sim)).toBe(false);
    expect(sim).toHaveBeenCalledWith(MSG_CPF_CNPJ_INVALIDO);
    expect(deveLimparCpfCnpj('11.111.111/1111-11', true, () => false)).toBe(true);
  });
});

// Parâmetro CpfCnpjObrigatorio = "Avisar e deixar seguir": o servidor grava e devolve o aviso.
describe('Aviso do CPF/CNPJ depois de gravar', () => {
  it('a Entidade expõe o aviso devolvido pelo servidor', () => {
    const cfg = new EntidadeCadastroConfig();
    const aviso = "Para a entidade do tipo 'Fisica' é aconselhável preenchimento do CPF.";
    expect(cfg.getAvisoAposGravar({ mensagemValidacaoCpfCnpj: aviso })).toBe(aviso);
    expect(cfg.getAvisoAposGravar({ mensagemValidacaoCpfCnpj: null })).toBeNull();
  });
});
