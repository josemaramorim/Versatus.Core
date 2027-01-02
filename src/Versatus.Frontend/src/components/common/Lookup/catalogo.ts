import { buildApiEndpoint, getApiHeaders } from '../../../config/api';
import type { BuscaLookup, ICadastroLookup, IEntradaLookup, IItemLookup } from './tipos';

// Catálogo das FKs — docs/spec_componente_lookup.md §3 (Regra 20). Uma linha por tipo: a busca padrão e, quando a FK
// tem cadastro no sistema novo, a tela que o botão Info abre. FK sem cadastro: `pendencia` (lista PX/RV do tasks.md).

const LK = '/api/financeiro/lookups';

/** Busca por id exato (`GET {rota}/{id}`): resolve a descrição do valor carregado. */
const porId = async (rota: string, texto: string, campoId: string, campoDescricao: string): Promise<IItemLookup[]> => {
  if (!/^\d+$/.test(texto.trim())) return [];
  const r = await fetch(buildApiEndpoint(`${rota}/${texto.trim()}`), { headers: getApiHeaders() }).catch(() => null);
  if (!r?.ok) return [];
  const item = await r.json();
  return item?.[campoId] ? [{ id: item[campoId], descricao: item[campoDescricao] ?? `#${item[campoId]}` }] : [];
};

/** Busca pela listagem paginada do cadastro + por id exato (o texto pode ser o código). */
export const buscaPaginada =
  (rota: string, campoId: string, campoDescricao: string, extra: Record<string, string> = {}, parametro = 'search'): BuscaLookup =>
  async (texto) => {
    const params = new URLSearchParams({ page: '1', limit: '20', ...extra, [parametro]: texto });
    const [r, exato] = await Promise.all([
      fetch(buildApiEndpoint(`${rota}/paginado?${params.toString()}`), { headers: getApiHeaders() }).catch(() => null),
      porId(rota, texto, campoId, campoDescricao),
    ]);
    const dados = r?.ok ? await r.json() : null;
    const lista: IItemLookup[] = (dados?.items ?? []).map((x: any) => ({ id: x[campoId], descricao: x[campoDescricao] }));
    return [...exato, ...lista.filter((x) => !exato.some((e) => e.id === x.id))];
  };

/** Lista inteira de uma rota (sem busca no servidor), filtrada pelo texto no cliente. */
export const buscaEmLista =
  (rota: string, campoId: string, campoDescricao: string): BuscaLookup =>
  async (texto) => {
    const r = await fetch(buildApiEndpoint(rota), { headers: getApiHeaders() }).catch(() => null);
    const dados: any[] = r?.ok ? await r.json() : [];
    const t = texto.trim().toLowerCase();
    return dados
      .map((x) => ({ id: x[campoId], descricao: String(x[campoDescricao] ?? '') }))
      .filter((x) => !t || String(x.id) === t || x.descricao.toLowerCase().includes(t));
  };

/**
 * Rota `{rota}/lookup?texto=` dos cadastros do Acesso Global (`CadastroLookupDto`: id em texto). `numerica`: a chave é
 * número (Cidade, Bairro); senão fica texto (UF do Estado — RV-49).
 */
export const buscaLookup =
  (rota: string, numerica = true): BuscaLookup =>
  async (texto) => {
    const r = await fetch(buildApiEndpoint(`${rota}/lookup?texto=${encodeURIComponent(texto)}`), { headers: getApiHeaders() }).catch(
      () => null,
    );
    const dados: any[] = r?.ok ? await r.json() : [];
    return dados.map((x) => ({ id: numerica ? Number(x.id) : String(x.id), descricao: String(x.descricao ?? '') }));
  };

/** Cadastro em grade (spec_cadastro_dinamico): a descrição monta a configuração e o formulário do botão Info. */
const cadastroDinamico = (rota: string, carregarDescricao: () => Promise<any>): ICadastroLookup => ({
  rota,
  carregar: async () => {
    const [original, cd] = await Promise.all([carregarDescricao(), import('../../crud/CadastroDinamico')]);
    const d = await cd.descricaoComListas(original); // E7
    return { config: new cd.CadastroDinamicoConfig(d), Form: cd.formDaDescricao(d) };
  },
});

const CADASTRO_CAIXA_BANCO: ICadastroLookup = {
  rota: '/financeiro/caixabanco',
  carregar: async () => {
    const [c, f] = await Promise.all([
      import('../../../pages/Financeiro/FCaixaBanco/CaixaBancoCadastroConfig'),
      import('../../../pages/Financeiro/FCaixaBanco'),
    ]);
    return { config: new c.CaixaBancoCadastroConfig(), Form: f.CaixaBancoFormView };
  },
};

