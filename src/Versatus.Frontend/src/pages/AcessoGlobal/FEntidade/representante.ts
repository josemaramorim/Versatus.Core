// Papel Representante — docs/spec_entidade_representante.md v1.0.

/** Dados da aba (GET api/Entidade/{id}/representante, RP-D4). Existe = já gravado (UI-RP-01). */
export interface IRepresentanteForm {
  existe: boolean;
  idCategoria: number | null;
  ativo: boolean;
  usuarioInclusao: string | null;
  dataInclusao: string | null;
  horaInclusao: string | null;
  usuarioAlteracao: string | null;
  dataAlteracao: string | null;
  horaAlteracao: string | null;
}

export const representanteVazio = (): IRepresentanteForm => ({
  existe: false, idCategoria: null, ativo: true,
  usuarioInclusao: null, dataInclusao: null, horaInclusao: null,
  usuarioAlteracao: null, dataAlteracao: null, horaAlteracao: null,
});

export const representanteDoBackend = (d: Partial<IRepresentanteForm> | null | undefined): IRepresentanteForm => ({
  ...representanteVazio(),
  ...(d ?? {}),
  idCategoria: d?.idCategoria && d.idCategoria > 0 ? d.idCategoria : null,
  ativo: d?.ativo ?? true,
});

/** RP-D2: o que vai com a gravação da Entidade. */
export const representanteParaBackend = (r: IRepresentanteForm) => ({
  idCategoria: r.idCategoria && r.idCategoria > 0 ? r.idCategoria : null,
  ativo: !!r.ativo,
});

/** UI-RP-01: o quadro de usuário só aparece com o representante gravado. */
export const mostraUsuarioRepresentante = (r: IRepresentanteForm | null | undefined) => !!r?.existe;
