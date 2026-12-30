import { describe, it, expect } from 'vitest';
import { CadastroDinamicoConfig, paraBackend, validarRegistro, valoresIniciais } from '../../../components/crud/CadastroDinamico';
import { CATALOGO_LOOKUP } from '../../../components/common/Lookup/catalogo';
import { DESCRICAO_CLIENTE_CONCEITO } from './descricao';
import { DESCRICAO_TIPO_BEM } from '../FTipoBem/descricao';
import { DESCRICAO_MEIO_PUBLICIDADE } from '../FMeioPublicidade/descricao';
import { DESCRICAO_AREA_VENDA } from '../FAreaVenda/descricao';
import { DESCRICAO_ROTA } from '../FRota/descricao';
import { DESCRICAO_PORTADOR } from '../FPortador/descricao';

// Cadastros do papel Cliente no cadastro em grade — docs/spec_cadastros_cliente_grade.md v1.0.

const TODOS = [
  [DESCRICAO_CLIENTE_CONCEITO, 'descricao', 30],
  [DESCRICAO_TIPO_BEM, 'descricao', 30],
  [DESCRICAO_MEIO_PUBLICIDADE, 'descricao', 50],
  [DESCRICAO_AREA_VENDA, 'descricao', 100],
  [DESCRICAO_ROTA, 'descricao', 50],
  [DESCRICAO_PORTADOR, 'nome', 50],
] as const;

describe('cadastros do papel Cliente', () => {
  it.each(TODOS)('%#: descrição obrigatória e tamanho do banco', (d, campo, tamanho) => {
    expect(validarRegistro(d, valoresIniciais(d), 'insert')).toEqual(['O campo Descrição é obrigatório']);
    expect(validarRegistro(d, { ...valoresIniciais(d), [campo]: 'a'.repeat(tamanho + 1) }, 'insert')).toEqual([
      `O campo Descrição deve ter no máximo ${tamanho} caracteres.`,
    ]);
    expect(valoresIniciais(d).ativo).toBe(true);
  });

  it('Portador grava a coluna NOME com o título Descrição (CG-D3)', () => {
    expect(paraBackend(DESCRICAO_PORTADOR, { ...valoresIniciais(DESCRICAO_PORTADOR), nome: 'Banco X' })).toEqual({ nome: 'Banco X', ativo: true });
    expect(new CadastroDinamicoConfig(DESCRICAO_PORTADOR).getColunas().map((c) => c.header)).toEqual(['Id', 'Descrição', 'Ativo']);
  });

  it('Área de venda: comissionado opcional pelo Lookup, sem botão Info (CG-D2, PX-32)', () => {
    const c = DESCRICAO_AREA_VENDA.campos[0];
    expect(c).toMatchObject({ campo: 'idComissionado', tipo: 'fk', lookup: 'comissionado', colunaLista: 'nomeComissionado' });
    expect(c.obrigatorio).toBeFalsy();
    expect(CATALOGO_LOOKUP.comissionado).toMatchObject({ pendencia: 'PX-32' });
    expect('cadastro' in CATALOGO_LOOKUP.comissionado).toBe(false);
    expect(paraBackend(DESCRICAO_AREA_VENDA, { ...valoresIniciais(DESCRICAO_AREA_VENDA), descricao: 'Norte' })).toEqual({
      descricao: 'Norte', idComissionado: null, ativo: true,
    });
  });

  it('Conceito: tipos de forma de pagamento pela E9, lista do banco (Regra 19, pai 121)', () => {
    expect(DESCRICAO_CLIENTE_CONCEITO.campos).toEqual([
      expect.objectContaining({ campo: 'tiposFormaPagamento', tipo: 'listaEnumerado', opcoesDoBanco: 121 }),
    ]);
  });

  it('catálogo: os seis com cadastro (botão Info) e as rotas do menu', () => {
    expect(CATALOGO_LOOKUP.clienteConceito.cadastro.rota).toBe('/acesso-global/clienteconceito');
    expect(CATALOGO_LOOKUP.tipoBem.cadastro.rota).toBe('/acesso-global/itipobem');
    expect(CATALOGO_LOOKUP.meioPublicidade.cadastro.rota).toBe('/acesso-global/imeiopublicidade');
    expect(CATALOGO_LOOKUP.areaVenda.cadastro.rota).toBe('/acesso-global/iareavenda');
    expect(CATALOGO_LOOKUP.rota.cadastro.rota).toBe('/acesso-global/irota');
    expect(CATALOGO_LOOKUP.portador.cadastro.rota).toBe('/acesso-global/iportador'); // PX-17
  });
});
