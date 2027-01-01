// spec docs/spec_entidade_representante.md v1.0 — RP-D1, RP-D2, RP-D4, UI-RP-01.
import { describe, expect, it } from 'vitest';
import {
  mostraUsuarioRepresentante, representanteDoBackend, representanteParaBackend, representanteVazio,
} from './representante';

const fontes = import.meta.glob(['./tabs/PapelRepresentanteTab.tsx', './index.tsx', '../../../components/common/Lookup/catalogo.ts'],
  { query: '?raw', import: 'default', eager: true }) as Record<string, string>;

describe('papel Representante', () => {
  it('representante novo: ativo, sem categoria e sem quadro de usuário (OP-RP-01, UI-RP-01)', () => {
    const r = representanteDoBackend({ existe: false });
    expect(r.ativo).toBe(true);
    expect(r.idCategoria).toBeNull();
    expect(mostraUsuarioRepresentante(r)).toBe(false);
  });

  it('representante gravado mostra o quadro de usuário (UI-RP-01)', () => {
    expect(mostraUsuarioRepresentante({ ...representanteVazio(), existe: true })).toBe(true);
  });

  it('categoria 0 vira null e o bloco leva só categoria e ativo (RP-D2)', () => {
    expect(representanteParaBackend({ ...representanteVazio(), idCategoria: 0, ativo: false }))
      .toEqual({ idCategoria: null, ativo: false });
    expect(representanteParaBackend({ ...representanteVazio(), idCategoria: 12, usuarioInclusao: '1 - X' }))
      .toEqual({ idCategoria: 12, ativo: true });
  });

  it('a aba usa o Lookup de categoria e não é mais "em migração" (RP-D1, Regra 20)', () => {
    const aba = fontes['./tabs/PapelRepresentanteTab.tsx'];
    expect(aba).toContain('tipo="categoria"');
    expect(aba).not.toContain('em migração');
    expect(fontes['./index.tsx']).toContain("const PAPEIS_MIGRADOS = ['cliente', 'representante']");
    expect(fontes['./index.tsx']).not.toContain('represClientes');
  });

  it('o catálogo tem o tipo representante com busca própria (RP-D4)', () => {
    expect(fontes['../../../components/common/Lookup/catalogo.ts']).toContain("buscaLookup('/api/Representante')");
  });
});
