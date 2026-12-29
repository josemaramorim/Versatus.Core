import type { IDescricaoCadastroDinamico, RegistroDinamico } from '../../../components/crud/CadastroDinamico';

// Tipo específico de entidade — docs/spec_cadastro_tipo_especifico.md v1.0 (PX-23, Regra 22). Rotina 417
// (FTipoEspecificoEntidade) → '/acesso-global/tipoespecificoentidade'. Campos e títulos de
// FTipoEspecificoEntidade.Designer.cs; tamanhos do banco (GLOTIPOESPECIFICOENTIDADE).

/** EntidadeFisicaJuridica (GLOTIPOENUMERADO 1: 2 Física, 3 Jurídica — Regra 19). */
export const FISICA = 2;
export const JURIDICA = 3;

export const DESCRICAO_TIPO_ESPECIFICO: IDescricaoCadastroDinamico = {
  titulo: 'Tipo específico entidade',
  api: '/api/TipoEspecificoEntidade',
  campoId: 'idTipoEspecificoEntidade',
  campoPrincipal: { campo: 'descricao', titulo: 'Descrição', tipo: 'texto', tamanho: 100, obrigatorio: true }, // VAL-TE-01
  campos: [
    {
      campo: 'fisicaJuridica',
      titulo: 'Disponível pessoa',
      tipo: 'enumerado', // E5
      opcoes: [
        { valor: FISICA, rotulo: 'Física' },
        { valor: JURIDICA, rotulo: 'Jurídica' },
      ],
      obrigatorio: true, // VAL-TE-02 (TE-D2)
      largura: 150,
    },
    {
      campo: 'autoMarcarEntidadeFisicaJuridica',
      titulo: 'Sugerir física do tipo jurídica ?',
      tipo: 'booleano',
      visivel: (r: RegistroDinamico) => r.fisicaJuridica === FISICA, // E6 — OP-TE-04 (LigarControleFisicaJuridica)
      largura: 150,
    },
  ],
  temAtivo: true, // OP-TE-02: novo registro já ativo
  // OP-TE-03 (setter FisicaJuridica): Jurídica desmarca o "Sugerir". O servidor faz o mesmo.
  aoAlterar: (campo, valor, registro) =>
    campo === 'fisicaJuridica' && valor === JURIDICA ? { ...registro, autoMarcarEntidadeFisicaJuridica: false } : registro,
};
