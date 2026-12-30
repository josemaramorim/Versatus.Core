import type { CadastroModalMode } from '../../../types/cadastro';
import type { ICampoDinamico, IDescricaoCadastroDinamico, RegistroDinamico } from './tipos';

// Regras genéricas do cadastro em grade — docs/spec_cadastro_dinamico.md §2/§4, sem renderização para poderem ser
// testadas (logica.test.ts). Os textos são os mesmos do servidor (CadastroRegras.cs).

export const MSG = {
  obrigatorio: (titulo: string) => `O campo ${titulo} é obrigatório`, // ControleErro do legado, sem ponto
  tamanho: (titulo: string, tamanho: number) => `O campo ${titulo} deve ter no máximo ${tamanho} caracteres.`, // VAL-CD-01
  bloqueio: 'Este registro não pode ser alterado.', // padrão da trava (E4) quando a descrição não traz a sua
} as const;

/** E4 — o registro está travado (o DTO diz que este usuário não pode alterá-lo). Só vale para registro gravado. */
export function bloqueado(d: IDescricaoCadastroDinamico, registro: RegistroDinamico | null | undefined): boolean {
  if (!d.campoPermiteAlterar || !registro) return false;
  return registro[d.campoId] != null && registro[d.campoId] !== '' && registro[d.campoPermiteAlterar] === false;
}

/** Mensagem da trava (E4). */
export const mensagemBloqueio = (d: IDescricaoCadastroDinamico): string => d.mensagemBloqueio ?? MSG.bloqueio;

/** Modo em que o formulário funciona: registro travado em alteração → só ver (E4). */
export function modoEfetivo(d: IDescricaoCadastroDinamico, registro: RegistroDinamico, modo: CadastroModalMode): CadastroModalMode {
  return modo === 'edit' && bloqueado(d, registro) ? 'view' : modo;
}

const vazio = (v: any): boolean => v == null || String(v).trim() === '';

export const todosOsCampos = (d: IDescricaoCadastroDinamico): ICampoDinamico[] => [d.campoPrincipal, ...d.campos];

/** E7 — preenche as `opcoes` dos campos com `opcoesDoBanco` com as listas carregadas (value/label da API). */
export function comOpcoesDoBanco(
  d: IDescricaoCadastroDinamico,
  listas: Record<number, { value: number; label: string }[]>,
): IDescricaoCadastroDinamico {
  const preencher = (c: ICampoDinamico): ICampoDinamico =>
    c.opcoesDoBanco == null ? c : { ...c, opcoes: (listas[c.opcoesDoBanco] ?? []).map((o) => ({ valor: o.value, rotulo: o.label })) };
  return { ...d, campoPrincipal: preencher(d.campoPrincipal), campos: d.campos.map(preencher) };
}

/** idPai das listas do banco que a descrição usa (E7). */
export const listasDoBanco = (d: IDescricaoCadastroDinamico): number[] =>
  [...new Set(todosOsCampos(d).map((c) => c.opcoesDoBanco).filter((x): x is number => x != null))];

/** E8 — texto digitado num campo `inteiro`: só os dígitos. */
export const soDigitos = (v: any): string => String(v ?? '').replace(/\D/g, '');

/** E6 — o campo aparece com este registro (sem `visivel`, sempre). */
export const visivelNo = (c: ICampoDinamico, registro: RegistroDinamico): boolean => !c.visivel || c.visivel(registro);

/** E5 — rótulo da opção gravada (vazio se não for uma das opções). */
export const rotuloOpcao = (c: ICampoDinamico, valor: any): string =>
  c.opcoes?.find((o) => String(o.valor) === String(valor ?? ''))?.rotulo ?? '';

const semValor = (c: ICampoDinamico): boolean => c.tipo === 'fk' || c.tipo === 'enumerado';

/** E9 — valores marcados de um `listaEnumerado`: só os que são opções, sem repetir, na ordem das opções. */
export function valoresDaLista(c: ICampoDinamico, valor: any): (number | string)[] {
  const marcados = new Set((Array.isArray(valor) ? valor : []).map((v) => String(v)));
  return (c.opcoes ?? []).filter((o) => marcados.has(String(o.valor))).map((o) => o.valor);
}

/** E9 — rótulos dos valores marcados (para a lista). */
export const rotulosDaLista = (c: ICampoDinamico, valor: any): string =>
  valoresDaLista(c, valor).map((v) => rotuloOpcao(c, v)).join(', ');

/** A chave é um dos campos (ex.: UF do Estado): sem o campo Código só de leitura e sem a coluna Id. */
export const chaveEhCampo = (d: IDescricaoCadastroDinamico): boolean => todosOsCampos(d).some((c) => c.campo === d.campoId);

/** Novo registro: textos vazios, booleanos desmarcados, Ativo marcado (construtor do legado). */
export function valoresIniciais(d: IDescricaoCadastroDinamico): RegistroDinamico {
  const r: RegistroDinamico = { [d.campoId]: null };
  for (const c of todosOsCampos(d))
    r[c.campo] = c.tipo === 'booleano' ? false : c.tipo === 'inteiro' ? 0 : c.tipo === 'listaEnumerado' ? [] : semValor(c) ? null : '';
  if (d.temAtivo) r.ativo = true;
  return r;
}

