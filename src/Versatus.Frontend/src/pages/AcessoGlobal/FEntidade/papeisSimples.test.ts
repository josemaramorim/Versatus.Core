// spec docs/spec_entidade_prospecto_outro_contador.md v1.0 — PC-D1, PC-D2, PC-D4, PC-D5, UI-PO-01, UI-CT-01.
import { describe, expect, it } from 'vitest';
import {
  AVISO_JURIDICA_SEM_NOME_CPF, contadorDoBackend, contadorParaBackend, mostraQuadroContador, mostraUsuarioPapel,
  papelCategoriaDoBackend, papelCategoriaParaBackend,
} from './papeisSimples';

const fontes = import.meta.glob(['./tabs/PapeisSimplesTabs.tsx', './index.tsx', './EntidadeCadastroConfig.tsx', './schema.ts'],
  { query: '?raw', import: 'default', eager: true }) as Record<string, string>;

describe('papéis Prospecto, Outro e Contador', () => {
  it('papel novo: ativo, sem categoria e sem quadro de usuário (OP-PO-01, UI-PO-01)', () => {
    const p = papelCategoriaDoBackend({ existe: false, idCategoria: 0 });
    expect(p.ativo).toBe(true);
    expect(p.idCategoria).toBeNull();
    expect(mostraUsuarioPapel(p)).toBe(false);
    expect(mostraUsuarioPapel({ ...p, existe: true })).toBe(true);
  });

  it('o bloco de Prospecto/Outro leva só categoria e ativo (PC-D2)', () => {
    expect(papelCategoriaParaBackend({ ...papelCategoriaDoBackend(null), idCategoria: 7, ativo: false, usuarioInclusao: '1 - X' }))
      .toEqual({ idCategoria: 7, ativo: false });
  });

  it('contador: na jurídica vão nome e CPF só com dígitos; na física, só CRC e ativo (PC-D2, PC-D4)', () => {
    const c = { ...contadorDoBackend(null), crc: ' 123 ', nomeContador: 'Ana', cpfContador: '529.982.247-25' };
    expect(contadorParaBackend(c, true)).toEqual({ crc: '123', ativo: true, nomeContador: 'Ana', cpfContador: '52998224725' });
    expect(contadorParaBackend(c, false)).toEqual({ crc: '123', ativo: true, nomeContador: null, cpfContador: null });
    expect(contadorParaBackend({ ...c, crc: '  ' }, true).crc).toBeNull();
  });

  it('o quadro Nome/CPF do contador só aparece para jurídica (OP-CT-02)', () => {
    expect(mostraQuadroContador(3)).toBe(true);
    expect(mostraQuadroContador(2)).toBe(false);
  });

  it('as abas usam o Lookup de categoria, não são mais "em migração" e o aviso da jurídica vem da gravação (PC-D1, PC-D5)', () => {
    const abas = fontes['./tabs/PapeisSimplesTabs.tsx'];
    expect(abas).toContain('tipo="categoria"');
    expect(abas).toContain('deveLimparCpfCnpj');
    expect(fontes['./index.tsx']).toMatch(/const PAPEIS_MIGRADOS = \[[^\]]*'prospecto', 'outro', 'contador'/);
    expect(fontes['./EntidadeCadastroConfig.tsx']).toContain('dados?.avisoContador');
    expect(fontes['./schema.ts']).not.toContain('Nome do contador é obrigatório');
    expect(AVISO_JURIDICA_SEM_NOME_CPF).toContain("aconselhável informar o nome e o CPF do contador");
  });
});