export const CATALOGO_LOOKUP = {
  // ── Com cadastro no sistema novo (botão Info) ──
  tipoDocumento: {
    busca: `${LK}/tipos-documento`,
    cadastro: {
      rota: '/acesso-global/tipodocumento',
      carregar: async () => {
        const [c, f] = await Promise.all([
          import('../../../pages/AcessoGlobal/FTipoDocumento/TipoDocumentoCadastroConfig'),
          import('../../../pages/AcessoGlobal/FTipoDocumento/TipoDocumentoForm'),
        ]);
        return { config: new c.TipoDocumentoCadastroConfig(), Form: f.TipoDocumentoForm };
      },
    },
  },
  indiceEconomico: {
    busca: `${LK}/indices-economicos`,
    cadastro: {
      rota: '/acesso-global/indiceeconomico',
      carregar: async () => {
        const [c, f] = await Promise.all([
          import('../../../pages/AcessoGlobal/FIndiceEconomico/IndiceEconomicoCadastroConfig'),
          import('../../../pages/AcessoGlobal/FIndiceEconomico/IndiceEconomicoForm'),
        ]);
        return { config: new c.IndiceEconomicoCadastroConfig(), Form: f.IndiceEconomicoForm };
      },
    },
  },
  // spec_ftipocomissao TC-D8: ativos; o código exato acha também o inativo.
  tipoComissao: {
    busca: buscaLookup('/api/TipoComissao'),
    cadastro: {
      rota: '/acesso-global/tipocomissao',
      carregar: async () => {
        const [c, f] = await Promise.all([
          import('../../../pages/AcessoGlobal/FTipoComissao/TipoComissaoCadastroConfig'),
          import('../../../pages/AcessoGlobal/FTipoComissao/TipoComissaoForm'),
        ]);
        return { config: new c.TipoComissaoCadastroConfig(), Form: f.TipoComissaoForm };
      },
    },
  },
  historicoPadrao: {
    busca: buscaPaginada('/api/HistoricoPadrao', 'idHistoricoPadrao', 'descricao'),
    cadastro: {
      rota: '/acesso-global/historicopadrao',
      carregar: async () => {
        const [c, f] = await Promise.all([
          import('../../../pages/AcessoGlobal/FHistoricoPadrao/HistoricoPadraoCadastroConfig'),
          import('../../../pages/AcessoGlobal/FHistoricoPadrao/HistoricoPadraoForm'),
        ]);
        return { config: new c.HistoricoPadraoCadastroConfig(), Form: f.HistoricoPadraoForm };
      },
    },
  },
  condicaoPagamento: {
    busca: buscaPaginada('/api/CondicaoPagamento', 'idCondicaoPagamento', 'descricao'),
    cadastro: {
      rota: '/acesso-global/condicao-pagamento',
      carregar: async () => {
        const [c, f] = await Promise.all([
          import('../../../pages/AcessoGlobal/FCondicaoPagamento/CondicaoPagamentoCadastroConfig'),
          import('../../../pages/AcessoGlobal/FCondicaoPagamento'),
        ]);
        return { config: new c.CondicaoPagamentoCadastroConfig(), Form: f.CondicaoPagamentoFormView };
      },
    },
  },
  caixaBanco: {
    busca: buscaPaginada('/api/financeiro/caixa-banco', 'idCaixaBanco', 'descricao', {}, 'texto'),
    cadastro: CADASTRO_CAIXA_BANCO,
  },
  /** Conta bancária vinculada: é um caixa/banco (IDFINCAIXABANCO). */
  contaCorrente: { busca: `${LK}/contas-correntes`, cadastro: CADASTRO_CAIXA_BANCO },
  pais: {
    busca: buscaPaginada('/api/Pais', 'idPais', 'descricao'),
    cadastro: cadastroDinamico('/acesso-global/pais', async () => (await import('../../../pages/AcessoGlobal/FPais/descricao')).DESCRICAO_PAIS),
  },
  /** Chave texto: a UF (RV-49). */
  estado: {
    busca: buscaLookup('/api/Estado', false),
    cadastro: cadastroDinamico('/acesso-global/estado', async () => (await import('../../../pages/AcessoGlobal/FEstado/descricao')).DESCRICAO_ESTADO),
  },
  /** Descrição "{Cidade} - {UF}" (CB-D2). */
  cidade: {
    busca: buscaLookup('/api/Cidade'),
    cadastro: cadastroDinamico('/acesso-global/cidade', async () => (await import('../../../pages/AcessoGlobal/FCidade/descricao')).DESCRICAO_CIDADE),
  },
  bairro: {
    busca: buscaLookup('/api/Bairro'),
    cadastro: cadastroDinamico('/acesso-global/bairro', async () => (await import('../../../pages/AcessoGlobal/FBairro/descricao')).DESCRICAO_BAIRRO),
  },
  tipoLogradouro: {
    busca: buscaPaginada('/api/TipoLogradouro', 'idTipoLogradouro', 'descricao'),
    cadastro: cadastroDinamico(
      '/acesso-global/itipologradouro',
      async () => (await import('../../../pages/AcessoGlobal/FTipoLogradouro/descricao')).DESCRICAO_TIPO_LOGRADOURO,
    ),
  },
  tipoContato: {
    busca: buscaLookup('/api/TipoContato'),
    cadastro: cadastroDinamico(
      '/acesso-global/itipocontato',
      async () => (await import('../../../pages/AcessoGlobal/FTipoContato/descricao')).DESCRICAO_TIPO_CONTATO,
    ),
  },
  /** Descrição "{Classificação} - {Descrição}" (CN-D1). */
  cnae: {
    busca: buscaLookup('/api/Cnae'),
    cadastro: cadastroDinamico('/acesso-global/cnae', async () => (await import('../../../pages/AcessoGlobal/FCnae/descricao')).DESCRICAO_CNAE),
  },
  /** Descrição (TE-D4). A API aceita o filtro `fisicaJuridica`, que a Entidade usa no RV-39 (TE-D3). */
  tipoEspecificoEntidade: {
    busca: buscaLookup('/api/TipoEspecificoEntidade'),
    cadastro: cadastroDinamico(
      '/acesso-global/tipoespecificoentidade',
      async () => (await import('../../../pages/AcessoGlobal/FTipoEspecificoEntidade/descricao')).DESCRICAO_TIPO_ESPECIFICO,
    ),
  },
  naturezaJuridica: {
    busca: buscaLookup('/api/NaturezaJuridica'),
    cadastro: cadastroDinamico(
      '/acesso-global/naturezajuridica',
      async () => (await import('../../../pages/AcessoGlobal/FNaturezaJuridica/descricao')).DESCRICAO_NATUREZA_JURIDICA,
    ),
  },
  grauInstrucao: {
    busca: buscaLookup('/api/GrauInstrucao'),
    cadastro: cadastroDinamico(
      '/acesso-global/igrauinstrucao',
      async () => (await import('../../../pages/AcessoGlobal/FGrauInstrucao/descricao')).DESCRICAO_GRAU_INSTRUCAO,
    ),
  },
  categoria: {
    busca: buscaLookup('/api/Categoria'),
    cadastro: cadastroDinamico('/acesso-global/categoria', async () => (await import('../../../pages/AcessoGlobal/FCategoria/descricao')).DESCRICAO_CATEGORIA),
  },
  // Cadastros do papel Cliente (spec_cadastros_cliente_grade): Rota, Área de venda e Portador são da filial logada.
  clienteConceito: {
    busca: buscaLookup('/api/ClienteConceito'),
    cadastro: cadastroDinamico('/acesso-global/clienteconceito', async () => (await import('../../../pages/AcessoGlobal/FClienteConceito/descricao')).DESCRICAO_CLIENTE_CONCEITO),
  },
  tipoBem: {
    busca: buscaLookup('/api/TipoBem'),
    cadastro: cadastroDinamico('/acesso-global/itipobem', async () => (await import('../../../pages/AcessoGlobal/FTipoBem/descricao')).DESCRICAO_TIPO_BEM),
  },
  meioPublicidade: {
    busca: buscaLookup('/api/MeioPublicidade'),
    cadastro: cadastroDinamico('/acesso-global/imeiopublicidade', async () => (await import('../../../pages/AcessoGlobal/FMeioPublicidade/descricao')).DESCRICAO_MEIO_PUBLICIDADE),
  },
  areaVenda: {
    busca: buscaLookup('/api/AreaVenda'),
    cadastro: cadastroDinamico('/acesso-global/iareavenda', async () => (await import('../../../pages/AcessoGlobal/FAreaVenda/descricao')).DESCRICAO_AREA_VENDA),
  },
  rota: {
    busca: buscaLookup('/api/Rota'),
    cadastro: cadastroDinamico('/acesso-global/irota', async () => (await import('../../../pages/AcessoGlobal/FRota/descricao')).DESCRICAO_ROTA),
  },
  portador: {
    busca: buscaLookup('/api/Portador'),
    cadastro: cadastroDinamico('/acesso-global/iportador', async () => (await import('../../../pages/AcessoGlobal/FPortador/descricao')).DESCRICAO_PORTADOR),
  },
  entidade: {
    busca: buscaPaginada('/api/Entidade', 'idEntidade', 'nome'),
    cadastro: {
      rota: '/acesso-global/entidade',
      carregar: async () => {
        const [c, f] = await Promise.all([
          import('../../../pages/AcessoGlobal/FEntidade/EntidadeCadastroConfig'),
          import('../../../pages/AcessoGlobal/FEntidade'),
        ]);
        return { config: new c.EntidadeCadastroConfig(), Form: f.EntidadeFormView };
      },
    },
  },
  // Só clientes (FClienteSPC: IClienteConsulta) — spec_entidade_cliente_parte4. O Info abre a Entidade.
  cliente: {
    busca: buscaLookup('/api/Cliente'),
    cadastro: {
      rota: '/acesso-global/entidade',
      carregar: async () => {
        const [c, f] = await Promise.all([
          import('../../../pages/AcessoGlobal/FEntidade/EntidadeCadastroConfig'),
          import('../../../pages/AcessoGlobal/FEntidade'),
        ]);
        return { config: new c.EntidadeCadastroConfig(), Form: f.EntidadeFormView };
      },
    },
  },

  // Só representantes (FornecedorRepresentante: IRepresentanteConsulta) — spec_entidade_representante RP-D4. O Info abre a Entidade.
  representante: {
    busca: buscaLookup('/api/Representante'),
    cadastro: {
      rota: '/acesso-global/entidade',
      carregar: async () => {
        const [c, f] = await Promise.all([
          import('../../../pages/AcessoGlobal/FEntidade/EntidadeCadastroConfig'),
          import('../../../pages/AcessoGlobal/FEntidade'),
        ]);
        return { config: new c.EntidadeCadastroConfig(), Form: f.EntidadeFormView };
      },
    },
  },

  // spec_entidade_intermediador_agencia IA-D7: papel Agência migrado — botão Info abre a Entidade.
  agencia: {
    busca: `${LK}/agencias`,
    cadastro: {
      rota: '/acesso-global/entidade',
      carregar: async () => {
        const [c, f] = await Promise.all([
          import('../../../pages/AcessoGlobal/FEntidade/EntidadeCadastroConfig'),
          import('../../../pages/AcessoGlobal/FEntidade'),
        ]);
        return { config: new c.EntidadeCadastroConfig(), Form: f.EntidadeFormView };
      },
    },
  },

  // ── Sem cadastro no sistema novo (sem botão Info) ──
  operacao: { busca: `${LK}/operacoes`, pendencia: 'PX-03' },
  // spec_entidade_fornecedor_parte1 FN-D5: só a busca (GLOBANCO); a tela de Banco é a PX-12.
  banco: { busca: buscaLookup('/api/Banco'), pendencia: 'PX-12' },
  formaPagamento: { busca: buscaEmLista('/api/financeiro/formas-pagamento', 'idForma', 'nome'), pendencia: 'PX-04' },
  bandeira: { busca: `${LK}/bandeiras-cartao`, pendencia: 'PX-07' },
  usuario: { busca: `${LK}/usuarios`, pendencia: 'PX-10' },
  /** Empresa vem do login (PX-09): sem botão Info. */
  empresa: { busca: buscaEmLista('/api/Organizacao/empresas', 'idEmpresa', 'nome'), pendencia: 'PX-09' },
  /** Filial vem do login (PX-09): sem botão Info. Ativas de todas as empresas, como a vwFilial (spec_entidade_cliente_parte3 CL3-D3). */
  filial: { busca: buscaEmLista('/api/Organizacao/filiais/lookup', 'idFilial', 'nome'), pendencia: 'PX-09' },
  tributo: { busca: `${LK}/tributos`, pendencia: 'PX-13' },
  planoContabil: { busca: `${LK}/planos-contabeis`, pendencia: 'PX-14' },
  formaCobranca: { busca: buscaEmLista('/api/condicaopagamento/formas-cobranca', 'idFormaCobranca', 'descricao'), pendencia: 'PX-18' },
  grupoCondicao: {
    busca: buscaEmLista('/api/condicaopagamento/grupos', 'idGrupoCondicaoPagamento', 'descricao'),
    pendencia: 'PX-19',
  },
  itemFinanceiro: { busca: `${LK}/itens-financeiros`, pendencia: 'E5-T09b0c' },
  /** Papéis da entidade (tabelas próprias): o cadastro é o da Entidade, com o papel — F1b (RV-29). */
  instituicaoFinanceira: { busca: `${LK}/instituicoes-financeiras`, pendencia: 'RV-29' },
  // Papel Comissionado ainda não migrado: só busca, sem botão Info (spec_cadastros_cliente_grade CG-D2).
  comissionado: { busca: `${LK}/comissionados`, pendencia: 'PX-32' },
  // spec_entidade_cliente_parte1 CL-08: só os projetos analíticos e ativos da filial logada; cadastro no épico do rateio.
  projeto: { busca: buscaLookup('/api/Projeto'), pendencia: 'PX-08' },
} satisfies Record<string, IEntradaLookup>;

export type TipoLookup = keyof typeof CATALOGO_LOOKUP;
