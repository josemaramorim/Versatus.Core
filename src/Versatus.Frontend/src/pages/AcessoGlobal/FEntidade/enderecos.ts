// Endereços da Entidade — docs/spec_entidade_enderecos.md v1.0 (RV-38a1). Lógica sem React, testada em enderecos.test.ts.
import { TIPOS_ENDERECO } from './enderecoTipo';

/** Um endereço da aba Endereço (GLOENTIDADEENDERECO), com as descrições das FKs para a grade. */
export interface IEndereco {
  key?: string;
  id?: number;
  tipo: number; // código do GLOTIPOENUMERADO (enderecoTipo.ts)
  ativo: boolean;
  padrao: boolean;
  cep: string;
  idCidade: number | null;
  cidade: string;
  uf: string;
  pais: string;
  idTipoLogradouro: number | null;
  tipoLogradouro: string;
  logradouro: string;
  numero: string;
  complemento: string;
  idBairro: number | null;
  bairro: string;
  caixaPostal: string;
}

export const TIPO_COMERCIAL = 10;
export const TIPO_ENTREGA = 12;

/** OP-EN-01: ativo, Comercial/Residencial, não padrão (o CEP da filial vem do servidor: GET /api/Entidade/endereco/novo). */
export const enderecoVazio = (): IEndereco => ({
  tipo: TIPO_COMERCIAL, ativo: true, padrao: false, cep: '', idCidade: null, cidade: '', uf: '', pais: '',
  idTipoLogradouro: null, tipoLogradouro: '', logradouro: '', numero: '', complemento: '', idBairro: null, bairro: '', caixaPostal: '',
});

export const soDigitos = (v: string | null | undefined) => (v ?? '').replace(/\D/g, '');

export const descricaoTipo = (codigo: number) => TIPOS_ENDERECO.find((t) => t.codigo === codigo)?.descricao ?? String(codigo);

/** OP-EN-02: trocar o tipo desmarca Padrão; "Padrão" só existe para Entrega. */
export const trocarTipo = (e: IEndereco, tipo: number): IEndereco => ({ ...e, tipo, padrao: false });
export const mostraPadrao = (e: IEndereco) => e.tipo === TIPO_ENTREGA;

/** OP-EN-06: sem cidade e sem CEP, os campos do logradouro ficam travados. */
export const logradouroTravado = (e: IEndereco) => !e.idCidade && soDigitos(e.cep) === '';

/** OP-EN-04: trocar a cidade limpa o bairro (o servidor completa o CEP). */
export const trocarCidade = (e: IEndereco, idCidade: number | null, cidade: string): IEndereco => ({
  ...e, idCidade, cidade, idBairro: null, bairro: '',
});

export const MSG_ENTREGA_PADRAO_INATIVO = "Para o endereço do tipo 'Entrega' definido como padrão, este endereço deve estar ativo. Verifique.";
export const MSG_LOGRADOURO = 'O logradouro deve conter no mínimo 1 caractere.';
export const MSG_BAIRRO_BLOQUEAR = 'Deve ser informado o bairro.';
export const MSG_BAIRRO_AVISO = 'É aconselhável informar o bairro.';
export const MSG_EDITAR_SEM_SELECAO = 'Deve ser selecionado um endereço para ser editado.'; // VAL-EN-15

/** AcaoBairroEntidade: sem valor ou outro valor age como Avisar (o legado lê 0). */
export const acaoBairro = (valor: string | null): 'NaoValidar' | 'Avisar' | 'BloquearSalvar' => {
  const v = (valor ?? '').trim().toLowerCase();
  return v === 'naovalidar' ? 'NaoValidar' : v === 'bloquearsalvar' ? 'BloquearSalvar' : 'Avisar';
};

/**
 * Conferência do diálogo antes de fechar (FEntidadeEndereco.ValidarEndereco): VAL-EN-01..04, 06, 07. O bairro de outra
 * cidade (VAL-EN-05) não aparece porque a busca filtra pela cidade; o servidor confere tudo de novo.
 */
