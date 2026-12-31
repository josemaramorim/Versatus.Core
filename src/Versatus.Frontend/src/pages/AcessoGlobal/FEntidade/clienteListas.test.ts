// Papel Cliente, parte 2 — docs/spec_entidade_cliente_parte2.md v1.0: regras dos diálogos das cinco listas.
import { describe, expect, it } from 'vitest';
import {
  MSG_CARTAO_REPETIDO, MSG_CPF_INVALIDO, MSG_DESCRICAO_BEM, MSG_GRAU_PARENTE, MSG_NOME_CARTAO, MSG_NOME_PARENTE,
  MSG_NOME_REFERENCIA, MSG_NOME_SOCIO, MSG_SITUACAO_BEM, MSG_SOCIO_CPF_REPETIDO, MSG_SOCIO_NOME_CPF_REPETIDO,
  MSG_SOCIO_NOME_REPETIDO, MSG_TIPO_BEM, MSG_TIPO_CARTAO, MSG_TIPO_PARENTE, MSG_TIPO_REFERENCIA, MSG_VALOR_FORA_FAIXA,
  bemVazio, cartaoVazio, listasDoBackend, listasParaBackend, mostraParentes, mostraSocios, parenteVazio, referenciaVazia,
  socioRepetido, socioVazio, validarBem, validarCartao, validarDataCadastro, validarParente, validarReferencia, validarSocio,
} from './clienteListas';
import { clienteDoBackend, clienteParaBackend } from './cliente';

const hoje = new Date(2026, 11, 31);
const CPF_VALIDO = '52998224725';

describe('Cartão (§3.1)', () => {
  it('VAL-CC-01: mesmo tipo e mesmo nome, sem diferenciar maiúsculas', () => {
    expect(validarCartao({ tipoCartao: 563, nome: 'VISA' }, [{ tipoCartao: 563, nome: 'visa' }])).toEqual([MSG_CARTAO_REPETIDO]);
    expect(validarCartao({ tipoCartao: 564, nome: 'Visa' }, [{ tipoCartao: 563, nome: 'Visa' }])).toEqual([]);
  });
  it('VAL-CC-02 e Regra 19: tipo do grupo 562 e nome obrigatórios', () => {
    expect(validarCartao(cartaoVazio(), [])).toEqual([MSG_TIPO_CARTAO, MSG_NOME_CARTAO]);
    expect(validarCartao({ tipoCartao: 553, nome: 'X' }, [])).toEqual([MSG_TIPO_CARTAO]);
  });
});

describe('Referência (§3.2)', () => {
  it('VAL-CR-01: referência nova vem com hoje; data posterior a hoje é recusada', () => {
    expect(referenciaVazia(hoje).dataCadastro).toBe('2026-12-31');
    expect(validarDataCadastro('2027-01-01', hoje)).toBe("A data cadastro da referência deve ser MENOR ou IGUAL a data atual '31/12/2026'.");
    expect(validarDataCadastro('2026-12-31', hoje)).toBeNull();
  });
  it('VAL-CR-02: tipo e nome obrigatórios', () => {
    expect(validarReferencia({ ...referenciaVazia(hoje), nome: ' ' }, hoje)).toEqual([MSG_TIPO_REFERENCIA, MSG_NOME_REFERENCIA]);
  });
});

describe('Bem (§3.3)', () => {
  it('VAL-CB-01: valor negativo recusado, zero aceito', () => {
    const b = { ...bemVazio(), idTipoBem: 3, descricao: 'Casa', situacaoBem: 548 };
    expect(validarBem({ ...b, valor: -1 })).toEqual([MSG_VALOR_FORA_FAIXA]);
    expect(validarBem({ ...b, valor: 0 })).toEqual([]);
  });
  it('VAL-CB-02: tipo, descrição e situação obrigatórios', () => {
    expect(validarBem(bemVazio())).toEqual([MSG_TIPO_BEM, MSG_DESCRICAO_BEM, MSG_SITUACAO_BEM]);
  });
});

describe('Parente (§3.4)', () => {
  it('VAL-CP-01: nascimento hoje é recusado', () => {
    const p = { ...parenteVazio(), tipoParente: 558, grauParente: 573, nome: 'A', dataNascimento: '2026-12-31' };
    expect(validarParente(p, hoje)).toEqual(["A data nascimento '31/12/2026' informada deve ser INFERIOR a data atual (31/12/2026)."]);
    expect(validarParente({ ...p, dataNascimento: '2026-12-30' }, hoje)).toEqual([]);
  });
  it('VAL-CP-02: tipo, grau e nome obrigatórios', () => {
    expect(validarParente(parenteVazio(), hoje)).toEqual([MSG_TIPO_PARENTE, MSG_GRAU_PARENTE, MSG_NOME_PARENTE]);
  });
});

