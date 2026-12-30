import type { IDescricaoCadastroDinamico } from '../../../components/crud/CadastroDinamico';

// Categoria — docs/spec_cadastro_categoria.md v1.0 (PX-31, Regra 22, CT-D1). Rotina 9 (FCategoria) →
// '/acesso-global/categoria' (MenuService.FormatRota). FormGrade de Categoria.cs: Descrição (0), Categoria pai (1) e
// Tipo (2); tamanho do banco (GLOCATEGORIA). As regras da árvore (VAL-CT-02..06) ficam no servidor.

export const DESCRICAO_CATEGORIA: IDescricaoCadastroDinamico = {
  titulo: 'Categoria',
  api: '/api/Categoria',
  campoId: 'idCategoria',
  campoPrincipal: { campo: 'descricao', titulo: 'Descrição', tipo: 'texto', tamanho: 20, obrigatorio: true }, // VAL-CT-01
  campos: [
    // E1 — Lookup da própria tabela, opcional; a lista mostra a descrição do pai.
    { campo: 'idCategoriaPai', titulo: 'Categoria pai', tipo: 'fk', lookup: 'categoria', colunaLista: 'descricaoPai' },
    // E5 + E7 — SinteticoAnalitico (GLOTIPOENUMERADO pai 32, Regra 19); travado fora da inclusão como no FCategoria
    // (CT-D2). Vazio na inclusão vale Analítica, como o construtor do legado (o servidor aplica).
    { campo: 'idSinteticoAnalitico', titulo: 'Tipo', tipo: 'enumerado', opcoesDoBanco: 32, somenteInclusao: true },
  ],
  temAtivo: true,
};
