import type { IDescricaoCadastroDinamico } from '../../../components/crud/CadastroDinamico';
import { aoAlterarCidade, MSG_REGISTRO_SISTEMA } from './schema';

// Cidade — docs/spec_cadastro_cidade_bairro.md v1.0 (PX-20b, Regra 22). Rotina 12 (FCidade) → '/acesso-global/cidade'.
// Campos e títulos de FCidade.Designer.cs; tamanhos do banco (GLOCIDADE). País e UF com o Lookup (E1); trocar o país
// consulta o servidor (E3, OP-CI-01); registro do sistema só para o usuário master (E4, OP-CI-04).

export const DESCRICAO_CIDADE: IDescricaoCadastroDinamico = {
  titulo: 'Cidade',
  api: '/api/Cidade',
  campoId: 'idCidade',
  campoPrincipal: { campo: 'descricao', titulo: 'Descrição', tipo: 'texto', tamanho: 50, obrigatorio: true },
  campos: [
    { campo: 'idPais', titulo: 'País', tipo: 'fk', lookup: 'pais', obrigatorio: true, colunaLista: 'descricaoPais' },
    { campo: 'uf', titulo: 'UF', tipo: 'fk', lookup: 'estado', obrigatorio: true, largura: 80 },
    { campo: 'cep', titulo: 'CEP', tipo: 'texto', tamanho: 8 },
    { campo: 'codigoIBGE', titulo: 'Cód. IBGE', tipo: 'texto', tamanho: 7 },
  ],
  temAtivo: true,
  aoAlterar: (campo, valor, registro, modo) => aoAlterarCidade(campo, valor, registro, modo),
  campoPermiteAlterar: 'permiteAlterar',
  mensagemBloqueio: MSG_REGISTRO_SISTEMA,
};
