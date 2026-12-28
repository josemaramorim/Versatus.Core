import { getApiHeaders } from '../../config/api';
import type { BaseCadastroConfig } from '../../types/cadastro';

// Gravação de um registro de cadastro (POST na inclusão, PUT na alteração), usada pela tela de cadastro
// (useCrudListState) e pelo diálogo do botão Info do Lookup (docs/spec_componente_lookup.md §2).

export type ResultadoGravacao =
  | { ok: true; dados: any; id: any }
  | { ok: false; mensagem: string; cancelado?: boolean };

export async function persistirCadastro<T>(
  config: BaseCadastroConfig<T>,
  modo: 'insert' | 'edit',
  registro: T,
  confirmar: (pergunta: string) => boolean = (p) => window.confirm(p),
  avisar: (mensagem: string) => void = (m) => window.alert(m),
): Promise<ResultadoGravacao> {
  let processado = config.beforeSave(registro);
  const id = config.getRecordId(processado);
  const url = modo === 'edit' ? `${config.getApiEndpoint()}/${id}` : config.getApiEndpoint();
  const enviar = (r: T) =>
    fetch(url, {
      method: modo === 'edit' ? 'PUT' : 'POST',
      headers: getApiHeaders({ 'Content-Type': 'application/json' }),
      body: JSON.stringify(config.mapFormToBackend(r)),
    });

  let resposta = await enviar(processado);

  // Confirmação pedida pela API (ex.: VAL-E5-26): pergunta e, se o usuário confirmar, reenvia uma vez.
  if (!resposta.ok && resposta.status === 400) {
    const primeiroErro = await resposta.clone().json().catch(() => ({}));
    const confirmacao = config.getConfirmacaoAposErro(primeiroErro, processado);
    if (confirmacao) {
      if (!confirmar(confirmacao.pergunta)) return { ok: false, mensagem: '', cancelado: true };
      processado = confirmacao.registro;
      resposta = await enviar(processado);
    }
  }

  if (!resposta.ok) {
    const erro = await resposta.json().catch(() => ({}));
    const principal = erro.message || `Erro ao persistir ${config.getTitulo().toLowerCase()}.`;
    const tecnico = erro.error || '';
    return { ok: false, mensagem: tecnico ? `${principal}\n\n[Detalhe técnico para o suporte: ${tecnico}]` : principal };
  }

  const dados = await resposta.json().catch(() => null);
  // Aviso do servidor com a gravação feita (legado: mensagem exibida depois de gravar, sem impedir).
  const aviso = dados ? config.getAvisoAposGravar(dados) : null;
  if (aviso) avisar(aviso);
  const idGravado = (dados && config.getRecordId(config.mapBackendToForm(dados))) || id;
  return { ok: true, dados, id: idGravado };
}

/** Registro completo para abrir no formulário: detalhe próprio, `/completo/{id}` ou `/{id}` (como a tela de cadastro). */
export async function carregarCadastro<T>(config: BaseCadastroConfig<T>, id: any): Promise<T | null> {
  const tentar = async (url: string | null) => {
    if (!url) return null;
    const r = await fetch(url, { headers: getApiHeaders() }).catch(() => null);
    return r?.ok ? await r.json() : null;
  };
  const dados =
    (await tentar(config.getDetalheUrl(id))) ??
    (config.hasCompletoEndpoint ? await tentar(`${config.getApiEndpoint()}/completo/${id}`) : null) ??
    (await tentar(`${config.getApiEndpoint()}/${id}`));
  return dados ? config.mapBackendToForm(dados) : null;
}
