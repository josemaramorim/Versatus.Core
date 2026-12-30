import type { IDescricaoCadastroDinamico } from '../../../components/crud/CadastroDinamico';

// Área de venda — docs/spec_cadastros_cliente_grade.md v1.0 (Regra 22, CG-D1). Rotina 7 → '/acesso-global/iareavenda'
// (MenuService.FormatRota). Legado: AreaVenda.cs (FormGrade(0, "Descrição", true); por filial); tamanho do banco.

export const DESCRICAO_AREA_VENDA: IDescricaoCadastroDinamico = {
  titulo: 'Área de venda',
  api: '/api/AreaVenda',
  campoId: 'idAreaVenda',
  campoPrincipal: { campo: 'descricao', titulo: 'Descrição', tipo: 'texto', tamanho: 100, obrigatorio: true },
  campos: [
    // E1 — FormGrade(1, "Comissionado", typeof(IComissionadoConsulta)): só busca, sem botão Info (CG-D2, PX-32).
    { campo: 'idComissionado', titulo: 'Comissionado', tipo: 'fk', lookup: 'comissionado', colunaLista: 'nomeComissionado' },
  ],
  temAtivo: true,
};
