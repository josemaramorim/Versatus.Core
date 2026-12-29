// Telefones e contatos da Entidade — docs/spec_entidade_telefones_contatos.md v1.0 (RV-38b).
// Lógica sem React, testada em telefonesContatos.test.ts. O servidor repete as regras ao gravar (RT-D4).
import { isValidCPF } from './schema';

/** Um telefone da aba Telefones (GLOENTIDADETELEFONE). */
export interface ITelefone {
  key?: string;
  id?: number;
  tipo: number | null; // TelefoneTipo: 14..17 (Regra 19)
  ddd: string;
  ddi: string;
  telefone: string;
  observacao: string;
}

/** Um contato da aba Contatos (GLOENTIDADECONTATO), com a descrição do tipo para a grade. */
export interface IContato {
  key?: string;
  id?: number;
  idTipoContato: number | null;
  tipoContato: string;
  nome: string;
  cpf: string;
  rg: string;
  dataNascimento: string; // yyyy-MM-dd ou ''
  ddi: string;
  ddd: string;
  telefone: string;
  email: string;
  observacao: string;
}

/** TelefoneTipo do legado (GLOTIPOENUMERADO pai 13): o banco tem os mesmos quatro códigos. */
export const TIPOS_TELEFONE = [
  { codigo: 14, descricao: 'Comercial' },
  { codigo: 15, descricao: 'Residencial' },
  { codigo: 16, descricao: 'Fax' },
  { codigo: 17, descricao: 'Celular' },
] as const;

export const descricaoTipoTelefone = (codigo: number | null) =>
  codigo == null ? '' : TIPOS_TELEFONE.find((t) => t.codigo === codigo)?.descricao ?? String(codigo);

// ── Mensagens (spec §3) ──
export const MSG_TELEFONE_TAMANHO =
  'O telefone deve conter no mínimo 6 e no máximo 14 caracteres.\r\nVerifique na(s) linha(s) abaixo:\r\n\r\n'; // VAL-TE-01
export const MSG_TIPO_TELEFONE = 'Deve ser informado o tipo do telefone.'; // VAL-TE-02 (RT-D3)
export const MSG_CONTATO_REPETIDO = 'Este tipo de contato com o nome já foram informados.'; // VAL-CO-01
export const MSG_CPF_INVALIDO = 'CNPJ ou CPF inválido.'; // VAL-CO-02
export const MSG_TIPO_CONTATO = 'Deve ser informado o tipo do contato.'; // VAL-CO-06 (RT-D3)
export const MSG_NOME_CONTATO = 'Deve ser informado o nome do contato.'; // VAL-CO-06 (RT-D3)
export const MSG_EDITAR_TELEFONE = 'Deve ser selecionado um telefone para ser editado.';
export const MSG_EDITAR_CONTATO = 'Deve ser selecionado um contato para ser editado.';

export const telefoneVazio = (): ITelefone => ({ tipo: null, ddd: '', ddi: '', telefone: '', observacao: '' });

export const contatoVazio = (): IContato => ({
  idTipoContato: null, tipoContato: '', nome: '', cpf: '', rg: '', dataNascimento: '', ddi: '', ddd: '', telefone: '', email: '',
  observacao: '',
});

/** OP-TE-01 / OP-CO-01: máscara "###": só dígitos, até o tamanho da coluna. */
export const digitos = (v: string | null | undefined, maximo: number) => (v ?? '').replace(/\D/g, '').slice(0, maximo);

const dois = (n: number) => String(n).padStart(2, '0');
const paraIso = (d: Date) => `${d.getFullYear()}-${dois(d.getMonth() + 1)}-${dois(d.getDate())}`;
const paraBr = (iso: string) => {
  const [a, m, d] = iso.split('-');
  return `${d}/${m}/${a}`;
};

/** VAL-TE-01 para o telefone da linha `linha` (1, 2, ...): o diálogo avisa com a mensagem do legado. */
export const tamanhoTelefone = (t: ITelefone, linha: number): string | null => {
  const n = t.telefone ?? '';
  return n !== '' && (n.length < 6 || n.length > 14) ? `${MSG_TELEFONE_TAMANHO}Lin:${linha}\r\n` : null;
};

export const validarTelefone = (t: ITelefone, linha: number): string[] => {
  const erros: string[] = [];
  if (!TIPOS_TELEFONE.some((x) => x.codigo === t.tipo)) erros.push(MSG_TIPO_TELEFONE);
  const tamanho = tamanhoTelefone(t, linha);
  if (tamanho) erros.push(tamanho);
  return erros;
};

