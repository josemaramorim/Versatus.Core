import type { IDescricaoCadastroDinamico } from '../../../components/crud/CadastroDinamico';
import { MSG_REGISTRO_SISTEMA } from '../FCidade/schema';
import { aoAlterarBairro } from './schema';

// Bairro — docs/spec_cadastro_cidade_bairro.md v1.0 (PX-20b, Regra 22). Rotina 8 (FBairro) → '/acesso-global/bairro'.
// Campos e títulos de FBairro.Designer.cs; tamanhos do banco (GLOBAIRRO). Cidade com o Lookup (E1); UF só mostrada
// (E2), atualizada ao trocar a cidade (E3, OP-BA-02); registro do sistema só para o usuário master (E4, OP-BA-03).

export const DESCRICAO_BAIRRO: IDescricaoCadastroDinamico = {
  titulo: 'Bairro',
  api: '/api/Bairro',
  campoId: 'idBairro',
  campoPrincipal: { campo: 'descricao', titulo: 'Descrição', tipo: 'texto', tamanho: 100, obrigatorio: true },
  campos: [
    { campo: 'idCidade', titulo: 'Cidade', tipo: 'fk', lookup: 'cidade', obrigatorio: true, colunaLista: 'descricaoCidade' },
    { campo: 'uf', titulo: 'UF', tipo: 'texto', tamanho: 2, somenteLeitura: true, largura: 80 },
  ],
  temAtivo: true,
  aoAlterar: (campo, valor, registro, modo) => aoAlterarBairro(campo, valor, registro, modo),
  campoPermiteAlterar: 'permiteAlterar',
  mensagemBloqueio: MSG_REGISTRO_SISTEMA,
};
