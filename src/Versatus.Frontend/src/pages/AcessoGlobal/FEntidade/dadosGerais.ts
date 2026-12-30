// Dados gerais da física e da jurídica — docs/spec_entidade_dados_gerais.md v1.1 (RV-39a).
// Lógica sem React, testada em dadosGerais.test.ts. O servidor repete as regras ao gravar (DG-D6).
import { emailValido } from './telefonesContatos';

export interface IOpcao {
  codigo: number;
  descricao: string;
}

// DG-D2 / Regra 19: códigos e descrições do GLOTIPOENUMERADO (iguais aos enums do legado).
export const OPCOES_SEXO: IOpcao[] = [
  { codigo: 199, descricao: 'Masculino' },
  { codigo: 200, descricao: 'Feminino' },
];
export const OPCOES_ESTADO_CIVIL: IOpcao[] = [
  { codigo: 202, descricao: 'Solteiro(a)' },
  { codigo: 203, descricao: 'Casado(a)' },
  { codigo: 204, descricao: 'Desquitado(a)' },
  { codigo: 205, descricao: 'Divorciado(a)' },
  { codigo: 206, descricao: 'Viúvo(a)' },
];
export const OPCOES_REGIME: IOpcao[] = [
  { codigo: 192, descricao: 'Simples Nacional' },
  { codigo: 193, descricao: 'Lucro real' },
  { codigo: 194, descricao: 'Lucro presumido' },
  { codigo: 844, descricao: 'Simples Nacional(excesso sublimite receita bruta)' },
  { codigo: 2009, descricao: 'MEI - Simples Nacional' },
];
export const OPCOES_ENQUADRAMENTO: IOpcao[] = [
  { codigo: 90, descricao: 'EPP' },
  { codigo: 91, descricao: 'ME' },
  { codigo: 92, descricao: 'Normal' },
  { codigo: 1087, descricao: 'MEI' },
];
export const CONTRIBUINTE = { Contribuinte: 1147, Isento: 1148, NaoContribuinte: 1149 } as const;
export const OPCOES_CONTRIBUINTE: IOpcao[] = [
  { codigo: CONTRIBUINTE.Contribuinte, descricao: 'Contribuinte' },
  { codigo: CONTRIBUINTE.Isento, descricao: 'Isento' },
  { codigo: CONTRIBUINTE.NaoContribuinte, descricao: 'Não contribuinte' },
];

/** DG-D3: 0 ou vazio no banco = não informado. */
export const codigoOuNulo = (v: unknown): number | null => {
  const n = Number(v);
  return v === null || v === undefined || v === '' || !Number.isFinite(n) || n === 0 ? null : n;
};

/** Pessoa jurídica ou física com característica de jurídica: tem os dados da jurídica. */
export const temJuridica = (tipoPessoa: number, fisicaTipoJuridica: boolean) => tipoPessoa === 3 || !!fisicaTipoJuridica;

/** OP-DG-01 — SetIndicadorContribuinteICMSDefault. */
export const contribuintePadrao = (tipoPessoa: number, fisicaTipoJuridica: boolean) =>
  temJuridica(tipoPessoa, fisicaTipoJuridica) ? CONTRIBUINTE.Contribuinte : CONTRIBUINTE.NaoContribuinte;

/** DG-D3: contribuinte lido como 0 vira o padrão do tipo de pessoa. */
export const contribuinteLido = (v: unknown, tipoPessoa: number, fisicaTipoJuridica: boolean) =>
  codigoOuNulo(v) ?? contribuintePadrao(tipoPessoa, fisicaTipoJuridica);

/** Campos que a OP-DG-04 mexe. */
export interface ICamposJuridica {
  inscricaoEstadual: string;
  inscricaoMunicipal: string;
  inscricaoSuframa: string;
  contribuinteIcms: number | null;
  apelido: string; // razão social
  regimeTributario: number | null;
  enquadramento: number | null;
}

/**
 * OP-DG-04 — LimparEdicaoPessoa. Sem os dados da jurídica (física sem característica): limpa as inscrições, põe Não
 * contribuinte e descarta razão social, regime e enquadramento. Com eles: a razão social recebe o Nome.
 */
