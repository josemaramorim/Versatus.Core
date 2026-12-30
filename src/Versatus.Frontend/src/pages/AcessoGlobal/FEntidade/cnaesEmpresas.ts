// CNAEs e empresas vinculadas da Entidade — docs/spec_entidade_cnaes_empresas.md v1.0 (RV-38c).
// Lógica sem React, testada em cnaesEmpresas.test.ts. O servidor repete as regras ao gravar (ED-D4).

/** Um CNAE da aba CNAE (GLOENTIDADEJURIDICACNAE), com a descrição para a grade. */
export interface ICnaeEntidade {
  key?: string;
  id?: number;
  idCnae: number | null;
  cnae: string;
  principal: boolean;
}

/** Uma empresa da aba Empresas vinculadas (GLOENTIDADEEMPRESA). `gravada`: o vínculo já está no banco (VAL-EE-05). */
export interface IEmpresaVinculada {
  key?: string;
  idEmpresa: number | null;
  empresa: string;
  ativo: boolean;
  gravada: boolean;
}

// ── Mensagens: as mesmas do servidor (EntidadeCnaeEmpresaService) ──
export const MSG_CNAE_REPETIDO = 'Este CNAE já foi informado.'; // VAL-CN-01
export const MSG_CNAE_SEM_PRINCIPAL = 'Deve ser MARCADO um CNAE como PRINCIPAL.'; // VAL-CN-02
export const MSG_CNAE_VARIOS_PRINCIPAIS = 'Deve ser marcado SOMENTE um CNAE como PRINCIPAL.'; // VAL-CN-03
export const MSG_CNAE_NAO_INFORMADO = 'Deve ser informado o CNAE.';
export const MSG_EMPRESA_REPETIDA = 'Esta empresa já foi informada.'; // VAL-EE-04
export const MSG_TROCAR_EMPRESA = 'NÃO é permitido alterar empresa após ter sido salvo.'; // VAL-EE-05
export const MSG_EMPRESA_NAO_INFORMADA = 'Deve ser informada a empresa.';
export const MSG_SEM_EMPRESA = 'Deve ser informado a empresa para a entidade cadastrada.'; // VAL-EE-01
export const MSG_EDITAR_CNAE = 'Deve ser selecionado um CNAE para ser editado.';
export const MSG_EDITAR_EMPRESA = 'Deve ser selecionada uma empresa para ser editada.';

export const cnaeVazio = (): ICnaeEntidade => ({ idCnae: null, cnae: '', principal: false });
export const empresaVazia = (): IEmpresaVinculada => ({ idEmpresa: null, empresa: '', ativo: true, gravada: false });

/** VAL-CN-01 e CNAE obrigatório no diálogo. `outros` = os demais CNAEs da lista. */
export const validarCnae = (c: ICnaeEntidade, outros: ICnaeEntidade[]): string[] => {
  if (!c.idCnae) return [MSG_CNAE_NAO_INFORMADO];
  return outros.some((o) => o.idCnae === c.idCnae) ? [MSG_CNAE_REPETIDO] : [];
};

/** VAL-CN-02 / VAL-CN-03 sobre a lista inteira (lista vazia não é erro). */
export const validarListaCnaes = (lista: ICnaeEntidade[]): string | null => {
  if (lista.length === 0) return null;
  const principais = lista.filter((c) => c.principal).length;
  if (principais === 0) return MSG_CNAE_SEM_PRINCIPAL;
  if (principais > 1) return MSG_CNAE_VARIOS_PRINCIPAIS;
  return null;
};

/** OP-CN-01: o CNAE incluído numa lista vazia fica principal. Devolve a lista nova. */
export const aoIncluirCnae = (lista: ICnaeEntidade[], novo: ICnaeEntidade): ICnaeEntidade[] =>
  [...lista, lista.length === 0 ? { ...novo, principal: true } : novo];

/** OP-CN-02: ao excluir e sobrar um só CNAE não principal, ele passa a principal. Devolve a lista nova. */
export const aoExcluirCnae = (lista: ICnaeEntidade[], indice: number): ICnaeEntidade[] => {
  const resto = lista.filter((_, i) => i !== indice);
  return resto.length === 1 && !resto[0].principal ? [{ ...resto[0], principal: true }] : resto;
};

/** VAL-EE-04 / VAL-EE-05 e empresa obrigatória no diálogo. `original` = a linha antes da edição (null na inclusão). */
export const validarEmpresa = (
  e: IEmpresaVinculada,
  outras: IEmpresaVinculada[],
  original: IEmpresaVinculada | null,
): string[] => {
  if (!e.idEmpresa) return [MSG_EMPRESA_NAO_INFORMADA];
  if (original?.gravada && original.idEmpresa !== e.idEmpresa) return [MSG_TROCAR_EMPRESA];
  return outras.some((o) => o.idEmpresa === e.idEmpresa) ? [MSG_EMPRESA_REPETIDA] : [];
};

// ── Servidor ↔ tela ──

const descricaoCnae = (c: any) => {
  const cl = c?.classificacao ?? '';
  const d = c?.descricao ?? '';
  return cl && d ? `${cl} - ${d}` : String(cl || d);
};

export const cnaeDoBackend = (c: any): ICnaeEntidade => ({
  id: c.idEntidadeJuridicaCnae,
  idCnae: c.idCnae ?? null,
  cnae: descricaoCnae(c.cnae),
  principal: !!c.cnaePrincipal,
});

export const cnaeParaBackend = (c: ICnaeEntidade) => ({
  idEntidadeJuridicaCnae: c.id ?? null,
  idCnae: c.idCnae,
  cnaePrincipal: c.principal,
});

export const empresaDoBackend = (e: any): IEmpresaVinculada => ({
  idEmpresa: e.idEmpresa ?? null,
  empresa: String(e.empresa?.nome ?? ''),
  ativo: e.ativo !== false,
  gravada: true,
});

export const empresaParaBackend = (e: IEmpresaVinculada) => ({ idEmpresa: e.idEmpresa, ativo: e.ativo });