describe('Sócio (§3.5)', () => {
  const s = (nome: string, cpf = '') => ({ ...socioVazio(), nome, cpf });
  it('OP-CS-01: sócio novo com Ativo ligado e Assina desligado', () => {
    expect(socioVazio()).toMatchObject({ ativo: true, assina: false });
  });
  it('VAL-CS-01/02: nome e CPF repetidos, com as mensagens do legado', () => {
    expect(socioRepetido(s('ANA'), [s('ana')])).toBe(MSG_SOCIO_NOME_REPETIDO);
    expect(socioRepetido(s('Bia', '529.982.247-25'), [s('Ana', CPF_VALIDO)])).toBe(MSG_SOCIO_CPF_REPETIDO);
    expect(socioRepetido(s('ana', CPF_VALIDO), [s('Ana', CPF_VALIDO)])).toBe(MSG_SOCIO_NOME_CPF_REPETIDO);
    expect(socioRepetido(s('Bia'), [s('Ana', CPF_VALIDO)])).toBeNull();
  });
  it('VAL-CS-03: CPF inválido com o PAR-03 desligado é recusado; ligado, não (a tela pergunta)', () => {
    expect(validarSocio(s('A', '11111111112'), [], false, hoje)).toEqual([MSG_CPF_INVALIDO]);
    expect(validarSocio(s('A', '11111111112'), [], true, hoje)).toEqual([]);
  });
  it('VAL-CS-05 e 07: participação de 0 a 100 e nome obrigatório', () => {
    expect(validarSocio({ ...s('A'), participacao: 100.01 }, [], false, hoje)).toEqual([MSG_VALOR_FORA_FAIXA]);
    expect(validarSocio({ ...s('A'), participacao: 100 }, [], false, hoje)).toEqual([]);
    expect(validarSocio(s(''), [], false, hoje)).toEqual([MSG_NOME_SOCIO]);
  });
});

describe('OP-CL2-04: abas por tipo de pessoa', () => {
  it('Pessoal (parentes) só para física; Sócio só para jurídica', () => {
    expect(mostraParentes(2)).toBe(true);
    expect(mostraSocios(2)).toBe(false);
    expect(mostraParentes(3)).toBe(false);
    expect(mostraSocios(3)).toBe(true);
  });
});

describe('corpo enviado e lido', () => {
  it('as listas vão dentro do cliente, com o id das gravadas e só dígitos no CPF e nos telefones', () => {
    const c = clienteDoBackend({
      existe: true,
      cartoes: [{ idClienteCartao: 9, tipoCartao: 563, nome: 'Visa' }],
      referencias: [{ idClienteReferencia: 4, tipoReferencia: 553, nome: 'L', telefone: '65', dataCadastro: '2026-12-01T00:00:00' }],
      bens: [{ idClienteBem: 5, idTipoBem: 3, descricaoTipoBem: 'Imóvel', descricao: 'Casa', valor: 10, situacaoBem: 548 }],
      socios: [{ idClienteSocio: 6, nome: 'S', cpf: CPF_VALIDO, assina: true, ativo: false }],
    });
    expect(c.bens[0].tipoBem).toBe('Imóvel');
    expect(c.referencias[0].dataCadastro).toBe('2026-12-01');
    expect(c.parentes).toEqual([]);

    c.socios.push({ ...socioVazio(), nome: 'Novo', cpf: '529.982.247-25' });
    c.referencias[0].telefone = '(65) 3333';
    const dto = clienteParaBackend(c);
    expect(dto.cartoes).toEqual([{ idClienteCartao: 9, tipoCartao: 563, nome: 'Visa' }]);
    expect(dto.socios[1]).toMatchObject({ idClienteSocio: null, cpf: CPF_VALIDO, ativo: true, assina: false });
    expect(dto.referencias[0].telefone).toBe('653333');
    expect(dto.bens[0]).toMatchObject({ idClienteBem: 5, valor: 10, observacao: null });
  });
  it('valor do bem vazio vai como 0 (CL2-D3)', () => {
    const l = listasDoBackend({});
    l.bens.push({ ...bemVazio(), idTipoBem: 3, descricao: 'X', situacaoBem: 551 });
    expect(listasParaBackend(l).bens[0].valor).toBe(0);
  });
});
