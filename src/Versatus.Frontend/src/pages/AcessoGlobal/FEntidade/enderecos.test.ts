import { describe, expect, it } from 'vitest';
import {
  MSG_BAIRRO_AVISO, MSG_BAIRRO_BLOQUEAR, MSG_ENTREGA_PADRAO_INATIVO, MSG_LOGRADOURO, acaoBairro, aplicarSugestao, enderecoParaBackend,
  enderecoVazio, logradouroTravado, mostraPadrao, querySugestao, trocarCidade, trocarTipo, validarEndereco, type IEndereco,
} from './enderecos';

// spec_entidade_enderecos v1.0 — regras do diálogo (VAL-EN-01..07, OP-EN-01, 02, 04, 06) e o corpo enviado.
const valido = (x: Partial<IEndereco> = {}): IEndereco => ({
  ...enderecoVazio(), cep: '01001000', idCidade: 1, idTipoLogradouro: 1, logradouro: 'Sé', idBairro: 1, ...x,
});

describe('endereços da Entidade', () => {
  it('OP-EN-01: novo é ativo, Comercial/Residencial e não padrão', () => {
    expect(enderecoVazio()).toMatchObject({ tipo: 10, ativo: true, padrao: false });
  });
  it('OP-EN-02: trocar o tipo desmarca Padrão; Padrão só com Entrega', () => {
    expect(trocarTipo(valido({ tipo: 12, padrao: true }), 11).padrao).toBe(false);
    expect(mostraPadrao(valido({ tipo: 12 }))).toBe(true);
    expect(mostraPadrao(valido({ tipo: 10 }))).toBe(false);
  });
  it('OP-EN-04: trocar a cidade limpa o bairro', () => {
    expect(trocarCidade(valido(), 2, 'Campinas')).toMatchObject({ idCidade: 2, cidade: 'Campinas', idBairro: null, bairro: '' });
  });
  it('OP-EN-06: sem cidade e sem CEP o logradouro fica travado', () => {
    expect(logradouroTravado(valido({ idCidade: null, cep: '' }))).toBe(true);
    expect(logradouroTravado(valido({ idCidade: null, cep: '01001-000' }))).toBe(false);
    expect(logradouroTravado(valido({ idCidade: 1, cep: '' }))).toBe(false);
  });
  it('VAL-EN-01: Entrega padrão inativo', () => {
    expect(validarEndereco(valido({ tipo: 12, padrao: true, ativo: false }), null).erros).toContain(MSG_ENTREGA_PADRAO_INATIVO);
  });
  it('VAL-EN-02 e 06: logradouro, cidade, CEP e tipo de logradouro obrigatórios', () => {
    const r = validarEndereco(valido({ logradouro: '', idCidade: null, cep: '', idTipoLogradouro: null }), null).erros;
    expect(r).toEqual(expect.arrayContaining([MSG_LOGRADOURO, 'O campo Cidade é obrigatório', 'O campo CEP é obrigatório',
      'O campo Tipo de logradouro é obrigatório']));
  });
  it('VAL-EN-07: tamanhos', () => {
    const r = validarEndereco(valido({ logradouro: 'x'.repeat(61), complemento: 'x'.repeat(61), caixaPostal: 'x'.repeat(11) }), null).erros;
    expect(r).toHaveLength(3);
    expect(validarEndereco(valido({ logradouro: 'x'.repeat(60), complemento: 'x'.repeat(60), caixaPostal: 'x'.repeat(10) }), null).erros)
      .toHaveLength(0);
  });
  it.each([
    ['BloquearSalvar', [MSG_BAIRRO_BLOQUEAR], null],
    ['Avisar', [], MSG_BAIRRO_AVISO],
    [null, [], MSG_BAIRRO_AVISO],
    ['', [], MSG_BAIRRO_AVISO],
    ['NaoValidar', [], null],
  ])('VAL-EN-03/04: sem bairro com AcaoBairroEntidade = %s', (param, erros, aviso) => {
    const r = validarEndereco(valido({ idBairro: null }), param);
    expect(r.erros).toEqual(erros);
    expect(r.aviso).toBe(aviso);
  });
  it('acaoBairro: outro valor age como Avisar', () => {
    expect(acaoBairro('xpto')).toBe('Avisar');
    expect(acaoBairro('bloquearsalvar')).toBe('BloquearSalvar');
  });
  it('aplica a sugestão do servidor', () => {
    const e = aplicarSugestao(enderecoVazio(), { cep: '01001000', idCidade: 1, descricaoCidade: 'São Paulo', uf: 'SP', pais: 'Brasil',
      idTipoLogradouro: 1, descricaoTipoLogradouro: 'Rua', logradouro: 'Sé', complemento: null, idBairro: 0, descricaoBairro: null });
    expect(e).toMatchObject({ cep: '01001000', idCidade: 1, cidade: 'São Paulo', uf: 'SP', pais: 'Brasil', idBairro: null, complemento: '' });
  });
  it('monta a query da sugestão só com o que tem valor', () => {
    expect(querySugestao(valido({ cep: '01001-000', idBairro: null, logradouro: '' }), 'cep')).toBe('trocou=cep&cep=01001000&idCidade=1&idTipoLogradouro=1');
  });
  it('corpo enviado: CEP só com dígitos, número vazio = null, Padrão só com Entrega', () => {
    expect(enderecoParaBackend(valido({ cep: '01001-000', numero: '', padrao: true, tipo: 10 }))).toMatchObject({
      idEntidadeEndereco: null, cep: '01001000', numero: null, padrao: false, tipoEndereco: 10, idCidade: 1,
    });
    expect(enderecoParaBackend(valido({ id: 4, numero: '12', padrao: true, tipo: 12 }))).toMatchObject({ idEntidadeEndereco: 4, numero: 12, padrao: true });
  });
});
