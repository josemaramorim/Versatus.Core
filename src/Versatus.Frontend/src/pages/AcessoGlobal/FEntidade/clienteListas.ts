// Papel Cliente, parte 2 — as cinco listas — docs/spec_entidade_cliente_parte2.md v1.0.
// Lógica sem React, testada em clienteListas.test.ts. O servidor repete as regras ao gravar (CL2-D5).
import { isValidCPF } from './schema';
import { digitos, validarNascimento } from './telefonesContatos';

/** Grupos do GLOTIPOENUMERADO (Regra 19): a lista vem do banco; o servidor confere o código. */
export const GRUPO_TIPO_CARTAO = 562;
export const GRUPO_TIPO_REFERENCIA = 552;
export const GRUPO_SITUACAO_BEM = 547;
export const GRUPO_TIPO_PARENTE = 557;
export const GRUPO_GRAU_PARENTE = 572;

/** Códigos de cada grupo, iguais no legado e no banco (spec §1): o diálogo recusa o que não for deles. */
export const CODIGOS = {
  tipoCartao: [563, 564],
  tipoReferencia: [553, 554, 555, 556],
  situacaoBem: [548, 549, 550, 551],
  tipoParente: [558, 559, 560, 561],
  grauParente: [573, 574, 575, 576, 577],
} as const;

export interface ICartao { id?: number; tipoCartao: number | null; nome: string }
export interface IReferencia {
  id?: number; tipoReferencia: number | null; nome: string; telefone: string; dataCadastro: string; observacao: string;
}
export interface IBem {
  id?: number; idTipoBem: number | null; tipoBem: string; descricao: string; valor: number | null;
  situacaoBem: number | null; observacao: string;
}
export interface IParente {
  id?: number; tipoParente: number | null; grauParente: number | null; nome: string; dataNascimento: string;
  telefone: string; renda: number | null; observacao: string;
}
export interface ISocio {
  id?: number; nome: string; cpf: string; rg: string; dataNascimento: string; assina: boolean;
  participacao: number | null; ativo: boolean;
}

/** Parte 3 — uma linha da aba Filial (GLOCLIENTEFILIAL), spec_entidade_cliente_parte3. */
export interface IFilialCliente {
  idFilial: number | null; nomeFilial: string; ativo: boolean;
  /** Já gravada: a filial fica travada (VAL-CF-02). */
  gravada: boolean;
  /** É a filial logada (CL3-D1). */
  logada: boolean;
}

export interface IClienteListas {
  cartoes: ICartao[];
  referencias: IReferencia[];
  bens: IBem[];
  parentes: IParente[];
  socios: ISocio[];
  filiais: IFilialCliente[];
}

// ── Mensagens (spec §3) ──
export const MSG_CARTAO_REPETIDO = 'Este tipo de cartão com o nome já foram informados.';
export const MSG_VALOR_FORA_FAIXA = 'Valor inválido.\r\nValor fora da faixa permitida.';
export const MSG_SOCIO_NOME_REPETIDO = 'Este nome já foi informado.';
export const MSG_SOCIO_CPF_REPETIDO = 'Este CPF já foi informado';
export const MSG_SOCIO_NOME_CPF_REPETIDO = 'Este nome com o CPF já foram informados.';
export const MSG_CPF_INVALIDO = 'CNPJ ou CPF inválido.';
// CL2-D3: obrigatórios que no legado davam erro de banco
// Parte 3 — aba Filial (as mesmas do servidor, ClienteListasRegras)
export const MSG_FILIAL_REPETIDA = 'Esta filial já foi informada.';
export const MSG_FILIAL_ALTERADA = 'Não é permitido alterar a filial após ter sido salva.';
export const MSG_FILIAL_OBRIGATORIA = 'Deve ser informada a filial.';
export const MSG_FILIAL_LOGADA = 'A filial logada não pode ser retirada do cliente; entre em outra filial para retirá-la.';
export const msgFilialSemAcesso = (idUsuario: number, idFilial: number) =>
  `O usuário ${idUsuario} não tem acesso à filial ${idFilial}; a filial não pode ser retirada do cliente.`;

