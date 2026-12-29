import type { IDescricaoCadastroDinamico, RegistroDinamico } from '../../../components/crud/CadastroDinamico';

// Natureza jurídica — docs/spec_cadastro_natureza_grau.md v1.0 (PX-24, Regra 22). Rotina 16 → '/acesso-global/naturezajuridica'.
// Campos do FormGrade do snapshot (Descrição, Tipo natureza) mais o que o banco de dev mostra da versão nova do legado
// (Classificação e Ente governamental — NJ-D1, a conferir no RV quando a versão nova aparecer).

/** GLOTIPOENUMERADO: pai do IndicadorNaturezaJuridica e do tipo de ente governamental (Regra 19, listas do banco). */
export const PAI_TIPO_NATUREZA = 920;
export const PAI_TIPO_ENTE = 2041;
/** IndicadorNaturezaJuridica "Entidade governamental": só ele tem ente (NJ-D1). */
export const ENTIDADE_GOVERNAMENTAL = 2046;

export const DESCRICAO_NATUREZA_JURIDICA: IDescricaoCadastroDinamico = {
  titulo: 'Natureza jurídica',
  api: '/api/NaturezaJuridica',
  campoId: 'idNaturezaJuridica',
  campoPrincipal: { campo: 'descricao', titulo: 'Descrição', tipo: 'texto', tamanho: 100, obrigatorio: true }, // VAL-NJ-01
  campos: [
    { campo: 'classificacao', titulo: 'Classificação', tipo: 'texto', tamanho: 5, largura: 110 },
    { campo: 'tipoNaturezaJuridica', titulo: 'Tipo natureza', tipo: 'enumerado', opcoesDoBanco: PAI_TIPO_NATUREZA, obrigatorio: true, largura: 200 }, // VAL-NJ-02 (E7)
    {
      campo: 'idTipoEnteGovernamental',
      titulo: 'Tipo ente governamental',
      tipo: 'enumerado',
      opcoesDoBanco: PAI_TIPO_ENTE, // E7
      obrigatorio: true, // VAL-NJ-03
      visivel: (r: RegistroDinamico) => r.tipoNaturezaJuridica === ENTIDADE_GOVERNAMENTAL, // E6 — NJ-D1
      largura: 170,
    },
  ],
  temAtivo: true,
  // NJ-D1: fora de "Entidade governamental" o ente fica vazio. O servidor faz o mesmo.
  aoAlterar: (campo, valor, registro) =>
    campo === 'tipoNaturezaJuridica' && valor !== ENTIDADE_GOVERNAMENTAL ? { ...registro, idTipoEnteGovernamental: null } : registro,
};
