import { describe, expect, it } from 'vitest';
import {
  aplicarTrocaPais, cadastroRapidoDoServidor, camposDaCidadeTravados, comBairro, corpoCadastroRapido, enderecoComCidadeNova,
  MSG_BAIRRO_OBRIGATORIO, resultadoCadastroRapido, tituloCadastroRapido, TOOLTIP_NOVA_CIDADE, TOOLTIP_NOVO_BAIRRO,
  validarCadastroRapido, type ICadastroRapido,
} from './cadastroRapido';
import { enderecoVazio } from './enderecos';

// RV-38a2 — spec docs/spec_cadastro_bairro_cidade.md v1.0.

const form = (p: Partial<ICadastroRapido> = {}): ICadastroRapido => ({
  idCidade: null, cidade: 'Santos', uf: 'SP', idPais: 1, cep: '11010-000', codigoIBGE: '3548500', bairro: 'Gonzaga', ...p,
});

describe('cadastro rápido de cidade/bairro', () => {
  it('OP-CR-10: títulos da janela e textos de ajuda do legado', () => {
    expect(tituloCadastroRapido('cidade')).toBe('Cadastro cidade/bairro');
    expect(tituloCadastroRapido('bairro')).toBe('Cadastro bairro');
    expect(TOOLTIP_NOVA_CIDADE).toBe('Clicar para cadastrar uma nova cidade');
    expect(TOOLTIP_NOVO_BAIRRO).toBe('Clicar para cadastrar uma novo bairro');
  });

  it('OP-CR-11: modo Bairro trava os campos da cidade', () => {
    expect(camposDaCidadeTravados('bairro')).toBe(true);
    expect(camposDaCidadeTravados('cidade')).toBe(false);
  });

  it('CR-D2: valores iniciais do servidor', () => {
    expect(cadastroRapidoDoServidor({ uf: 'EX', idPais: 2, bairro: 'EXTERIOR' })).toEqual({
      idCidade: null, cidade: '', uf: 'EX', idPais: 2, cep: '', codigoIBGE: '', bairro: 'EXTERIOR',
    });
  });

  it('OP-CR-14: trocar para país de fora aplica CEP, IBGE e UF do exterior e o bairro EXTERIOR', () => {
    const r = aplicarTrocaPais(form(), 2, { cep: '00000000', codigoIBGE: '9999999', uf: 'EX', limparCidadeEBairro: false, bairro: 'EXTERIOR' });
    expect(r).toMatchObject({ idPais: 2, cep: '00000000', codigoIBGE: '9999999', uf: 'EX', cidade: 'Santos', bairro: 'EXTERIOR' });
  });

  it('OP-CR-13: trocar para o país da filial limpa a cidade e o bairro', () => {
    const r = aplicarTrocaPais(form(), 1, { cep: null, codigoIBGE: null, uf: null, limparCidadeEBairro: true, bairro: null });
    expect(r).toMatchObject({ idPais: 1, cep: '', codigoIBGE: '', uf: null, cidade: '', bairro: '' });
  });

  it('OP-CR-13: sem limpar e sem bairro padrão, o bairro digitado fica', () => {
    expect(aplicarTrocaPais(form(), 3, { limparCidadeEBairro: false, bairro: null }).bairro).toBe('Gonzaga');
  });

  it('VAL-CR-02: bairro vazio é recusado nos dois modos', () => {
    expect(validarCadastroRapido('cidade', form({ bairro: '   ' }))).toEqual([MSG_BAIRRO_OBRIGATORIO]);
    expect(validarCadastroRapido('bairro', form({ bairro: '' }))).toEqual([MSG_BAIRRO_OBRIGATORIO]);
    expect(MSG_BAIRRO_OBRIGATORIO).toBe('Deve ser informado o bairro.');
  });

  it('VAL-CR-03: modo Cidade exige cidade, UF e país; modo Bairro não', () => {
    expect(validarCadastroRapido('cidade', form({ cidade: '', uf: null, idPais: null }))).toEqual([
      'O campo Cidade é obrigatório', 'O campo UF é obrigatório', 'O campo País é obrigatório',
    ]);
    expect(validarCadastroRapido('bairro', form({ cidade: '', uf: null, idPais: null }))).toEqual([]);
  });

  it('OP-CR-15: corpo da gravação em cada modo', () => {
    expect(corpoCadastroRapido('cidade', form({ cidade: ' Santos ', bairro: ' Gonzaga ', codigoIBGE: '' }))).toEqual({
      descricao: 'Santos', uf: 'SP', idPais: 1, cep: '11010000', codigoIBGE: null, bairro: 'Gonzaga',
    });
    expect(corpoCadastroRapido('bairro', form({ idCidade: 9, bairro: ' Centro ' }))).toEqual({ descricao: 'Centro', idCidade: 9, ativo: true });
    expect(corpoCadastroRapido('cidade', form({ cep: '' })).cep).toBeNull();
  });

  it('resultado da gravação em cada modo', () => {
    expect(resultadoCadastroRapido('cidade', {
      cidade: { idCidade: 11, descricao: 'Santos', uf: 'SP' }, bairro: { idBairro: 22, descricao: 'Gonzaga' },
    })).toEqual({ cidade: { id: 11, descricao: 'Santos - SP' }, bairro: { id: 22, descricao: 'Gonzaga' } });
    expect(resultadoCadastroRapido('bairro', { idBairro: 22, descricao: 'Centro' })).toEqual({ cidade: null, bairro: { id: 22, descricao: 'Centro' } });
  });

  it('OP-CR-04: cidade nova limpa o CEP (o servidor recarrega) e o bairro novo entra depois', () => {
    const e = { ...enderecoVazio(), cep: '01001000', idCidade: 1, cidade: 'São Paulo', idBairro: 5, bairro: 'Sé', logradouro: 'Praça' };
    const comCidade = enderecoComCidadeNova(e, { id: 11, descricao: 'Santos - SP' });
    expect(comCidade).toMatchObject({ cep: '', idCidade: 11, cidade: 'Santos - SP', idBairro: null, bairro: '', logradouro: 'Praça' });
    expect(comBairro(comCidade, { id: 22, descricao: 'Gonzaga' })).toMatchObject({ idCidade: 11, idBairro: 22, bairro: 'Gonzaga' });
  });
});