/** VAL-CO-05 — expressão de Funcoes.ValidaEnderecoEmail, vários e-mails separados por ";" (RT-D2: vale o informado). */
const EXPRESSAO_EMAIL = /^[A-Za-z0-9](([_.-]?[a-zA-Z0-9_.-]+)*)@([A-Za-z0-9]+)(([.-]?[a-zA-Z0-9]+)*)\.([A-Za-z]{2,})$/i;
export const emailValido = (email: string) => email !== '' && email.split(';').every((e) => EXPRESSAO_EMAIL.test(e));
export const msgEmail = (email: string) => `O endereço de e-mail informado '${email}' NÃO está preenchido corretamente.`;

/** VAL-CO-04 — GlobalUtil.ValidarDataInformadaDataAtual: anterior a hoje. */
export const validarNascimento = (iso: string, hoje: Date): string | null => {
  if (!iso) return null;
  const hojeIso = paraIso(hoje);
  return iso >= hojeIso
    ? `A data nascimento '${paraBr(iso)}' informada deve ser INFERIOR a data atual (${paraBr(hojeIso)}).`
    : null;
};

/**
 * VAL-CO-01, 02, 04, 05 e 06 do contato. `outros` = os demais contatos da lista. CPF inválido com o parâmetro
 * AceitaCnpjCpfInvalido ligado não é erro: a tela pergunta ao sair do campo (VAL-CO-03, cpfCnpj.ts).
 */
export const validarContato = (c: IContato, outros: IContato[], aceitaCpfInvalido: boolean, hoje: Date): string[] => {
  const erros: string[] = [];
  if (!c.idTipoContato) erros.push(MSG_TIPO_CONTATO);
  const nome = c.nome.trim();
  if (!nome) erros.push(MSG_NOME_CONTATO);
  else if (c.idTipoContato && outros.some((o) => o.idTipoContato === c.idTipoContato && o.nome.trim().toLowerCase() === nome.toLowerCase()))
    erros.push(MSG_CONTATO_REPETIDO);
  if (c.cpf && !aceitaCpfInvalido && !isValidCPF(c.cpf)) erros.push(MSG_CPF_INVALIDO);
  const nascimento = validarNascimento(c.dataNascimento, hoje);
  if (nascimento) erros.push(nascimento);
  if (c.email && !emailValido(c.email)) erros.push(msgEmail(c.email));
  return erros;
};

// ── Servidor ↔ tela ──

const texto = (v: unknown) => (v == null ? '' : String(v));
const ouNulo = (v: string) => (v.trim() === '' ? null : v);

export const telefoneDoBackend = (t: any): ITelefone => ({
  id: t.idEntidadeTelefone,
  tipo: t.tipoTelefone == null ? null : Number(t.tipoTelefone),
  ddd: texto(t.ddd),
  ddi: texto(t.ddi),
  telefone: texto(t.telefone),
  observacao: texto(t.observacao),
});

export const telefoneParaBackend = (t: ITelefone) => ({
  idEntidadeTelefone: t.id ?? null,
  tipoTelefone: t.tipo,
  ddd: ouNulo(t.ddd),
  ddi: ouNulo(t.ddi),
  telefone: ouNulo(t.telefone),
  observacao: ouNulo(t.observacao),
});

export const contatoDoBackend = (c: any): IContato => ({
  id: c.idEntidadeContato,
  idTipoContato: c.idTipoContato ?? null,
  tipoContato: texto(c.tipoContato?.descricao),
  nome: texto(c.nome),
  cpf: texto(c.cpf),
  rg: texto(c.rg),
  dataNascimento: c.dataNascimento ? String(c.dataNascimento).slice(0, 10) : '',
  ddi: texto(c.ddi),
  ddd: texto(c.ddd),
  telefone: texto(c.telefone),
  email: texto(c.email),
  observacao: texto(c.observacao),
});

export const contatoParaBackend = (c: IContato) => ({
  idEntidadeContato: c.id ?? null,
  idTipoContato: c.idTipoContato,
  nome: c.nome.trim(),
  cpf: ouNulo(digitos(c.cpf, 11)),
  rg: ouNulo(c.rg),
  dataNascimento: c.dataNascimento || null,
  ddi: ouNulo(c.ddi),
  ddd: ouNulo(c.ddd),
  telefone: ouNulo(c.telefone),
  email: ouNulo(c.email),
  observacao: ouNulo(c.observacao),
});

/** CPF para a grade: 999.999.999-99. */
export const formatarCpf = (cpf: string) => {
  const d = digitos(cpf, 11);
  return d.length === 11 ? `${d.slice(0, 3)}.${d.slice(3, 6)}.${d.slice(6, 9)}-${d.slice(9)}` : d;
};

export const formatarData = (iso: string) => (iso ? paraBr(iso) : '');
