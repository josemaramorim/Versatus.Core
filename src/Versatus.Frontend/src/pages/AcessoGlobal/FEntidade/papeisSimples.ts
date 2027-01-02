// Papéis Prospecto, Outro e Contador — docs/spec_entidade_prospecto_outro_contador.md v1.0.

/** Auditoria comum (UI-PO-01, UI-CT-01). Existe = já gravado. */
export interface IPapelAuditado {
  existe: boolean;
  ativo: boolean;
  usuarioInclusao: string | null;
  dataInclusao: string | null;
  horaInclusao: string | null;
  usuarioAlteracao: string | null;
  dataAlteracao: string | null;
  horaAlteracao: string | null;
}

/** Abas Prospecto e Outro (GET api/Entidade/{id}/prospecto | outro). */
export interface IPapelCategoriaForm extends IPapelAuditado {
  idCategoria: number | null;
}

/** Aba Contador (GET api/Entidade/{id}/contador). */
export interface IContadorForm extends IPapelAuditado {
  crc: string;
  nomeContador: string;
  cpfContador: string;
}

export const TAMANHO_CONTADOR = { crc: 15, nome: 50 } as const;
export const MSG_CRC = 'Deve ser informado o CRC.';
export const AVISO_JURIDICA_SEM_NOME_CPF =
  "Para a entidade jurídica do tipo 'Contador' é aconselhável informar o nome e o CPF do contador.";

const auditadoVazio = (): IPapelAuditado => ({
  existe: false, ativo: true,
  usuarioInclusao: null, dataInclusao: null, horaInclusao: null,
  usuarioAlteracao: null, dataAlteracao: null, horaAlteracao: null,
});

export const papelCategoriaDoBackend = (d: Partial<IPapelCategoriaForm> | null | undefined): IPapelCategoriaForm => ({
  ...auditadoVazio(),
  ...(d ?? {}),
  idCategoria: d?.idCategoria && d.idCategoria > 0 ? d.idCategoria : null,
  ativo: d?.ativo ?? true,
});

export const contadorDoBackend = (d: Partial<IContadorForm> | null | undefined): IContadorForm => ({
  ...auditadoVazio(),
  ...(d ?? {}),
  crc: d?.crc ?? '',
  nomeContador: d?.nomeContador ?? '',
  cpfContador: d?.cpfContador ?? '',
  ativo: d?.ativo ?? true,
});

/** PC-D2: o que vai com a gravação da Entidade. */
export const papelCategoriaParaBackend = (p: IPapelCategoriaForm) => ({
  idCategoria: p.idCategoria && p.idCategoria > 0 ? p.idCategoria : null,
  ativo: !!p.ativo,
});

/** PC-D2/PC-D4: nome e CPF só contam na jurídica (na física o servidor usa os da entidade, OP-CT-01). */
export const contadorParaBackend = (c: IContadorForm, juridica: boolean) => ({
  crc: c.crc?.trim() || null,
  ativo: !!c.ativo,
  nomeContador: juridica ? c.nomeContador?.trim() || null : null,
  cpfContador: juridica ? (c.cpfContador ?? '').replace(/\D/g, '') || null : null,
});

/** UI-PO-01 / UI-CT-01: o quadro de usuário só aparece com o papel gravado. */
export const mostraUsuarioPapel = (p: IPapelAuditado | null | undefined) => !!p?.existe;

/** OP-CT-02 (LigarControlesContador): o quadro Nome/CPF do contador só aparece para jurídica (tipoPessoa 3). */
export const mostraQuadroContador = (tipoPessoa: number | null | undefined) => Number(tipoPessoa) === 3;

// Papéis Intermediador comercial e Agência — docs/spec_entidade_intermediador_agencia.md v1.0.

/** Aba Intermediador (GET api/Entidade/{id}/intermediador). AtivoFilial/Identificação = filial logada. */
export interface IIntermediadorForm extends IPapelCategoriaForm {
  ativoFilial: boolean;
  identificacaoIntermediador: string;
}

/** Aba Agência (GET api/Entidade/{id}/agencia). */
export interface IAgenciaForm extends IPapelAuditado {
  idBanco: number | null;
  descricaoBanco: string | null;
  numero: string;
  digito: string;
  descricao: string;
}

export const TAMANHO_AGENCIA = { numero: 4, digito: 1, descricao: 100, identificacao: 60 } as const;
export const MSG_IDENTIFICACAO_OBRIGATORIA = 'Deve ser informado a identificação da empresa no intermediador comercial.';
export const MSG_IDENTIFICACAO_MINIMO =
  'A identificação da empresa no intermediador comercial, deve ter no MÍNIMO 2 (dois) caracteres.';

export const intermediadorDoBackend = (d: Partial<IIntermediadorForm> | null | undefined): IIntermediadorForm => ({
  ...papelCategoriaDoBackend(d),
  ativoFilial: !!d?.ativoFilial,
  identificacaoIntermediador: d?.identificacaoIntermediador ?? '',
});

export const agenciaDoBackend = (d: Partial<IAgenciaForm> | null | undefined): IAgenciaForm => ({
  ...auditadoVazio(),
  ...(d ?? {}),
  idBanco: d?.idBanco && d.idBanco > 0 ? d.idBanco : null,
  descricaoBanco: d?.descricaoBanco ?? null,
  numero: d?.numero ?? '',
  digito: d?.digito ?? '',
  descricao: d?.descricao ?? '',
  ativo: d?.ativo ?? true,
});

/** VAL-IC (IntermediadorComercialFilial.Validar): só com "Ativo na filial" marcado. */
export const validarIdentificacao = (ativoFilial: boolean, identificacao: string | null | undefined): string | null => {
  if (!ativoFilial) return null;
  const t = (identificacao ?? '').trim();
  if (!t) return MSG_IDENTIFICACAO_OBRIGATORIA;
  if (t.length < 2) return MSG_IDENTIFICACAO_MINIMO;
  return null;
};

/** IA-D2: desmarcar "Ativo na filial" limpa a identificação (o servidor faz o mesmo). */
export const intermediadorParaBackend = (p: IIntermediadorForm) => ({
  ...papelCategoriaParaBackend(p),
  ativoFilial: !!p.ativoFilial,
  identificacaoIntermediador: p.ativoFilial ? p.identificacaoIntermediador?.trim() || null : null,
});

export const agenciaParaBackend = (a: IAgenciaForm) => ({
  idBanco: a.idBanco && a.idBanco > 0 ? a.idBanco : null,
  numero: a.numero?.trim() || null,
  digito: a.digito?.trim() || null,
  descricao: a.descricao?.trim() || null,
  ativo: !!a.ativo,
});
