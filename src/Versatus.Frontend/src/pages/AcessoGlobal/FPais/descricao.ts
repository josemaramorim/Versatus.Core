import type { IDescricaoCadastroDinamico } from '../../../components/crud/CadastroDinamico';

// País — docs/spec_cadastro_dinamico.md v1.0 (PX-20a, Regra 22). Rotina 48 (FPais, tela fora do snapshot: montada pelo
// FormGrade de Pais.cs — CD-D1) → '/acesso-global/pais'. Títulos e ordem: FormGrade de Pais.cs:169-201; tamanhos do
// banco (GLOPAIS). As regras do BACEN (VAL-PA-02..04) ficam no servidor (PaisService).

export const DESCRICAO_PAIS: IDescricaoCadastroDinamico = {
  titulo: 'País',
  api: '/api/Pais',
  campoId: 'idPais',
  campoPrincipal: { campo: 'descricao', titulo: 'Descrição', tipo: 'texto', tamanho: 50, obrigatorio: true }, // VAL-PA-01
  campos: [
    { campo: 'abreviacao', titulo: 'Abreviação', tipo: 'texto', tamanho: 3 },
    { campo: 'codigoBACEN', titulo: 'Cód. Bacen', tipo: 'texto', tamanho: 4 },
  ],
  temAtivo: true,
};
