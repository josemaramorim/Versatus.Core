import type { IDescricaoCadastroDinamico } from '../../../components/crud/CadastroDinamico';

// Grau de instrução — docs/spec_cadastro_natureza_grau.md v1.0 (PX-25, Regra 22). Rotina 142 → '/acesso-global/igrauinstrucao'.
// Campos e títulos do FormGrade de Gestao.RH/GrauInstrucao.cs; tamanhos do banco (RHGRAUINSTRUCAO).

export const DESCRICAO_GRAU_INSTRUCAO: IDescricaoCadastroDinamico = {
  titulo: 'Grau de instrução',
  api: '/api/GrauInstrucao',
  campoId: 'idGrauInstrucao',
  campoPrincipal: { campo: 'descricao', titulo: 'Descrição', tipo: 'texto', tamanho: 50, obrigatorio: true }, // VAL-GI-01
  campos: [{ campo: 'codigoGrauInstrucao', titulo: 'Cód. grau inst.', tipo: 'inteiro', largura: 130 }], // E8 (int NOT NULL)
  temAtivo: true,
};
