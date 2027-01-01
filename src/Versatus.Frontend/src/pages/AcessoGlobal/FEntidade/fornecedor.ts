// Papel Fornecedor, parte 1 — docs/spec_entidade_fornecedor_parte1.md v1.0.

/** Sub-aba 1 Representante (GLOFORNECEDORREPRESENTANTE). `gravado` = já estava no banco (VAL-FN-04). */
export interface IFornecedorRepresentante {
  idRepresentante: number | null;
  nome: string;
  gravado: boolean;
}

/** Sub-aba 2 Contas (GLOFORNECEDORCONTA), colunas na ordem do legado. */
export interface IFornecedorConta {
  idFornecedorConta: number | null;
  idBanco: number | null;
  descricaoBanco: string;
  agencia: string;
  digitoAgencia: string;
  contaCorrente: string;
  digitoConta: string;
  tipoConta: string;
  favorecido: string;
  cpfCnpjFavorecido: string;
  complemento: string;
}

/** Dados da aba (GET api/Entidade/{id}/fornecedor, FN-D2). Existe = já gravado (FN-D6). */
export interface IFornecedorForm {
  existe: boolean;
  idCategoria: number | null;
  idCondicaoPagamento: number | null;
  codigoAlternativo: string;
  fornecedorCotacao: boolean;
  ativo: boolean;
  representantes: IFornecedorRepresentante[];
  contas: IFornecedorConta[];
  usuarioInclusao: string | null;
  dataInclusao: string | null;
  horaInclusao: string | null;
  usuarioAlteracao: string | null;
  dataAlteracao: string | null;
  horaAlteracao: string | null;
}

/** Tamanhos das colunas (GLOFORNECEDORCONTA). */
export const TAMANHO = { agencia: 4, digitoAgencia: 1, contaCorrente: 10, digitoConta: 2, tipoConta: 20, favorecido: 50, cpfCnpjFavorecido: 20, complemento: 50, codigoAlternativo: 20 };

/** FN-D4: as mesmas mensagens do servidor. */
export const MSG = {
  banco: 'Deve ser informado o banco.',
  agencia: 'Deve ser informada a agência.',
  digitoAgencia: 'Deve ser informado o dígito da agência.',
  conta: 'Deve ser informada a conta.',
  digitoConta: 'Deve ser informado o dígito da conta.',
  representante: 'Deve ser informado o representante.',
  igualEntidade: (id: number) => `O representante informado deve ser diferente do cadastro da entidade (${id}) selecionada.`,
  repetido: 'Este representante já foi informado.',
  alterarGravado: 'NÃO é permitido alterar representante após ter sido salvo.',
};

/** OP-FN-01: fornecedor novo nasce ativo e de cotação. */
export const fornecedorVazio = (): IFornecedorForm => ({
  existe: false, idCategoria: null, idCondicaoPagamento: null, codigoAlternativo: '', fornecedorCotacao: true, ativo: true,
  representantes: [], contas: [],
  usuarioInclusao: null, dataInclusao: null, horaInclusao: null, usuarioAlteracao: null, dataAlteracao: null, horaAlteracao: null,
});

const num = (v: unknown) => (typeof v === 'number' && v > 0 ? v : null);
const txt = (v: unknown) => (typeof v === 'string' ? v : '');

export const fornecedorDoBackend = (d: any): IFornecedorForm => ({
  ...fornecedorVazio(),
  ...(d ?? {}),
  idCategoria: num(d?.idCategoria),
  idCondicaoPagamento: num(d?.idCondicaoPagamento),
  codigoAlternativo: txt(d?.codigoAlternativo),
  fornecedorCotacao: d?.fornecedorCotacao ?? true,
  ativo: d?.ativo ?? true,
  representantes: (d?.representantes ?? []).map((r: any) => ({ idRepresentante: r.idRepresentante, nome: txt(r.nome), gravado: true })),
  contas: (d?.contas ?? []).map((c: any): IFornecedorConta => ({
    idFornecedorConta: num(c.idFornecedorConta), idBanco: num(c.idBanco), descricaoBanco: txt(c.descricaoBanco),
    agencia: txt(c.agencia), digitoAgencia: txt(c.digitoAgencia), contaCorrente: txt(c.contaCorrente), digitoConta: txt(c.digitoConta),
    tipoConta: txt(c.tipoConta), favorecido: txt(c.favorecido), cpfCnpjFavorecido: txt(c.cpfCnpjFavorecido), complemento: txt(c.complemento),
  })),
});