export const aoTrocarJuridica = (comJuridica: boolean, nome: string): Partial<ICamposJuridica> =>
  comJuridica
    ? { apelido: nome }
    : {
        inscricaoEstadual: '',
        inscricaoMunicipal: '',
        inscricaoSuframa: '',
        contribuinteIcms: CONTRIBUINTE.NaoContribuinte,
        apelido: '',
        regimeTributario: null,
        enquadramento: null,
      };

/**
 * OP-DG-01 + OP-DG-04 ao trocar o tipo de pessoa: a característica de jurídica é desmarcada; física fica sem os
 * dados da jurídica (Não contribuinte); jurídica fica Contribuinte.
 */
export const aoTrocarTipoPessoa = (tipoPessoa: number, nome: string) =>
  tipoPessoa === 3
    ? { fisicaTipoJuridica: false, contribuinteIcms: CONTRIBUINTE.Contribuinte as number }
    : { fisicaTipoJuridica: false, ...aoTrocarJuridica(false, nome) };

// ---- Tipo específico (RV-39b)

/** OP-TE-01: padrão do PAR-48 (física) ou PAR-49 (jurídica); número maior que zero, senão sem padrão. */
export const tipoEspecificoPadrao = (tipoPessoa: number, parFisica: string | null, parJuridica: string | null) => {
  const n = Number(tipoPessoa === 2 ? parFisica : parJuridica);
  return Number.isInteger(n) && n > 0 ? n : null;
};

/** OP-TE-02: tipo de física com "Auto marcar física/jurídica" marca a característica de jurídica. */
export const marcaCaracteristica = (tipo: { fisicaJuridica?: number; autoMarcarEntidadeFisicaJuridica?: boolean } | null, tipoPessoa: number) =>
  !!tipo && tipoPessoa === 2 && tipo.fisicaJuridica === 2 && !!tipo.autoMarcarEntidadeFisicaJuridica;

/** VAL-TE-02: a busca só mostra os tipos do tipo de pessoa da entidade. */
export const rotaTipoEspecifico = (tipoPessoa: number) => `/api/TipoEspecificoEntidade/lookup?fisicaJuridica=${tipoPessoa}`;

/** OP-DG-02: Isento → inscrição estadual "ISENTO". */
export const inscricaoAoTrocarContribuinte = (contribuinte: number | null, inscricaoAtual: string) =>
  contribuinte === CONTRIBUINTE.Isento ? 'ISENTO' : inscricaoAtual;

const paraIso = (d: Date) =>
  `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
const paraBr = (iso: string) => {
  const [a, m, d] = iso.slice(0, 10).split('-');
  return `${d}/${m}/${a}`;
};

/** VAL-DG-01..03 — datas da física (aaaa-mm-dd), com as mensagens do legado. */
export const validarDatas = (nascimento: string, emissaoRg: string, hoje: Date): string[] => {
  const erros: string[] = [];
  const h = paraIso(hoje);
  if (nascimento && nascimento >= h)
    erros.push(`A data nascimento '${paraBr(nascimento)}' informada deve ser INFERIOR a data atual (${paraBr(h)}).`);
  if (emissaoRg) {
    if (nascimento && emissaoRg < nascimento)
      erros.push(`A data emissão RG '${paraBr(emissaoRg)}' informada deve ser SUPERIOR a data de nascimento (${paraBr(nascimento)}).`);
    else if (emissaoRg >= h)
      erros.push(`A data emissão RG '${paraBr(emissaoRg)}' informada deve ser INFERIOR a data atual (${paraBr(h)}).`);
  }
  return erros;
};

/** VAL-DG-07 — Entidade.ValidarEmail (texto 8). */
export const msgEmailEntidade = (email: string) => `O endereço de e-mail informado '${email}' não está preenchido corretamente.`;
export const emailEntidadeValido = (email: string) => !email || emailValido(email);

/** Data do servidor (ISO com hora) para o campo date da tela. */
export const dataDoBackend = (v: unknown) => (typeof v === 'string' && v.length >= 10 ? v.slice(0, 10) : '');
