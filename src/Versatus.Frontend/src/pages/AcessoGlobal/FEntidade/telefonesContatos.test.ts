import { describe, it, expect } from 'vitest';
import {
  MSG_CONTATO_REPETIDO, MSG_CPF_INVALIDO, MSG_NOME_CONTATO, MSG_TIPO_CONTATO, MSG_TIPO_TELEFONE, TIPOS_TELEFONE,
  contatoDoBackend, contatoParaBackend, contatoVazio, digitos, emailValido, msgEmail, tamanhoTelefone, telefoneDoBackend,
  telefoneParaBackend, telefoneVazio, validarContato, validarNascimento, validarTelefone, type IContato,
} from './telefonesContatos';

// spec docs/spec_entidade_telefones_contatos.md v1.0 — regras do diálogo (o servidor repete ao gravar, RT-D4).
const HOJE = new Date(2026, 11, 29);
const CPF_VALIDO = '529.982.247-25';
const contato = (c: Partial<IContato> = {}): IContato => ({ ...contatoVazio(), idTipoContato: 1, nome: 'Ana', ...c });

describe('telefone', () => {
  it('tipo com os quatro códigos do legado (Regra 19)', () => {
    expect(TIPOS_TELEFONE.map((t) => t.codigo)).toEqual([14, 15, 16, 17]);
  });

  it('VAL-TE-02: tipo obrigatório', () => {
    expect(validarTelefone({ ...telefoneVazio(), telefone: '999998888' }, 1)).toEqual([MSG_TIPO_TELEFONE]);
    expect(validarTelefone({ ...telefoneVazio(), tipo: 17, telefone: '999998888' }, 1)).toEqual([]);
  });

  it('VAL-TE-01: preenchido fora de 6..14, com a linha; vazio não conta', () => {
    const t = { ...telefoneVazio(), tipo: 14 };
    expect(tamanhoTelefone({ ...t, telefone: '12345' }, 3)).toBe(
      'O telefone deve conter no mínimo 6 e no máximo 14 caracteres.\r\nVerifique na(s) linha(s) abaixo:\r\n\r\nLin:3\r\n',
    );
    expect(tamanhoTelefone({ ...t, telefone: '123456' }, 1)).toBeNull();
    expect(tamanhoTelefone({ ...t, telefone: '12345678901234' }, 1)).toBeNull();
    expect(tamanhoTelefone({ ...t, telefone: '123456789012345' }, 1)).not.toBeNull();
    expect(tamanhoTelefone({ ...t, observacao: '(65)9688-5229' }, 1)).toBeNull(); // importados do dev
  });

  it('OP-TE-01: DDD, DDI e telefone só dígitos, até o tamanho da coluna', () => {
    expect(digitos('(65) 9', 3)).toBe('659');
    expect(digitos('9 9999-88887777777', 15)).toBe('999998888777777');
  });

  it('vai e volta do servidor, com texto vazio como nulo', () => {
    const t = telefoneDoBackend({ idEntidadeTelefone: 7, tipoTelefone: 17, ddd: null, telefone: '999998888', observacao: '(65)9688-5229' });
    expect(t).toEqual({ id: 7, tipo: 17, ddd: '', ddi: '', telefone: '999998888', observacao: '(65)9688-5229' });
    expect(telefoneParaBackend(t)).toEqual({
      idEntidadeTelefone: 7, tipoTelefone: 17, ddd: null, ddi: null, telefone: '999998888', observacao: '(65)9688-5229',
    });
  });
});

describe('contato', () => {
  it('VAL-CO-06: tipo e nome obrigatórios (RT-D3)', () => {
    expect(validarContato(contatoVazio(), [], false, HOJE)).toEqual([MSG_TIPO_CONTATO, MSG_NOME_CONTATO]);
  });

  it('VAL-CO-01: mesmo tipo e mesmo nome, sem diferenciar maiúsculas', () => {
    expect(validarContato(contato({ nome: 'ANA ' }), [contato()], false, HOJE)).toEqual([MSG_CONTATO_REPETIDO]);
    expect(validarContato(contato(), [contato({ idTipoContato: 2 })], false, HOJE)).toEqual([]);
  });

  it('VAL-CO-02: CPF inválido recusado com o parâmetro desligado; ligado, a tela pergunta (VAL-CO-03)', () => {
    expect(validarContato(contato({ cpf: '123.456.789-00' }), [], false, HOJE)).toEqual([MSG_CPF_INVALIDO]);
    expect(validarContato(contato({ cpf: '123.456.789-00' }), [], true, HOJE)).toEqual([]);
    expect(validarContato(contato({ cpf: CPF_VALIDO }), [], false, HOJE)).toEqual([]);
  });

  it('VAL-CO-04: nascimento anterior a hoje', () => {
    expect(validarNascimento('2026-12-28', HOJE)).toBeNull();
    expect(validarNascimento('', HOJE)).toBeNull();
    expect(validarNascimento('2026-12-29', HOJE)).toBe(
      "A data nascimento '29/12/2026' informada deve ser INFERIOR a data atual (29/12/2026).",
    );
  });

  it('VAL-CO-05: e-mail pela expressão do legado, vários com ";" (RT-D2: vale o informado)', () => {
    expect(emailValido('ana@empresa.com.br')).toBe(true);
    expect(emailValido('ana@empresa.com.br;fin@empresa.com')).toBe(true);
    expect(emailValido('ana@empresa.com.br; fin@empresa.com')).toBe(false);
    expect(emailValido('ana@empresa')).toBe(false);
    expect(validarContato(contato({ email: 'ana@empresa' }), [], false, HOJE)).toEqual([msgEmail('ana@empresa')]);
  });

  it('OP-CO-01: CPF vai só com os dígitos; texto vazio vai nulo; nascimento sem hora', () => {
    const corpo = contatoParaBackend(contato({ cpf: CPF_VALIDO, rg: ' ', dataNascimento: '1990-05-01' }));
    expect(corpo).toMatchObject({ idTipoContato: 1, nome: 'Ana', cpf: '52998224725', rg: null, dataNascimento: '1990-05-01', email: null });
    const volta = contatoDoBackend({
      idEntidadeContato: 3, idTipoContato: 1, tipoContato: { descricao: 'Comercial' }, nome: 'Ana', dataNascimento: '1990-05-01T00:00:00',
    });
    expect(volta).toMatchObject({ id: 3, tipoContato: 'Comercial', dataNascimento: '1990-05-01', cpf: '' });
  });
});
