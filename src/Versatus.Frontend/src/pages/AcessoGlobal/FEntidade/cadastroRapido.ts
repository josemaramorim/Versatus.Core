import { soDigitos, type IEndereco } from './enderecos';

// RV-38a2 — cadastro rápido de cidade/bairro a partir do endereço. Spec: docs/spec_cadastro_bairro_cidade.md v1.0.
// Origem: FCadastroBairroCidade.cs e EnderecoEditor.cs (CadastrarCidadeBairro). As regras que dependem do país da filial
// ficam no servidor (CR-D2): aqui só se aplica o que ele devolve.

export type ModoCadastroRapido = 'cidade' | 'bairro';

export interface ICadastroRapido {
  idCidade: number | null;
  cidade: string;
  uf: string | null;
  idPais: number | null;
  cep: string;
  codigoIBGE: string;
  bairro: string;
}

export interface IResultadoCadastroRapido {
  /** Só no modo Cidade. */
  cidade: { id: number; descricao: string } | null;
  bairro: { id: number; descricao: string };
}

export const TOOLTIP_NOVA_CIDADE = 'Clicar para cadastrar uma nova cidade';
export const TOOLTIP_NOVO_BAIRRO = 'Clicar para cadastrar uma novo bairro';
export const MSG_BAIRRO_OBRIGATORIO = 'Deve ser informado o bairro.'; // VAL-CR-02

/** OP-CR-10. */
export const tituloCadastroRapido = (modo: ModoCadastroRapido) => (modo === 'bairro' ? 'Cadastro bairro' : 'Cadastro cidade/bairro');

/** OP-CR-11: no modo Bairro, UF, País, CEP, Cód. IBGE e Cidade vêm da cidade escolhida. */
export const camposDaCidadeTravados = (modo: ModoCadastroRapido) => modo === 'bairro';

/** Resposta de GET api/Cidade/cadastro-rapido (OP-CR-03, 12, 13). */
export const cadastroRapidoDoServidor = (r: any): ICadastroRapido => ({
  idCidade: r?.idCidade ?? null,
  cidade: r?.cidade ?? '',
  uf: r?.uf ?? null,
  idPais: r?.idPais ?? null,
  cep: r?.cep ?? '',
  codigoIBGE: r?.codigoIBGE ?? '',
  bairro: r?.bairro ?? '',
});

/** OP-CR-13/14: resposta de GET api/Cidade/cadastro-rapido/troca-pais aplicada ao formulário. */
export function aplicarTrocaPais(f: ICadastroRapido, idPais: number | null, r: any): ICadastroRapido {
  const novo: ICadastroRapido = { ...f, idPais, cep: r?.cep ?? '', codigoIBGE: r?.codigoIBGE ?? '', uf: r?.uf ?? null };
  if (r?.limparCidadeEBairro) return { ...novo, cidade: '', bairro: '' };
  if (r?.bairro) return { ...novo, bairro: r.bairro };
  return novo;
}

/** VAL-CR-02 (o servidor confere de novo, com as regras da cidade e do bairro). */
export function validarCadastroRapido(modo: ModoCadastroRapido, f: ICadastroRapido): string[] {
  const erros: string[] = [];
  if (modo === 'cidade') {
    if (f.cidade.trim() === '') erros.push('O campo Cidade é obrigatório');
    if (!f.uf) erros.push('O campo UF é obrigatório');
    if (!f.idPais) erros.push('O campo País é obrigatório');
  }
  if (f.bairro.trim() === '') erros.push(MSG_BAIRRO_OBRIGATORIO);
  return erros;
}

/** Corpo de POST api/Cidade/com-bairro (modo Cidade) ou de POST api/Bairro (modo Bairro). */
export function corpoCadastroRapido(modo: ModoCadastroRapido, f: ICadastroRapido) {
  if (modo === 'bairro') return { descricao: f.bairro.trim(), idCidade: f.idCidade, ativo: true };
  return {
    descricao: f.cidade.trim(),
    uf: f.uf,
    idPais: f.idPais,
    cep: soDigitos(f.cep) === '' ? null : soDigitos(f.cep),
    codigoIBGE: f.codigoIBGE.trim() === '' ? null : f.codigoIBGE.trim(),
    bairro: f.bairro.trim(),
  };
}

/** Resposta do servidor depois de gravar. */
export function resultadoCadastroRapido(modo: ModoCadastroRapido, r: any): IResultadoCadastroRapido {
  if (modo === 'bairro') return { cidade: null, bairro: { id: r.idBairro, descricao: r.descricao } };
  return {
    cidade: { id: r.cidade.idCidade, descricao: `${r.cidade.descricao} - ${r.cidade.uf}` },
    bairro: { id: r.bairro.idBairro, descricao: r.bairro.descricao },
  };
}

/**
 * OP-CR-04 (UpdateInfoCadastroCidadeBairro): cidade nova → o CEP é limpo e o servidor o recarrega pela cidade (OP-EN-04),
 * o que também limpa o bairro; por isso o bairro novo entra por último, com `comBairro`.
 */
export const enderecoComCidadeNova = (e: IEndereco, cidade: { id: number; descricao: string }): IEndereco => ({
  ...e, cep: '', idCidade: cidade.id, cidade: cidade.descricao, idBairro: null, bairro: '',
});

export const comBairro = (e: IEndereco, bairro: { id: number; descricao: string }): IEndereco => ({
  ...e, idBairro: bairro.id, bairro: bairro.descricao,
});
