// Papel Cliente, parte 1 — docs/spec_entidade_cliente_parte1.md v1.0.
import { describe, it, expect } from 'vitest';
import {
  campoBloqueado,
  clienteDoBackend,
  clienteParaBackend,
  mostraComplemento,
  mostraProjeto,
  rotasAoTrocar,
} from './cliente';
import { EntidadeCadastroConfig } from './EntidadeCadastroConfig';

const base = (extra: Record<string, unknown> = {}) => clienteDoBackend({ existe: true, ...extra });

describe('CL-06 rotas padrão', () => {
  const vazias = { idRotaVenda: null, idRotaEntrega: null, idRotaCobranca: null };

  it('rota de venda preenche a de entrega e a de cobrança vazias', () => {
    expect(rotasAoTrocar('idRotaVenda', 10, vazias)).toEqual({ idRotaVenda: 10, idRotaEntrega: 10, idRotaCobranca: 10 });
  });

  it('rota de cobrança preenche a de venda e a de entrega vazias', () => {
    expect(rotasAoTrocar('idRotaCobranca', 11, vazias)).toEqual({ idRotaVenda: 11, idRotaEntrega: 11, idRotaCobranca: 11 });
  });

  it('rota já preenchida não muda', () => {
    expect(rotasAoTrocar('idRotaVenda', 10, { idRotaVenda: 5, idRotaEntrega: 6, idRotaCobranca: 7 })).toEqual({
      idRotaVenda: 10, idRotaEntrega: 6, idRotaCobranca: 7,
    });
  });

  it('limpar a rota não mexe nas outras', () => {
    expect(rotasAoTrocar('idRotaVenda', null, { idRotaVenda: 5, idRotaEntrega: 5, idRotaCobranca: 5 })).toEqual({
      idRotaVenda: null, idRotaEntrega: 5, idRotaCobranca: 5,
    });
  });
});

describe('CL-03 PAR-04 BloquearUsuarioTrocarConceito', () => {
  it('ligado: o conceito fica travado', () => {
    expect(campoBloqueado('idClienteConceito', base({ conceitoTravado: true }), false)).toBe(true);
  });

  it('desligado: o conceito fica livre', () => {
    expect(campoBloqueado('idClienteConceito', base({ conceitoTravado: false }), false)).toBe(false);
  });
});

describe('CL-D3 cliente sem a linha da filial logada', () => {
  const semFilial = base({ filialEditavel: false, avisoFilial: 'Cliente não disponível nesta filial.' });

  it('campos da filial ficam só leitura', () => {
    for (const c of ['idAreaVenda', 'idRotaVenda', 'idRotaEntrega', 'idProjetos', 'idPortador', 'idRotaCobranca'] as const)
      expect(campoBloqueado(c, semFilial, false)).toBe(true);
  });

  it('campos do cliente e da empresa continuam editáveis', () => {
    for (const c of ['idCategoria', 'idCondicaoPagamento', 'idMeioPublicidade', 'profissao'] as const)
      expect(campoBloqueado(c, semFilial, false)).toBe(false);
  });

  it('com a linha da filial, os campos da filial ficam editáveis', () => {
    expect(campoBloqueado('idRotaVenda', base(), false)).toBe(false);
  });
});

describe('CL-D8 comissionado e modo consulta', () => {
  it('comissionado é sempre só leitura', () => {
    expect(campoBloqueado('idComissionado', base(), false)).toBe(true);
  });

  it('consulta trava tudo', () => {
    expect(campoBloqueado('profissao', base(), true)).toBe(true);
  });
});

describe('CL-08 PAR-58 UsaProjeto e CL-09 Complemento', () => {
  it('UsaProjeto ligado mostra o projeto', () => expect(mostraProjeto(base({ usaProjeto: true }))).toBe(true));
  it('UsaProjeto desligado esconde o projeto', () => expect(mostraProjeto(base({ usaProjeto: false }))).toBe(false));
  it('Complemento só para cliente gravado', () => {
    expect(mostraComplemento(base())).toBe(true);
    expect(mostraComplemento(clienteDoBackend({ existe: false }))).toBe(false);
  });
});

describe('envio ao servidor', () => {
  it('converte datas, hora e vazios e não manda o comissionado', () => {
    const c = clienteDoBackend({
      existe: true, idComissionado: 9, horaCobranca: '1900-01-01T08:30:00', dataAdmissao: '2020-05-04T00:00:00',
      codigoAlternativo: '', idImovel: 545, valorAluguel: 100,
    });
    expect(c.horaCobranca).toBe('08:30');
    expect(c.dataAdmissao).toBe('2020-05-04');
    const dto = clienteParaBackend(c);
    expect(dto.horaCobranca).toBe('1900-01-01T08:30:00');
    expect(dto.dataAdmissao).toBe('2020-05-04');
    expect(dto.codigoAlternativo).toBeNull();
    expect(dto.idImovel).toBe(545);
    expect('idComissionado' in dto).toBe(false);
  });

  it('padrões do cliente novo: ativo e item financeiro padrão ligados', () => {
    const c = clienteDoBackend({});
    expect(c.ativo).toBe(true);
    expect(c.itemFinanceiroPadrao).toBe(true);
    expect(c.filialEditavel).toBe(true);
  });

  it('a entidade manda o cliente só com o papel marcado e a aba aberta', () => {
    const cfg = new EntidadeCadastroConfig();
    const cliente = clienteDoBackend({ existe: true, profissao: 'X' });
    const com = cfg.mapFormToBackend({ isCliente: true, cliente } as any);
    expect(com.cliente.profissao).toBe('X');
    expect(cfg.mapFormToBackend({ isCliente: true } as any).cliente).toBeNull();
    expect(cfg.mapFormToBackend({ isCliente: false, cliente } as any).cliente).toBeNull();
  });
});
