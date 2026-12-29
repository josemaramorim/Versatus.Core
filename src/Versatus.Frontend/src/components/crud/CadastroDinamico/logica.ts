import type { CadastroModalMode } from '../../../types/cadastro';
import type { ICampoDinamico, IDescricaoCadastroDinamico, RegistroDinamico } from './tipos';

// Regras genéricas do cadastro em grade — docs/spec_cadastro_dinamico.md §2/§4, sem renderização para poderem ser
// testadas (logica.test.ts). Os textos são os mesmos do servidor (CadastroRegras.cs).

export const MSG = {
  obrigatorio: (titulo: string) => `O campo ${titulo} é obrigatório`, // ControleErro do legado, sem ponto
  tamanho: (titulo: string, tamanho: number) => `O campo ${titulo} deve ter no máximo ${tamanho} caracteres.`, // VAL-CD-01
} as const;

export const todosOsCampos = (d: IDescricaoCadastroDinamico): ICampoDinamico[] => [d.campoPrincipal, ...d.campos];

/** A chave é um dos campos (ex.: UF do Estado): sem o campo Código só de leitura e sem a coluna Id. */
export const chaveEhCampo = (d: IDescricaoCadastroDinamico): boolean => todosOsCampos(d).some((c) => c.campo === d.campoId);

/** Novo registro: textos vazios, booleanos desmarcados, Ativo marcado (construtor do legado). */
export function valoresIniciais(d: IDescricaoCadastroDinamico): RegistroDinamico {
  const r: RegistroDinamico = { [d.campoId]: null };
  for (const c of todosOsCampos(d)) r[c.campo] = c.tipo === 'booleano' ? false : '';
  if (d.temAtivo) r.ativo = true;
  return r;
}

/** O campo pode ser editado no modo (somenteInclusao → só na inclusão; ver/excluir → nenhum). */
export function editavel(c: ICampoDinamico, modo: CadastroModalMode): boolean {
  if (modo === 'view' || modo === 'delete') return false;
  return !c.somenteInclusao || modo === 'insert';
}

/** Troca o valor de um campo: maiúsculas, depois a regra própria do cadastro (aoAlterar). */
export function alterarCampo(
  d: IDescricaoCadastroDinamico,
  registro: RegistroDinamico,
  campo: string,
  valor: any,
  modo: CadastroModalMode,
): RegistroDinamico {
  const def = todosOsCampos(d).find((c) => c.campo === campo);
  const v = def?.maiusculas && typeof valor === 'string' ? valor.toUpperCase() : valor;
  const novo = { ...registro, [campo]: v };
  return d.aoAlterar ? d.aoAlterar(campo, v, novo, modo) : novo;
}

/** Obrigatório e tamanho de cada campo, na ordem, e depois as regras próprias. */
export function validarRegistro(d: IDescricaoCadastroDinamico, registro: RegistroDinamico, modo: CadastroModalMode): string[] {
  const mensagens: string[] = [];
  for (const c of todosOsCampos(d)) {
    if (c.tipo !== 'texto' || !editavel(c, modo)) continue;
    const v = String(registro[c.campo] ?? '');
    if (c.obrigatorio && !v.trim()) mensagens.push(MSG.obrigatorio(c.titulo));
    else if (c.tamanho && v.length > c.tamanho) mensagens.push(MSG.tamanho(c.titulo, c.tamanho));
  }
  return [...mensagens, ...(d.validar?.(registro, modo) ?? [])];
}

/** DTO de gravação: só os campos da descrição e o Ativo (texto vazio de campo opcional vai como null). */
export function paraBackend(d: IDescricaoCadastroDinamico, registro: RegistroDinamico): RegistroDinamico {
  const dto: RegistroDinamico = {};
  for (const c of todosOsCampos(d)) {
    const v = registro[c.campo];
    dto[c.campo] = c.tipo === 'booleano' ? Boolean(v) : v == null || (String(v) === '' && !c.obrigatorio) ? null : String(v);
  }
  if (d.temAtivo) dto.ativo = Boolean(registro.ativo);
  return dto;
}

/** Registro da API para o formulário: nulos viram texto vazio. */
export function doBackend(d: IDescricaoCadastroDinamico, b: any): RegistroDinamico {
  const r = valoresIniciais(d);
  if (!b) return r;
  r[d.campoId] = b[d.campoId] ?? null;
  for (const c of todosOsCampos(d)) r[c.campo] = c.tipo === 'booleano' ? Boolean(b[c.campo]) : (b[c.campo] ?? '');
  if (d.temAtivo) r.ativo = b.ativo ?? true;
  return r;
}
