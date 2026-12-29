import type { CadastroModalMode } from '../../../types/cadastro';
import type { RegistroDinamico } from '../../../components/crud/CadastroDinamico';

// Regras de tela do Estado — docs/spec_cadastro_dinamico.md §4 (setters de Estado.cs). O servidor (EstadoService)
// repete todas e confere as que não estão aqui (VAL-ES-01..05, 07..09).

/**
 * OP-ES-02 — setter ExigeIdentificacaoTecnico (Estado.cs:311-325): desmarcar desmarca "Exige registro sistema".
 * OP-ES-03 — SetInfoEstado (AtualizacaoDinamica de Descricao): na inclusão, "EXTERIOR" (qualquer caixa) preenche
 * descrição EXTERIOR, UF EX e Cód. IBGE 99.
 */
export function aoAlterarEstado(campo: string, valor: any, registro: RegistroDinamico, modo: CadastroModalMode): RegistroDinamico {
  if (campo === 'exigeIdentificacaoTecnico' && !valor) return { ...registro, exigeRegistroSistema: false };
  if (campo === 'descricao' && modo === 'insert' && String(valor ?? '').toUpperCase() === 'EXTERIOR')
    return { ...registro, descricao: 'EXTERIOR', uf: 'EX', codigoIBGE: '99' };
  return registro;
}
