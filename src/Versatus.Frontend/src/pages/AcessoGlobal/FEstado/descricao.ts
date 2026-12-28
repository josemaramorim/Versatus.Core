import type { IDescricaoCadastroDinamico } from '../../../components/crud/CadastroDinamico';
import { aoAlterarEstado } from './schema';

// Estado — docs/spec_cadastro_dinamico.md v1.0 (PX-20a, Regra 22). Rotina 15 (FEstado, tela fora do snapshot: montada
// pelo FormGrade de Estado.cs — CD-D1) → '/acesso-global/estado'. FormGrade de Estado.cs:192-330; tamanhos do banco
// (GLOESTADO). A chave é a UF: só na inclusão (VAL-ES-06), em maiúsculas (OP-ES-01).

export const DESCRICAO_ESTADO: IDescricaoCadastroDinamico = {
  titulo: 'Estado',
  api: '/api/Estado',
  campoId: 'uf',
  campoPrincipal: { campo: 'descricao', titulo: 'Descrição', tipo: 'texto', tamanho: 30, obrigatorio: true },
  campos: [
    { campo: 'uf', titulo: 'UF', tipo: 'texto', tamanho: 2, obrigatorio: true, somenteInclusao: true, maiusculas: true, largura: 80 },
    { campo: 'codigoIBGE', titulo: 'Cód. IBGE', tipo: 'texto', tamanho: 2, obrigatorio: true }, // VAL-ES-09
    { campo: 'exigeIdentificacaoTecnico', titulo: 'Exige identificação responsável técnico', tipo: 'booleano' },
    { campo: 'exigeRegistroSistema', titulo: 'Exige registro sistema', tipo: 'booleano' },
  ],
  temAtivo: true,
  aoAlterar: aoAlterarEstado,
};
