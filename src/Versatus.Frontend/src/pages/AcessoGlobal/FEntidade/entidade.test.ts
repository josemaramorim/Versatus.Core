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

// Trava dos endereços até o RV-38: a tela não envia endereços (o servidor não mexe nos gravados)
// e o tipo usa os códigos do legado (GLOTIPOENUMERADO pai 9, Regra 19).
import { TIPOS_ENDERECO } from './enderecoTipo';
describe('FEntidade — endereços só para consulta', () => {
  it('não envia endereços, telefones, contatos nem CNAEs', () => {
    const corpo = new EntidadeCadastroConfig().mapFormToBackend({ ...defaultValues, razaoSocial: 'X' } as never);
    for (const lista of ['enderecos', 'telefones', 'contatos', 'cnaes']) expect(corpo).not.toHaveProperty(lista);
  });
  it('lê o tipo de endereço pelo código do legado', () => {
    const form = new EntidadeCadastroConfig().mapBackendToForm({
      idEntidade: 9, nome: 'X', tipoPessoa: 2,
      enderecos: [{ idEntidadeEndereco: 5, tipoEndereco: 10, logradouro: 'R', numero: 1, cep: '01001000',
        cidade: { nome: 'São Paulo', siglaEstado: 'SP' }, bairro: { nome: 'Sé' } }],
    } as never);
    expect(form.enderecos[0]).toMatchObject({ id: 5, tipo: 10, cidade: 'São Paulo', uf: 'SP', bairro: 'Sé' });
  });
  it('os tipos são os quatro do legado', () => {
    expect(TIPOS_ENDERECO.map(t => t.codigo)).toEqual([10, 11, 12, 327]);
  });
});
