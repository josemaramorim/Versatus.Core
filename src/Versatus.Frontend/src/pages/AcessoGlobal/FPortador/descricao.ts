import type { IDescricaoCadastroDinamico } from '../../../components/crud/CadastroDinamico';

// Portador — docs/spec_cadastros_cliente_grade.md v1.0 (Regra 22, CG-D1). Rotina 39 → '/acesso-global/iportador'
// (MenuService.FormatRota). Legado: Portador.cs (coluna NOME, FormGrade(1, "Descrição", true); por filial); tamanho do banco.

export const DESCRICAO_PORTADOR: IDescricaoCadastroDinamico = {
  titulo: 'Portador',
  api: '/api/Portador',
  campoId: 'idPortador',
  campoPrincipal: { campo: 'nome', titulo: 'Descrição', tipo: 'texto', tamanho: 50, obrigatorio: true },
  campos: [],
  temAtivo: true,
};
