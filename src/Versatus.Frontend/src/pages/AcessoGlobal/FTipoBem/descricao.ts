import type { IDescricaoCadastroDinamico } from '../../../components/crud/CadastroDinamico';

// Tipo bem — docs/spec_cadastros_cliente_grade.md v1.0 (Regra 22, CG-D1). Rotina 161 → '/acesso-global/itipobem'
// (MenuService.FormatRota). Legado: TipoBem.cs (FormGrade("Tipo bem"); FormGrade(0, "Descrição", true)); tamanho do banco.

export const DESCRICAO_TIPO_BEM: IDescricaoCadastroDinamico = {
  titulo: 'Tipo bem',
  api: '/api/TipoBem',
  campoId: 'idTipoBem',
  campoPrincipal: { campo: 'descricao', titulo: 'Descrição', tipo: 'texto', tamanho: 30, obrigatorio: true },
  campos: [],
  temAtivo: true,
};
