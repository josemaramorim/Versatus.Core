import type { IDescricaoCadastroDinamico } from '../../../components/crud/CadastroDinamico';

// Tipo de contato — docs/spec_cadastro_tipo_contato.md v1.0 (PX-21, Regra 22). Rotina 80 (CadastroDinamico,
// ITipoContato) → '/acesso-global/itipocontato' (MenuService.FormatRota). FormGrade de TipoContato.cs:132; tamanho do
// banco (GLOTIPOCONTATO). Título: resumo da classe ("Tipo de Contato", TipoContato.cs:14).

export const DESCRICAO_TIPO_CONTATO: IDescricaoCadastroDinamico = {
  titulo: 'Tipo de Contato',
  api: '/api/TipoContato',
  campoId: 'idTipoContato',
  campoPrincipal: { campo: 'descricao', titulo: 'Descrição', tipo: 'texto', tamanho: 30, obrigatorio: true }, // VAL-TC-01
  campos: [],
  temAtivo: true,
};
