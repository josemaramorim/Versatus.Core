import type { IDescricaoCadastroDinamico } from '../../../components/crud/CadastroDinamico';

// Rota — docs/spec_cadastros_cliente_grade.md v1.0 (Regra 22, CG-D1). Rotina 38 → '/acesso-global/irota'
// (MenuService.FormatRota). Legado: Rota.cs (FormGrade(1, "Descrição", true); por filial); tamanho do banco.

export const DESCRICAO_ROTA: IDescricaoCadastroDinamico = {
  titulo: 'Rota',
  api: '/api/Rota',
  campoId: 'idRota',
  campoPrincipal: { campo: 'descricao', titulo: 'Descrição', tipo: 'texto', tamanho: 50, obrigatorio: true },
  campos: [],
  temAtivo: true,
};