export const MSG_TIPO_CARTAO = 'Deve ser informado o tipo do cartão.';
export const MSG_NOME_CARTAO = 'Deve ser informado o nome do cartão.';
export const MSG_TIPO_REFERENCIA = 'Deve ser informado o tipo da referência.';
export const MSG_NOME_REFERENCIA = 'Deve ser informado o nome da referência.';
export const MSG_TIPO_BEM = 'Deve ser informado o tipo do bem.';
export const MSG_DESCRICAO_BEM = 'Deve ser informada a descrição do bem.';
export const MSG_SITUACAO_BEM = 'Deve ser informada a situação do bem.';
export const MSG_TIPO_PARENTE = 'Deve ser informado o tipo do parente.';
export const MSG_GRAU_PARENTE = 'Deve ser informado o grau do parente.';
export const MSG_NOME_PARENTE = 'Deve ser informado o nome do parente.';
export const MSG_NOME_SOCIO = 'Deve ser informado o nome do sócio.';

const dois = (n: number) => String(n).padStart(2, '0');
export const hojeIso = (hoje: Date) => `${hoje.getFullYear()}-${dois(hoje.getMonth() + 1)}-${dois(hoje.getDate())}`;
const paraBr = (iso: string) => {
  const [a, m, d] = iso.split('-');
  return `${d}/${m}/${a}`;
};
const igual = (a: string, b: string) => a.trim().toLowerCase() === b.trim().toLowerCase();
const tem = (lista: readonly number[], v: number | null) => v != null && lista.includes(v);

// ── Linhas novas ──
export const cartaoVazio = (): ICartao => ({ tipoCartao: null, nome: '' });
/** VAL-CR-01: referência nova vem com a data atual (construtor do legado). */
export const referenciaVazia = (hoje: Date): IReferencia => ({
  tipoReferencia: null, nome: '', telefone: '', dataCadastro: hojeIso(hoje), observacao: '',
});
export const bemVazio = (): IBem => ({
  idTipoBem: null, tipoBem: '', descricao: '', valor: null, situacaoBem: null, observacao: '',
});
export const parenteVazio = (): IParente => ({
  tipoParente: null, grauParente: null, nome: '', dataNascimento: '', telefone: '', renda: null, observacao: '',
});
/** OP-CS-01: sócio novo com Ativo ligado e Assina desligado. */
export const socioVazio = (): ISocio => ({
  nome: '', cpf: '', rg: '', dataNascimento: '', assina: false, participacao: null, ativo: true,
});

// ── Regras dos diálogos (`outros` = as demais linhas da lista) ──

export const validarCartao = (c: ICartao, outros: ICartao[]): string[] => {
  const e: string[] = [];
  if (!tem(CODIGOS.tipoCartao, c.tipoCartao)) e.push(MSG_TIPO_CARTAO);
  if (!c.nome.trim()) e.push(MSG_NOME_CARTAO);
  else if (c.tipoCartao != null && outros.some((o) => o.tipoCartao === c.tipoCartao && igual(o.nome, c.nome)))
    e.push(MSG_CARTAO_REPETIDO); // VAL-CC-01
  return e;
};

/** VAL-CR-01: a data de cadastro não pode passar de hoje. */
export const validarDataCadastro = (iso: string, hoje: Date): string | null => {
  const h = hojeIso(hoje);
  return iso && iso > h ? `A data cadastro da referência deve ser MENOR ou IGUAL a data atual '${paraBr(h)}'.` : null;
};

/** CL2-D4: repetição desligada no legado — não confere. */
export const validarReferencia = (r: IReferencia, hoje: Date): string[] => {
  const e: string[] = [];
  if (!tem(CODIGOS.tipoReferencia, r.tipoReferencia)) e.push(MSG_TIPO_REFERENCIA);
  if (!r.nome.trim()) e.push(MSG_NOME_REFERENCIA);
  const d = validarDataCadastro(r.dataCadastro, hoje);
  if (d) e.push(d);
  return e;
};