/** FN-D2: o que vai com a gravação da Entidade. */
export const fornecedorParaBackend = (f: IFornecedorForm) => ({
  idCategoria: f.idCategoria && f.idCategoria > 0 ? f.idCategoria : null,
  idCondicaoPagamento: f.idCondicaoPagamento && f.idCondicaoPagamento > 0 ? f.idCondicaoPagamento : null,
  codigoAlternativo: f.codigoAlternativo.trim() || null,
  fornecedorCotacao: !!f.fornecedorCotacao,
  ativo: !!f.ativo,
  representantes: f.representantes.map((r) => r.idRepresentante).filter((i): i is number => !!i),
  contas: f.contas.map((c) => ({
    idFornecedorConta: c.idFornecedorConta, idBanco: c.idBanco ?? 0,
    agencia: c.agencia.trim(), digitoAgencia: c.digitoAgencia.trim(), contaCorrente: c.contaCorrente.trim(), digitoConta: c.digitoConta.trim(),
    tipoConta: c.tipoConta.trim() || null, favorecido: c.favorecido.trim() || null,
    cpfCnpjFavorecido: c.cpfCnpjFavorecido.trim() || null, complemento: c.complemento.trim() || null,
  })),
});

/** FN-D6: a sub-aba Complemento só aparece com o fornecedor gravado. */
export const mostraComplementoFornecedor = (f: IFornecedorForm | null | undefined) => !!f?.existe;

/** OP-FN-04: conta nova com o favorecido e o CPF/CNPJ da entidade (SetarFavorecidoDefault); VAL-FN-05 corta o nome. */
export const contaVazia = (nomeEntidade: string, cpfCnpjEntidade: string): IFornecedorConta => ({
  idFornecedorConta: null, idBanco: null, descricaoBanco: '', agencia: '', digitoAgencia: '', contaCorrente: '', digitoConta: '',
  tipoConta: '', favorecido: (nomeEntidade ?? '').slice(0, TAMANHO.favorecido), cpfCnpjFavorecido: cpfCnpjEntidade ?? '', complemento: '',
});

/** FN-D4: os campos obrigatórios da conta. */
export const validarConta = (c: IFornecedorConta): string[] => {
  const e: string[] = [];
  if (!c.idBanco) e.push(MSG.banco);
  if (!c.agencia.trim()) e.push(MSG.agencia);
  if (!c.digitoAgencia.trim()) e.push(MSG.digitoAgencia);
  if (!c.contaCorrente.trim()) e.push(MSG.conta);
  if (!c.digitoConta.trim()) e.push(MSG.digitoConta);
  return e;
};

/** VAL-FN-02..04 no diálogo (o servidor confere de novo as duas primeiras). */
export const validarRepresentante = (r: IFornecedorRepresentante, inicial: IFornecedorRepresentante,
  outros: IFornecedorRepresentante[], idEntidade: number): string[] => {
  if (inicial.gravado && r.idRepresentante !== inicial.idRepresentante) return [MSG.alterarGravado];
  if (!r.idRepresentante) return [MSG.representante];
  if (idEntidade > 0 && r.idRepresentante === idEntidade) return [MSG.igualEntidade(idEntidade)];
  if (outros.some((o) => o.idRepresentante === r.idRepresentante)) return [MSG.repetido];
  return [];
};
