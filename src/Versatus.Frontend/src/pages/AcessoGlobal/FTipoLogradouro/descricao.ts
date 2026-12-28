import type { IDescricaoCadastroDinamico } from '../../../components/crud/CadastroDinamico';

// Tipo de logradouro — docs/spec_cadastro_dinamico.md v1.0 (PX-20a, Regra 22). Rotina 19 (CadastroDinamico,
// ITipoLogradouro) → '/acesso-global/itipologradouro' (MenuService.FormatRota). FormGrade de TipoLogradouro.cs:16-150;
// tamanhos do banco (GLOTIPOLOGRADOURO).

export const DESCRICAO_TIPO_LOGRADOURO: IDescricaoCadastroDinamico = {
  titulo: 'Tipo de Logradouro',
  api: '/api/TipoLogradouro',
  campoId: 'idTipoLogradouro',
  campoPrincipal: { campo: 'descricao', titulo: 'Descrição', tipo: 'texto', tamanho: 30, obrigatorio: true }, // VAL-TL-01
  campos: [{ campo: 'abreviacao', titulo: 'Abreviação', tipo: 'texto', tamanho: 5 }],
  temAtivo: true,
};
