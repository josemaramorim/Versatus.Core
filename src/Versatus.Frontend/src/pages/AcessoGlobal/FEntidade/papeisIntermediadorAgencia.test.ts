// spec docs/spec_entidade_intermediador_agencia.md v1.0 — IA-D1, IA-D2, IA-D4, IA-D7, VAL-IC.
import { describe, expect, it } from 'vitest';
import {
  agenciaDoBackend, agenciaParaBackend, intermediadorDoBackend, intermediadorParaBackend,
  MSG_IDENTIFICACAO_MINIMO, MSG_IDENTIFICACAO_OBRIGATORIA, validarIdentificacao,
} from './papeisSimples';
import { CATALOGO_LOOKUP } from '../../../components/common/Lookup/catalogo';

const fontes = import.meta.glob(['./tabs/PapeisSimplesTabs.tsx', './index.tsx', './EntidadeCadastroConfig.tsx', './types.ts'],
  { query: '?raw', import: 'default', eager: true }) as Record<string, string>;

describe('papéis Intermediador comercial e Agência', () => {
  it('intermediador novo: ativo, fora da filial e sem identificação', () => {
    const p = intermediadorDoBackend({ existe: false, idCategoria: 0 });
    expect(p).toMatchObject({ ativo: true, idCategoria: null, ativoFilial: false, identificacaoIntermediador: '' });
  });

  it('identificação: obrigatória e com 2 caracteres só com "Ativo na filial" (VAL-IC, textos do legado)', () => {
    expect(validarIdentificacao(false, '')).toBeNull();
    expect(validarIdentificacao(true, '  ')).toBe(MSG_IDENTIFICACAO_OBRIGATORIA);
    expect(validarIdentificacao(true, 'A')).toBe(MSG_IDENTIFICACAO_MINIMO);
    expect(validarIdentificacao(true, 'AB')).toBeNull();
  });

  it('o bloco do intermediador limpa a identificação fora da filial (IA-D2)', () => {
    const p = { ...intermediadorDoBackend(null), idCategoria: 4, ativoFilial: false, identificacaoIntermediador: 'XYZ' };
    expect(intermediadorParaBackend(p)).toEqual({ idCategoria: 4, ativo: true, ativoFilial: false, identificacaoIntermediador: null });
    expect(intermediadorParaBackend({ ...p, ativoFilial: true, identificacaoIntermediador: ' XYZ ' }).identificacaoIntermediador).toBe('XYZ');
  });

  it('o bloco da agência leva banco, número, dígito, nome e ativo, sem a auditoria (IA-D2)', () => {
    const a = { ...agenciaDoBackend({ idBanco: 341, descricaoBanco: 'Itaú', numero: ' 0123 ', digito: '', descricao: 'Centro' }), usuarioInclusao: '1 - X' };
    expect(agenciaParaBackend(a)).toEqual({ idBanco: 341, numero: '0123', digito: null, descricao: 'Centro', ativo: true });
    expect(agenciaDoBackend({ idBanco: 0 }).idBanco).toBeNull();
  });

  it('as abas substituem o aviso "em migração" e os campos antigos saíram (IA-D1)', () => {
    const index = fontes['./index.tsx'];
    expect(index).toMatch(/PAPEIS_MIGRADOS = \[[^\]]*'intermediador', 'agencia'\]/);
    expect(index).toContain('<PapelIntermediadorTab');
    expect(index).toContain('<PapelAgenciaTab');
    expect(fontes['./types.ts']).not.toMatch(/agenciaBanco|iiIdentificacaoIntermediador|idCategoriaIntermediador/);
    expect(fontes['./tabs/PapeisSimplesTabs.tsx']).toContain('tipo="banco"');
  });

  it('a gravação manda os dois blocos e mostra o aviso do dígito (IA-D2, IA-D4)', () => {
    const cfg = fontes['./EntidadeCadastroConfig.tsx'];
    expect(cfg).toContain('intermediador: form.isIntermediador && form.intermediador ? intermediadorParaBackend(');
    expect(cfg).toContain('agencia: form.isAgencia && form.agencia ? agenciaParaBackend(');
    expect(cfg).toContain('dados?.avisoAgencia');
  });

  it('a busca de agência tem o botão Info (abre a Entidade) e o banco segue sem (IA-D7, PX-12)', () => {
    const agencia = CATALOGO_LOOKUP.agencia as { cadastro?: { rota: string }; pendencia?: string };
    expect(agencia.cadastro?.rota).toBe('/acesso-global/entidade');
    expect(agencia.pendencia).toBeUndefined();
    expect((CATALOGO_LOOKUP.banco as { pendencia?: string }).pendencia).toBe('PX-12');
  });
});
