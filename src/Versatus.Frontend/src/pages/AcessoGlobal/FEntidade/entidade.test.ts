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
