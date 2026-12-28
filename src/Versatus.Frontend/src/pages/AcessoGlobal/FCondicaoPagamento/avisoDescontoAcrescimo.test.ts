import { describe, it, expect } from 'vitest';
import { avisoDescontoAcrescimo, MSG_RECEBE_ACRESCIMO, MSG_RECEBE_DESCONTO } from './avisoDescontoAcrescimo';
import { CondicaoPagamentoCadastroConfig } from './CondicaoPagamentoCadastroConfig';

// docs/spec_entidade_parametros.md — EP-06 DescontoAcrescimoCondicaoPagto.
describe('EP-06 DescontoAcrescimoCondicaoPagto', () => {
  it('parâmetro ligado: nunca avisa', () => {
    expect(avisoDescontoAcrescimo(true, true, true)).toBeNull();
  });
  it('desligado e nada marcado: não avisa', () => {
    expect(avisoDescontoAcrescimo(false, false, false)).toBeNull();
  });
  it('desligado com acréscimo', () => {
    expect(avisoDescontoAcrescimo(false, true, false)).toBe(MSG_RECEBE_ACRESCIMO);
  });
  it('desligado com desconto', () => {
    expect(avisoDescontoAcrescimo(false, false, true)).toBe(MSG_RECEBE_DESCONTO);
  });
  it('desligado com os dois', () => {
    expect(avisoDescontoAcrescimo(false, true, true)).toBe(MSG_RECEBE_ACRESCIMO + '\r\n' + MSG_RECEBE_DESCONTO);
  });
  it('a config da tela usa o valor do parâmetro', () => {
    const dados = { recebeAcrescimo: true, recebeDesconto: false };
    expect(new CondicaoPagamentoCadastroConfig(false).getAvisoAposGravar(dados)).toBe(MSG_RECEBE_ACRESCIMO);
    expect(new CondicaoPagamentoCadastroConfig(true).getAvisoAposGravar(dados)).toBeNull();
  });
});
