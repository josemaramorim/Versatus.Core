import { describe, it, expect } from 'vitest';
import { EntidadeCadastroConfig } from './EntidadeCadastroConfig';
import { defaultValues } from './types';

// spec_fentidade_lookup: as marcas de papel precisam chegar ao servidor com os nomes do
// SalvarEntidadeDto (IsAgencia, IsFinanceira, IsIntermediador); com outro nome o servidor
// as ignorava e desmarcava o papel ao gravar.
describe('FEntidade — envio das marcas de papel', () => {
  it('envia agência, instituição financeira e intermediador com os nomes do DTO', () => {
    const cfg = new EntidadeCadastroConfig();
    const corpo = cfg.mapFormToBackend({
      ...defaultValues, razaoSocial: 'X', isAgencia: true, isFinanceira: true, isIntermediador: true,
    } as never);
    expect(corpo.isAgencia).toBe(true);
    expect(corpo.isFinanceira).toBe(true);
    expect(corpo.isIntermediador).toBe(true);
    expect(corpo).not.toHaveProperty('isAgenciaBancaria');
    expect(corpo).not.toHaveProperty('isInstituicaoFinanceira');
    expect(corpo).not.toHaveProperty('isIntermediadorComercial');
  });
});

// spec_fentidade_lookup EL-02: as abas de papel com opções de FK fixas no código saíram da tela.
const fontes = import.meta.glob('./**/*.tsx', { query: '?raw', import: 'default', eager: true }) as Record<string, string>;
describe('FEntidade — sem opções de FK inventadas', () => {
  it('não restam as abas de papel antigas', () => {
    const antigas = ['ClienteTab', 'CommonRolesTab', 'FilialTab', 'FornecedorTab', 'FuncionarioTab', 'ObraTab', 'TransportadoraTab'];
    for (const nome of antigas) expect(Object.keys(fontes).some(k => k.endsWith(`/${nome}.tsx`))).toBe(false);
  });
  it('a aba nova do Cliente usa o Lookup e as listas do banco (spec_entidade_cliente_parte1)', () => {
    const aba = fontes['./tabs/PapelClienteTab.tsx'];
    expect(aba).toContain('<Lookup');
    expect(aba).toContain('useEnumOptions');
    expect(aba).not.toMatch(/<MenuItem\s+value=\{?\d/);
  });
  it('as grades do Cliente usam o Lookup no tipo de bem e as listas do banco nos enumerados (spec_entidade_cliente_parte2)', () => {
    const grades = fontes['./tabs/ClienteListasGrades.tsx'];
    expect(grades).toContain('<Lookup tipo="tipoBem"');
    expect(grades).toContain('useEnumOptions(GRUPO_TIPO_CARTAO)');
    expect(grades).toContain('useEnumOptions(GRUPO_GRAU_PARENTE)');
    expect(grades).not.toMatch(/<MenuItem\s+value=\{?\d/);
    expect(fontes['./tabs/PapelClienteTab.tsx']).not.toContain('Referências e SPC'); // CL2-D1: o SPC é rotina à parte
  });
  it('a aba Filial do Cliente usa o Lookup de filial e deixou de ser "em migração" (spec_entidade_cliente_parte3)', () => {
    expect(fontes['./tabs/ClienteListasGrades.tsx']).toContain('<Lookup tipo="filial"');
    expect(fontes['./tabs/PapelClienteTab.tsx']).toContain('<FiliaisGrade');
    expect(fontes['./tabs/PapelClienteTab.tsx']).not.toContain('em migração');
  });
  it('a aba Cliente carrega os dados com setValue (resetField ignora o campo ainda não registrado e a aba não saía do carregando)', () => {
    expect(fontes['./tabs/PapelClienteTab.tsx']).not.toMatch(/resetField\(\s*'cliente'/);
    expect(fontes['./tabs/PapelClienteTab.tsx']).toContain("setValue('cliente', dados");
  });
  it('a caixa dos Papéis corporativos não fixa a cor de fundo', () => {
    expect(fontes['./index.tsx']).not.toContain("bgcolor: 'background.default'");
  });
});

// Endereços, telefones e contatos vão junto com a Entidade; CNAEs ainda não (RV-38c).
// O tipo usa os códigos do legado (GLOTIPOENUMERADO pai 9, Regra 19).
import { TIPOS_ENDERECO } from './enderecoTipo';
describe('FEntidade — endereços', () => {
  it('envia todas as listas; CNAEs só da jurídica e empresas só na alteração (spec_entidade_cnaes_empresas)', () => {
    const cfg = new EntidadeCadastroConfig();
    const fisicaNova = cfg.mapFormToBackend({ ...defaultValues, razaoSocial: 'X', tipoPessoa: 2 } as never);
    for (const lista of ['enderecos', 'telefones', 'contatos']) expect(fisicaNova).toHaveProperty(lista, []);
    expect(fisicaNova).toHaveProperty('cnaes', null);
    expect(fisicaNova).toHaveProperty('empresas', null);
    const juridicaGravada = cfg.mapFormToBackend({
      ...defaultValues, razaoSocial: 'X', tipoPessoa: 3, idEntidade: 9,
      cnaes: [{ id: 4, idCnae: 7, cnae: 'C', principal: true }],
      empresas: [{ idEmpresa: 1, empresa: 'Matriz', ativo: true, gravada: true }],
    } as never);
    expect(juridicaGravada).toHaveProperty('cnaes', [{ idEntidadeJuridicaCnae: 4, idCnae: 7, cnaePrincipal: true }]);
    expect(juridicaGravada).toHaveProperty('empresas', [{ idEmpresa: 1, ativo: true }]);
  });
  it('lê os CNAEs da jurídica e as empresas do GET completo', () => {
    const form = new EntidadeCadastroConfig().mapBackendToForm({
      idEntidade: 9, nome: 'X', tipoPessoa: 3,
      pessoaJuridica: { cnaes: [{ idEntidadeJuridicaCnae: 4, idCnae: 7, cnaePrincipal: true, cnae: { classificacao: '01', descricao: 'A' } }] },
      empresas: [{ idEmpresa: 1, ativo: true, empresa: { nome: 'Matriz' } }],
    } as never);
    expect(form.cnaes).toEqual([{ id: 4, idCnae: 7, cnae: '01 - A', principal: true }]);
    expect(form.empresas).toEqual([{ idEmpresa: 1, empresa: 'Matriz', ativo: true, gravada: true }]);
  });
  it('lê o endereço do GET completo (cidade com país, bairro e tipo de logradouro)', () => {
    const form = new EntidadeCadastroConfig().mapBackendToForm({
      idEntidade: 9, nome: 'X', tipoPessoa: 2,
      enderecos: [{ idEntidadeEndereco: 5, tipoEndereco: 10, ativo: true, padrao: false, logradouro: 'Sé', numero: 1, cep: '01001000',
        idCidade: 1, cidade: { descricao: 'São Paulo', uf: 'SP', pais: { descricao: 'Brasil' } }, idBairro: 3, bairro: { descricao: 'Centro' },
        idTipoLogradouro: 2, tipoLogradouro: { descricao: 'Praça' } }],
    } as never);
    expect(form.enderecos[0]).toMatchObject({ id: 5, tipo: 10, cidade: 'São Paulo', uf: 'SP', pais: 'Brasil', bairro: 'Centro',
      tipoLogradouro: 'Praça', numero: '1', idCidade: 1, idBairro: 3, idTipoLogradouro: 2 });
  });
  it('o aviso do bairro aparece depois de gravar', () => {
    expect(new EntidadeCadastroConfig().getAvisoAposGravar({ avisoBairro: 'B' })).toBe('B');
  });
  it('os tipos são os quatro do legado', () => {
    expect(TIPOS_ENDERECO.map(t => t.codigo)).toEqual([10, 11, 12, 327]);
  });
});

// RV-39a — spec_entidade_dados_gerais.md (DG-D2/D3, OP-DG-03, VAL-DG-06).
describe('FEntidade — Dados gerais', () => {
  it('lê os códigos do legado, 0 como não informado e o contribuinte 0 como o padrão', () => {
    const form = new EntidadeCadastroConfig().mapBackendToForm({
      idEntidade: 9, nome: 'Fulano', tipoPessoa: 2, contribuinteICMS: 0, idNaturezaJuridica: null, anexarBoletoEmailNfe: true,
      pessoaFisica: { sexo: 199, estadoCivil: 0, dataNascimento: '2000-01-02T00:00:00', orgaoEmissorRg: 'SSP', idGrauInstrucao: 3, idCidadeNascimento: 0 },
    } as never);
    expect(form).toMatchObject({
      razaoSocial: 'Fulano', sexo: 199, estadoCivil: null, dataNascimento: '2000-01-02', rgEmissor: 'SSP',
      idGrauInstrucao: 3, idCidadeNascimento: null, contribuinteIcms: 1149, anexarBoleto: true, fisicaTipoJuridica: false,
    });
  });
  it('lê a razão social da jurídica sem trocar com o Nome', () => {
    const form = new EntidadeCadastroConfig().mapBackendToForm({
      idEntidade: 9, nome: 'Fantasia', tipoPessoa: 3, contribuinteICMS: 1148,
      pessoaJuridica: { razaoSocial: 'Razão LTDA', regimeTributario: 192, enquadramento: 0 },
    } as never);
    expect(form).toMatchObject({ razaoSocial: 'Fantasia', apelido: 'Razão LTDA', regimeTributario: 192, enquadramento: null, contribuinteIcms: 1148 });
  });
  it('envia o Nome e a razão social nos campos certos e os dados da física só para física', () => {
    const cfg = new EntidadeCadastroConfig();
    const pj = cfg.mapFormToBackend({ ...defaultValues, tipoPessoa: 3, razaoSocial: 'Fantasia', apelido: 'Razão LTDA', sexo: 199, regimeTributario: 193 } as never);
    expect(pj).toMatchObject({ nome: 'Fantasia', razaoSocial: 'Razão LTDA', sexo: null, regimeTributario: 193 });
    const pf = cfg.mapFormToBackend({ ...defaultValues, tipoPessoa: 2, razaoSocial: 'Fulano', apelido: 'X', sexo: 200, regimeTributario: 193 } as never);
    expect(pf).toMatchObject({ nome: 'Fulano', razaoSocial: null, sexo: 200, regimeTributario: null, fisicaTipoJuridica: false });
  });
  it('o aviso da inscrição estadual aparece depois de gravar', () => {
    expect(new EntidadeCadastroConfig().getAvisoAposGravar({ mensagemValidacaoIE: 'IE' })).toBe('IE');
  });
});
