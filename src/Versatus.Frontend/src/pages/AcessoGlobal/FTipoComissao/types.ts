// Tipo de comissão — docs/spec_ftipocomissao.md v1.0. Espelha TipoComissaoResponseDto / SalvarTipoComissaoDto.

/** Marcas de filtro da regra (TR-01), na ordem do ColunaGrade do legado, com o valor do enum RegraComissao (TR-03). */
export const FILTROS_REGRA = [
  { campo: 'usaComissionado', titulo: 'Comissionado', rotulo: 'Comissionado', valor: 2 },
  { campo: 'usaEstoque', titulo: 'Estoque', rotulo: 'Item estoque', valor: 4 },
  { campo: 'usaTabelaPreco', titulo: 'Tabela de preço', rotulo: 'Tabela preço', valor: 8 },
  { campo: 'usaGrupo', titulo: 'Grupo', rotulo: 'Grupo estoque', valor: 16 },
  { campo: 'usaEstado', titulo: 'Estado', rotulo: 'UF cliente', valor: 32 },
  { campo: 'usaQtde', titulo: 'Quantidade', rotulo: 'Intervalo quantidade vendida do item estoque', valor: 64 },
  { campo: 'usaValor', titulo: 'Valor', rotulo: 'Intervalo valor vendido do item estoque', valor: 128 },
  { campo: 'usaCondicaoPagamento', titulo: 'Condição de pagamento', rotulo: 'Condição pagamento', valor: 256 },
  { campo: 'usaAreaVenda', titulo: 'Área de venda', rotulo: 'Área venda do cliente', valor: 512 },
  { campo: 'usaTipoComissao', titulo: 'Tipo comissão', rotulo: 'Tipo comissão', valor: 1024 },
  { campo: 'usaDesconto', titulo: 'Desconto', rotulo: 'Intervalo desconto usado na venda do item estoque', valor: 2048 },
  { campo: 'usaAcrescimo', titulo: 'Acréscimo', rotulo: 'Intervalo acréscimo usado na venda do item estoque', valor: 4096 },
  { campo: 'usaLinha', titulo: 'Linha', rotulo: 'Linha item estoque', valor: 8192 },
  { campo: 'usaFabricante', titulo: 'Fabricante', rotulo: 'Fabricante item estoque', valor: 16384 },
] as const;

/** Marcas de aplicação (TR-01), com os textos do FTipoRegraComissao. */
export const APLICACAO_REGRA = [
  { campo: 'assumirPercentual', titulo: 'Assumir percentual',
    rotulo: 'Assumir % comissão informado na regra, ignorando o(s) % anterior(es)' },
  { campo: 'utilizaPercentualPadrao', titulo: 'Percentual padrão',
    rotulo: 'Assumir % comissão cadastrado no comissionado, ignorando o(s) % anterior(es)' },
  { campo: 'sairRegraComissao', titulo: 'Sair da regra',
    rotulo: 'Após aplicado esta regra encerrar a busca de outras regras' },
] as const;

export type CampoFiltro = (typeof FILTROS_REGRA)[number]['campo'];
export type CampoAplicacao = (typeof APLICACAO_REGRA)[number]['campo'];

export type IRegraComissao = {
  idTipoComissaoRegra: number;
  prioridade: number;
  valorBinario: number;
} & Record<CampoFiltro | CampoAplicacao, boolean>;

export interface ITipoComissaoForm {
  idTipoComissao: number;
  descricao: string;
  ativo: boolean;
  percentualVenda: number;
  percentualRecebimento: number;
  /** TC-D2: escondido na tela, mas vai na gravação e entra na soma. */
  percentualPedido: number;
  usuarioInclusao: string | null;
  dataInclusao: string | null;
  horaInclusao: string | null;
  usuarioAlteracao: string | null;
  dataAlteracao: string | null;
  horaAlteracao: string | null;
  regras: IRegraComissao[];
}

export const regraVazia = (): IRegraComissao => ({
  idTipoComissaoRegra: 0,
  prioridade: 0,
  valorBinario: 0,
  ...(Object.fromEntries([...FILTROS_REGRA, ...APLICACAO_REGRA].map((m) => [m.campo, false])) as Record<
    CampoFiltro | CampoAplicacao,
    boolean
  >),
});

/** TC-01: novo = ativo e 100% na venda. */
export const defaultValues: ITipoComissaoForm = {
  idTipoComissao: 0,
  descricao: '',
  ativo: true,
  percentualVenda: 100,
  percentualRecebimento: 0,
  percentualPedido: 0,
  usuarioInclusao: null,
  dataInclusao: null,
  horaInclusao: null,
  usuarioAlteracao: null,
  dataAlteracao: null,
  horaAlteracao: null,
  regras: [],
};
