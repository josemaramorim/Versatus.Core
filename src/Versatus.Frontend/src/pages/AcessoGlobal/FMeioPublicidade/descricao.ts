import type { IDescricaoCadastroDinamico } from '../../../components/crud/CadastroDinamico';

// Meio de publicidade — docs/spec_cadastros_cliente_grade.md v1.0 (Regra 22, CG-D1). Rotina 41 → '/acesso-global/imeiopublicidade'
// (MenuService.FormatRota). Legado: MeioPublicidade.cs (FormGrade(1, "Descrição", true)); tamanho do banco.

export const DESCRICAO_MEIO_PUBLICIDADE: IDescricaoCadastroDinamico = {
  titulo: 'Meio de publicidade',
  api: '/api/MeioPublicidade',
  campoId: 'idMeioPublicidade',
  campoPrincipal: { campo: 'descricao', titulo: 'Descrição', tipo: 'texto', tamanho: 50, obrigatorio: true },
  campos: [],
  temAtivo: true,
};