/** O campo pode ser editado no modo (somenteInclusao → só na inclusão; ver/excluir → nenhum). */
export function editavel(c: ICampoDinamico, modo: CadastroModalMode): boolean {
  if (modo === 'view' || modo === 'delete' || c.somenteLeitura) return false;
  return !c.somenteInclusao || modo === 'insert';
}

/** Só troca o valor (com maiúsculas), sem a regra própria: o que a tela mostra enquanto a regra assíncrona roda. */
export function aplicarValor(d: IDescricaoCadastroDinamico, registro: RegistroDinamico, campo: string, valor: any): RegistroDinamico {
  const def = todosOsCampos(d).find((c) => c.campo === campo);
  const v =
    def?.tipo === 'inteiro' ? soDigitos(valor) : def?.maiusculas && typeof valor === 'string' ? valor.toUpperCase() : valor;
  return { ...registro, [campo]: v };
}

/** Troca o valor de um campo: maiúsculas, depois a regra própria do cadastro (aoAlterar, que pode ser assíncrona — E3). */
export function alterarCampo(
  d: IDescricaoCadastroDinamico,
  registro: RegistroDinamico,
  campo: string,
  valor: any,
  modo: CadastroModalMode,
): RegistroDinamico | Promise<RegistroDinamico> {
  const novo = aplicarValor(d, registro, campo, valor);
  return d.aoAlterar ? d.aoAlterar(campo, novo[campo], novo, modo) : novo;
}

/** Trava (E4); depois obrigatório e tamanho de cada campo, na ordem; depois as regras próprias. */
export function validarRegistro(d: IDescricaoCadastroDinamico, registro: RegistroDinamico, modo: CadastroModalMode): string[] {
  if (modo === 'edit' && bloqueado(d, registro)) return [mensagemBloqueio(d)];
  const mensagens: string[] = [];
  for (const c of todosOsCampos(d)) {
    if (c.tipo === 'booleano' || !editavel(c, modo) || !visivelNo(c, registro)) continue;
    if (c.tipo === 'enumerado') {
      // Valor que não é uma das opções vale como vazio (Regra 19: nunca gravar código fora do enum).
      if (c.obrigatorio && !rotuloOpcao(c, registro[c.campo])) mensagens.push(MSG.obrigatorio(c.titulo));
      continue;
    }
    if (c.tipo === 'listaEnumerado') {
      if (c.obrigatorio && valoresDaLista(c, registro[c.campo]).length === 0) mensagens.push(MSG.obrigatorio(c.titulo));
      continue;
    }
    if (c.tipo === 'fk' || c.tipo === 'inteiro') {
      if (c.obrigatorio && vazio(registro[c.campo])) mensagens.push(MSG.obrigatorio(c.titulo));
      continue;
    }
    const v = String(registro[c.campo] ?? '');
    if (c.obrigatorio && !v.trim()) mensagens.push(MSG.obrigatorio(c.titulo));
    else if (c.tamanho && v.length > c.tamanho) mensagens.push(MSG.tamanho(c.titulo, c.tamanho));
  }
  return [...mensagens, ...(d.validar?.(registro, modo) ?? [])];
}

/**
 * DTO de gravação: só os campos da descrição e o Ativo (texto vazio de campo opcional vai como null). Campo só de
 * leitura (E2) não vai; FK vai com a chave como está (número ou texto) ou null.
 */
export function paraBackend(d: IDescricaoCadastroDinamico, registro: RegistroDinamico): RegistroDinamico {
  const dto: RegistroDinamico = {};
  for (const c of todosOsCampos(d)) {
    if (c.somenteLeitura) continue;
    const v = registro[c.campo];
    if (semValor(c)) {
      dto[c.campo] = vazio(v) ? null : v;
      continue;
    }
    if (c.tipo === 'inteiro') {
      dto[c.campo] = vazio(v) ? 0 : Number(v); // E8: o legado guarda int, 0 quando vazio
      continue;
    }
    if (c.tipo === 'listaEnumerado') {
      dto[c.campo] = valoresDaLista(c, v); // E9: só opções, sem repetir (o servidor confere de novo — Regra 19)
      continue;
    }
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
  for (const c of todosOsCampos(d))
    r[c.campo] =
      c.tipo === 'booleano'
        ? Boolean(b[c.campo])
        : c.tipo === 'inteiro'
          ? (b[c.campo] ?? 0)
          : c.tipo === 'listaEnumerado'
            ? (Array.isArray(b[c.campo]) ? [...b[c.campo]] : [])
            : semValor(c)
              ? (b[c.campo] ?? null)
              : (b[c.campo] ?? '');
  if (d.temAtivo) r.ativo = b.ativo ?? true;
  if (d.campoPermiteAlterar) r[d.campoPermiteAlterar] = b[d.campoPermiteAlterar] !== false;
  for (const c of todosOsCampos(d)) if (c.colunaLista) r[c.colunaLista] = b[c.colunaLista] ?? '';
  return r;
}