export const validarBem = (b: IBem): string[] => {
  const e: string[] = [];
  if (!b.idTipoBem) e.push(MSG_TIPO_BEM);
  if (!b.descricao.trim()) e.push(MSG_DESCRICAO_BEM);
  if (!tem(CODIGOS.situacaoBem, b.situacaoBem)) e.push(MSG_SITUACAO_BEM);
  if (b.valor != null && b.valor < 0) e.push(MSG_VALOR_FORA_FAIXA); // VAL-CB-01
  return e;
};

export const validarParente = (p: IParente, hoje: Date): string[] => {
  const e: string[] = [];
  if (!tem(CODIGOS.tipoParente, p.tipoParente)) e.push(MSG_TIPO_PARENTE);
  if (!tem(CODIGOS.grauParente, p.grauParente)) e.push(MSG_GRAU_PARENTE);
  if (!p.nome.trim()) e.push(MSG_NOME_PARENTE);
  const n = validarNascimento(p.dataNascimento, hoje);
  if (n) e.push(n);
  return e;
};

/** VAL-CS-01/02 — ClienteSocio.ValidarSocioUnico: a primeira outra linha que repete nome ou CPF. */
export const socioRepetido = (s: ISocio, outros: ISocio[]): string | null => {
  const cpf = digitos(s.cpf, 11);
  if (!s.nome.trim() && !cpf) return null;
  for (const o of outros) {
    let msg: string | null = null;
    const nome = !!s.nome.trim() && igual(o.nome, s.nome);
    if (nome) msg = MSG_SOCIO_NOME_REPETIDO;
    if (cpf && digitos(o.cpf, 11) === cpf) msg = nome ? MSG_SOCIO_NOME_CPF_REPETIDO : MSG_SOCIO_CPF_REPETIDO;
    if (msg) return msg;
  }
  return null;
};

/** VAL-CS-03 (o VAL-CS-04, pergunta com o PAR-03 ligado, fica em cpfCnpj.ts), 05, 06 e 07. */
export const validarSocio = (s: ISocio, outros: ISocio[], aceitaCpfInvalido: boolean, hoje: Date): string[] => {
  const e: string[] = [];
  if (!s.nome.trim()) e.push(MSG_NOME_SOCIO);
  if (s.cpf && !aceitaCpfInvalido && !isValidCPF(s.cpf)) e.push(MSG_CPF_INVALIDO);
  const r = socioRepetido(s, outros);
  if (r) e.push(r);
  if (s.participacao != null && (s.participacao < 0 || s.participacao > 100)) e.push(MSG_VALOR_FORA_FAIXA);
  const n = validarNascimento(s.dataNascimento, hoje);
  if (n) e.push(n);
  return e;
};

// ── Abas por tipo de pessoa (OP-CL2-04: a lista escondida continua gravada) ──
// ── Parte 3: aba Filial ──

export const filialVazia = (): IFilialCliente => ({ idFilial: null, nomeFilial: '', ativo: true, gravada: false, logada: false });

/** VAL-CF-04 (obrigatória), VAL-CF-01 (repetida) e VAL-CF-02 (filial de linha gravada não muda). */
export const validarFilial = (f: IFilialCliente, outros: IFilialCliente[], original?: IFilialCliente): string[] => {
  const erros: string[] = [];
  if (f.idFilial == null) erros.push(MSG_FILIAL_OBRIGATORIA);
  else if (outros.some((o) => o.idFilial === f.idFilial)) erros.push(MSG_FILIAL_REPETIDA);
  if (original?.gravada && original.idFilial !== f.idFilial) erros.push(MSG_FILIAL_ALTERADA);
  return erros;
};

/** CL3-D1 (filial logada) e VAL-CF-03 (o usuário precisa ter acesso à filial) antes de tirar uma linha gravada. */
export const motivoNaoExcluirFilial = (f: IFilialCliente, filiaisUsuario: number[], idUsuario: number): string | null => {
  if (!f.gravada || f.idFilial == null) return null;
  if (f.logada) return MSG_FILIAL_LOGADA;
  if (!filiaisUsuario.includes(f.idFilial)) return msgFilialSemAcesso(idUsuario, f.idFilial);
  return null;
};

