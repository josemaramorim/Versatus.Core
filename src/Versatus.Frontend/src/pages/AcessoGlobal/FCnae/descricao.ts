import type { IDescricaoCadastroDinamico } from '../../../components/crud/CadastroDinamico';

// CNAE — docs/spec_cadastro_cnae.md v1.0 (PX-22, Regra 22). Rotina 14 (FCnae) → '/acesso-global/cnae'. Campos e títulos
// de FCnae.Designer.cs (Descrição do FBaseCadastro, Classificação, Ativo); lista na ordem da vwlCnae; tamanhos do banco
// (GLOCNAE). As regras da classificação (VAL-CN-03/04) são do servidor (Cnae.Validate).

export const DESCRICAO_CNAE: IDescricaoCadastroDinamico = {
  titulo: 'CNAE',
  api: '/api/Cnae',
  campoId: 'idCnae',
  campoPrincipal: { campo: 'descricao', titulo: 'Descrição', tipo: 'texto', tamanho: 200, obrigatorio: true }, // VAL-CN-01
  campos: [{ campo: 'classificacao', titulo: 'Classificação', tipo: 'texto', tamanho: 9, obrigatorio: true, largura: 130 }], // VAL-CN-02
  temAtivo: true, // OP-CN-02: novo registro já ativo
};
