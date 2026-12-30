import type { IDescricaoCadastroDinamico } from '../../../components/crud/CadastroDinamico';

// Conceito do cliente — docs/spec_cadastros_cliente_grade.md v1.0 (Regra 22, CG-D1). Rotina 40 → '/acesso-global/clienteconceito'
// (MenuService.FormatRota). Legado: ClienteConceito.cs (FormGrade(1, "Descrição", true)) e a tela FClienteConceito; tamanho do banco.

export const DESCRICAO_CLIENTE_CONCEITO: IDescricaoCadastroDinamico = {
  titulo: 'Conceito do cliente',
  api: '/api/ClienteConceito',
  campoId: 'idClienteConceito',
  campoPrincipal: { campo: 'descricao', titulo: 'Descrição', tipo: 'texto', tamanho: 30, obrigatorio: true },
  campos: [
    // E9 — grade dos tipos de forma de pagamento (FClienteConceito; ClienteConceitoFormaPagamento.cs, ColunaGrade(0)).
    // Regra 19: a lista vem do GLOTIPOENUMERADO (FormaPagtoTipo, pai 121).
    { campo: 'tiposFormaPagamento', titulo: 'Tipo forma pagamento', tipo: 'listaEnumerado', opcoesDoBanco: 121 },
  ],
  temAtivo: true,
};