export const TIPO_PESSOA_FISICA = 2;
export const mostraParentes = (tipoPessoa: number | null | undefined) => tipoPessoa === TIPO_PESSOA_FISICA;
export const mostraSocios = (tipoPessoa: number | null | undefined) => tipoPessoa !== TIPO_PESSOA_FISICA;

// ── Servidor ↔ tela ──

const txt = (v: unknown) => (v == null ? '' : String(v));
const num = (v: unknown): number | null => (v == null || v === '' ? null : Number(v));
const ouNulo = (v: string) => (v.trim() === '' ? null : v);
const data = (v: unknown) => (v ? String(v).slice(0, 10) : '');

export const listasDoBackend = (d: any): IClienteListas => ({
  cartoes: (d?.cartoes ?? []).map((c: any): ICartao => ({ id: c.idClienteCartao, tipoCartao: num(c.tipoCartao), nome: txt(c.nome) })),
  referencias: (d?.referencias ?? []).map((r: any): IReferencia => ({
    id: r.idClienteReferencia, tipoReferencia: num(r.tipoReferencia), nome: txt(r.nome), telefone: txt(r.telefone),
    dataCadastro: data(r.dataCadastro), observacao: txt(r.observacao),
  })),
  bens: (d?.bens ?? []).map((b: any): IBem => ({
    id: b.idClienteBem, idTipoBem: num(b.idTipoBem), tipoBem: txt(b.descricaoTipoBem), descricao: txt(b.descricao), valor: num(b.valor),
    situacaoBem: num(b.situacaoBem), observacao: txt(b.observacao),
  })),
  parentes: (d?.parentes ?? []).map((p: any): IParente => ({
    id: p.idClienteParente, tipoParente: num(p.tipoParente), grauParente: num(p.grauParente), nome: txt(p.nome),
    dataNascimento: data(p.dataNascimento), telefone: txt(p.telefone), renda: num(p.renda), observacao: txt(p.observacao),
  })),
  socios: (d?.socios ?? []).map((s: any): ISocio => ({
    id: s.idClienteSocio, nome: txt(s.nome), cpf: txt(s.cpf), rg: txt(s.rg), dataNascimento: data(s.dataNascimento),
    assina: !!s.assina, participacao: num(s.participacao), ativo: s.ativo ?? true,
  })),
  filiais: (d?.filiais ?? []).map((f: any): IFilialCliente => ({
    idFilial: num(f.idFilial), nomeFilial: txt(f.nomeFilial), ativo: f.ativo ?? true, gravada: !!f.gravada, logada: !!f.logada,
  })),
});

export const listasParaBackend = (l: IClienteListas) => ({
  cartoes: l.cartoes.map((c) => ({ idClienteCartao: c.id ?? null, tipoCartao: c.tipoCartao, nome: c.nome.trim() })),
  referencias: l.referencias.map((r) => ({
    idClienteReferencia: r.id ?? null, tipoReferencia: r.tipoReferencia, nome: r.nome.trim(),
    telefone: ouNulo(digitos(r.telefone, 30)), dataCadastro: r.dataCadastro || null, observacao: ouNulo(r.observacao),
  })),
  bens: l.bens.map((b) => ({
    idClienteBem: b.id ?? null, idTipoBem: b.idTipoBem, descricao: b.descricao.trim(), valor: b.valor ?? 0,
    situacaoBem: b.situacaoBem, observacao: ouNulo(b.observacao),
  })),
  parentes: l.parentes.map((p) => ({
    idClienteParente: p.id ?? null, tipoParente: p.tipoParente, grauParente: p.grauParente, nome: p.nome.trim(),
    dataNascimento: p.dataNascimento || null, telefone: ouNulo(digitos(p.telefone, 30)), renda: p.renda,
    observacao: ouNulo(p.observacao),
  })),
  socios: l.socios.map((s) => ({
    idClienteSocio: s.id ?? null, nome: s.nome.trim(), cpf: ouNulo(digitos(s.cpf, 11)), rg: ouNulo(s.rg),
    dataNascimento: s.dataNascimento || null, assina: s.assina, participacao: s.participacao, ativo: s.ativo,
  })),
  filiais: l.filiais.map((f) => ({ idFilial: f.idFilial, ativo: f.ativo })),
});
