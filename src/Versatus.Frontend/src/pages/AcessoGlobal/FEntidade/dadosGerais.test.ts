// RV-39a — docs/spec_entidade_dados_gerais.md (OP-DG-01/02/04, VAL-DG-01..04/07, DG-D2/D3).
import { describe, it, expect } from 'vitest';
import {
  OPCOES_SEXO, OPCOES_ESTADO_CIVIL, OPCOES_REGIME, OPCOES_ENQUADRAMENTO, OPCOES_CONTRIBUINTE, CONTRIBUINTE,
  codigoOuNulo, contribuintePadrao, contribuinteLido, aoTrocarJuridica, aoTrocarTipoPessoa, inscricaoAoTrocarContribuinte,
  validarDatas, emailEntidadeValido, msgEmailEntidade, dataDoBackend, tipoEspecificoPadrao, marcaCaracteristica, rotaTipoEspecifico,
} from './dadosGerais';

const codigos = (l: { codigo: number }[]) => l.map((o) => o.codigo);
const hoje = new Date(2026, 11, 30);

describe('DG-D2 — códigos do legado (GLOTIPOENUMERADO)', () => {
  it('cada lista tem só os códigos do banco', () => {
    expect(codigos(OPCOES_SEXO)).toEqual([199, 200]);
    expect(codigos(OPCOES_ESTADO_CIVIL)).toEqual([202, 203, 204, 205, 206]);
    expect(codigos(OPCOES_REGIME)).toEqual([192, 193, 194, 844, 2009]);
    expect(codigos(OPCOES_ENQUADRAMENTO)).toEqual([90, 91, 92, 1087]);
    expect(codigos(OPCOES_CONTRIBUINTE)).toEqual([1147, 1148, 1149]);
  });
});

describe('DG-D3 — 0 é não informado', () => {
  it('0, vazio e nulo viram null', () => {
    expect(codigoOuNulo(0)).toBeNull();
    expect(codigoOuNulo('')).toBeNull();
    expect(codigoOuNulo(null)).toBeNull();
    expect(codigoOuNulo(199)).toBe(199);
  });
  it('contribuinte 0 vira o padrão do tipo de pessoa', () => {
    expect(contribuinteLido(0, 2, false)).toBe(CONTRIBUINTE.NaoContribuinte);
    expect(contribuinteLido(0, 3, false)).toBe(CONTRIBUINTE.Contribuinte);
    expect(contribuinteLido(1148, 2, false)).toBe(CONTRIBUINTE.Isento);
  });
});

describe('OP-DG-01 — contribuinte padrão', () => {
  it('física sem característica: Não contribuinte; senão Contribuinte', () => {
    expect(contribuintePadrao(2, false)).toBe(1149);
    expect(contribuintePadrao(2, true)).toBe(1147);
    expect(contribuintePadrao(3, false)).toBe(1147);
  });
});

describe('OP-DG-02 — Isento', () => {
  it('Isento põe ISENTO na inscrição; outro mantém', () => {
    expect(inscricaoAoTrocarContribuinte(1148, '123')).toBe('ISENTO');
    expect(inscricaoAoTrocarContribuinte(1147, '123')).toBe('123');
  });
});

describe('OP-DG-04 — LimparEdicaoPessoa', () => {
  it('sem jurídica limpa inscrições e dados da jurídica e põe Não contribuinte', () => {
    expect(aoTrocarJuridica(false, 'Fulano')).toEqual({
      inscricaoEstadual: '', inscricaoMunicipal: '', inscricaoSuframa: '', contribuinteIcms: 1149,
      apelido: '', regimeTributario: null, enquadramento: null,
    });
  });
  it('com jurídica copia o Nome para a razão social', () => {
    expect(aoTrocarJuridica(true, 'Fulano')).toEqual({ apelido: 'Fulano' });
  });
});

describe('OP-DG-01/04 — troca do tipo de pessoa', () => {
  it('para jurídica: Contribuinte e sem característica', () => {
    expect(aoTrocarTipoPessoa(3, 'X')).toEqual({ fisicaTipoJuridica: false, contribuinteIcms: 1147 });
  });
  it('para física: limpa os dados da jurídica e põe Não contribuinte', () => {
    expect(aoTrocarTipoPessoa(2, 'X')).toMatchObject({ fisicaTipoJuridica: false, contribuinteIcms: 1149, apelido: '', inscricaoEstadual: '' });
  });
});

describe('VAL-DG-01..03 — datas', () => {
  it('nascimento hoje ou depois é recusado', () => {
    expect(validarDatas('2026-12-30', '', hoje)).toEqual([
      "A data nascimento '30/12/2026' informada deve ser INFERIOR a data atual (30/12/2026).",
    ]);
    expect(validarDatas('2000-01-01', '', hoje)).toEqual([]);
  });
  it('emissão antes do nascimento é recusada; no mesmo dia passa', () => {
    expect(validarDatas('2000-01-02', '2000-01-01', hoje)).toEqual([
      "A data emissão RG '01/01/2000' informada deve ser SUPERIOR a data de nascimento (02/01/2000).",
    ]);
    expect(validarDatas('2000-01-02', '2000-01-02', hoje)).toEqual([]);
  });
  it('emissão hoje ou depois é recusada', () => {
    expect(validarDatas('', '2027-01-01', hoje)).toEqual([
      "A data emissão RG '01/01/2027' informada deve ser INFERIOR a data atual (30/12/2026).",
    ]);
  });
});

describe('VAL-DG-07 — e-mails', () => {
  it('vazio passa, vários com ";" passam, inválido falha com o texto 8', () => {
    expect(emailEntidadeValido('')).toBe(true);
    expect(emailEntidadeValido('a@b.com;c@d.com.br')).toBe(true);
    expect(emailEntidadeValido('a@b')).toBe(false);
    expect(msgEmailEntidade('a@b')).toBe("O endereço de e-mail informado 'a@b' não está preenchido corretamente.");
  });
});

describe('RV-39b — tipo específico', () => {
  it('OP-TE-01: padrão do PAR-48 (física) e PAR-49 (jurídica); sem valor ou 0 = sem padrão', () => {
    expect(tipoEspecificoPadrao(2, '5', '7')).toBe(5);
    expect(tipoEspecificoPadrao(3, '5', '7')).toBe(7);
    expect(tipoEspecificoPadrao(2, null, '7')).toBeNull();
    expect(tipoEspecificoPadrao(3, '5', '0')).toBeNull();
  });
  it('OP-TE-02: só tipo de física com Auto marcar, na física', () => {
    expect(marcaCaracteristica({ fisicaJuridica: 2, autoMarcarEntidadeFisicaJuridica: true }, 2)).toBe(true);
    expect(marcaCaracteristica({ fisicaJuridica: 2, autoMarcarEntidadeFisicaJuridica: false }, 2)).toBe(false);
    expect(marcaCaracteristica({ fisicaJuridica: 3, autoMarcarEntidadeFisicaJuridica: true }, 3)).toBe(false);
    expect(marcaCaracteristica(null, 2)).toBe(false);
  });
  it('VAL-TE-02: a busca filtra pelo tipo de pessoa', () => {
    expect(rotaTipoEspecifico(3)).toBe('/api/TipoEspecificoEntidade/lookup?fisicaJuridica=3');
  });
});

describe('datas do servidor', () => {
  it('corta a hora', () => {
    expect(dataDoBackend('2000-01-02T00:00:00')).toBe('2000-01-02');
    expect(dataDoBackend(null)).toBe('');
  });
});