export function validarEndereco(e: IEndereco, parametroBairro: string | null): { erros: string[]; aviso: string | null } {
  const erros: string[] = [];
  if (e.tipo === TIPO_ENTREGA && e.padrao && !e.ativo) erros.push(MSG_ENTREGA_PADRAO_INATIVO);
  if (!e.idCidade) erros.push('O campo Cidade é obrigatório');
  if (soDigitos(e.cep) === '') erros.push('O campo CEP é obrigatório');
  else if (soDigitos(e.cep).length > 8) erros.push('O campo CEP deve ter no máximo 8 caracteres.');
  if (!e.idTipoLogradouro) erros.push('O campo Tipo de logradouro é obrigatório');
  if ((e.logradouro ?? '').length < 1) erros.push(MSG_LOGRADOURO);
  if ((e.logradouro ?? '').length > 60) erros.push('O campo Logradouro deve ter no máximo 60 caracteres.');
  if ((e.complemento ?? '').length > 60) erros.push('O campo Complemento deve ter no máximo 60 caracteres.');
  if ((e.caixaPostal ?? '').length > 10) erros.push('O campo Caixa postal deve ter no máximo 10 caracteres.');

  let aviso: string | null = null;
  if (!e.idBairro) {
    const acao = acaoBairro(parametroBairro);
    if (acao === 'BloquearSalvar') erros.push(MSG_BAIRRO_BLOQUEAR);
    else if (acao === 'Avisar') aviso = MSG_BAIRRO_AVISO;
  }
  return { erros, aviso };
}

/** Resposta de /endereco/novo e /endereco/sugestao (EnderecoSugestaoDto) aplicada ao endereço do diálogo. */
export function aplicarSugestao(e: IEndereco, s: any): IEndereco {
  return {
    ...e,
    cep: s?.cep ?? '',
    idCidade: s?.idCidade > 0 ? s.idCidade : null,
    cidade: s?.descricaoCidade ?? '',
    uf: s?.uf ?? '',
    pais: s?.pais ?? '',
    idTipoLogradouro: s?.idTipoLogradouro > 0 ? s.idTipoLogradouro : null,
    tipoLogradouro: s?.descricaoTipoLogradouro ?? '',
    logradouro: s?.logradouro ?? '',
    complemento: s?.complemento ?? '',
    idBairro: s?.idBairro > 0 ? s.idBairro : null,
    bairro: s?.descricaoBairro ?? '',
  };
}

/** Query de GET /api/Entidade/endereco/sugestao. */
export function querySugestao(e: IEndereco, trocou: 'cep' | 'cidade'): string {
  const p = new URLSearchParams({ trocou });
  if (soDigitos(e.cep)) p.set('cep', soDigitos(e.cep));
  if (e.idCidade) p.set('idCidade', String(e.idCidade));
  if (e.idTipoLogradouro) p.set('idTipoLogradouro', String(e.idTipoLogradouro));
  if (e.logradouro) p.set('logradouro', e.logradouro);
  if (e.complemento) p.set('complemento', e.complemento);
  if (e.idBairro) p.set('idBairro', String(e.idBairro));
  return p.toString();
}

/** GET da entidade completa (EntidadeEndereco com Cidade.Pais, Bairro e TipoLogradouro) → linha da grade. */
export function enderecoDoBackend(end: any): IEndereco {
  return {
    id: end.idEntidadeEndereco,
    tipo: Number(end.tipoEndereco),
    ativo: end.ativo ?? true,
    padrao: end.padrao ?? false,
    cep: end.cep ?? '',
    idCidade: end.idCidade || null,
    cidade: end.cidade?.descricao ?? '',
    uf: end.cidade?.uf ?? '',
    pais: end.cidade?.pais?.descricao ?? '',
    idTipoLogradouro: end.idTipoLogradouro || null,
    tipoLogradouro: end.tipoLogradouro?.descricao ?? '',
    logradouro: end.logradouro ?? '',
    numero: end.numero == null ? '' : String(end.numero),
    complemento: end.complemento ?? '',
    idBairro: end.idBairro || null,
    bairro: end.bairro?.descricao ?? '',
    caixaPostal: end.caixaPostal ?? '',
  };
}

/** Linha da grade → SalvarEntidadeEnderecoDto (CEP só com dígitos; número vazio = null). */
export function enderecoParaBackend(e: IEndereco) {
  const numero = soDigitos(e.numero);
  return {
    idEntidadeEndereco: e.id ?? null,
    tipoEndereco: Number(e.tipo),
    ativo: e.ativo,
    padrao: e.tipo === TIPO_ENTREGA ? e.padrao : false,
    cep: soDigitos(e.cep),
    idCidade: e.idCidade,
    idTipoLogradouro: e.idTipoLogradouro,
    logradouro: e.logradouro,
    numero: numero === '' ? null : Number(numero),
    complemento: e.complemento,
    idBairro: e.idBairro,
    caixaPostal: e.caixaPostal,
  };
}

/** Coluna "Endereço" da grade, como o legado monta o texto. */
export const enderecoTexto = (e: IEndereco) =>
  [e.tipoLogradouro, e.logradouro].filter(Boolean).join(' ') + (e.numero ? `, ${e.numero}` : '');

export const formatarCep = (cep: string) => {
  const d = soDigitos(cep);
  return d.length === 8 ? `${d.slice(0, 5)}-${d.slice(5)}` : d;
};
