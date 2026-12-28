import { isValidCPF, isValidCNPJ } from './schema';

// Legado VerificaEntidade.EmitirMsgCpfCnpjInvalido (ao sair do campo CPF/CNPJ). A obrigatoriedade
// (parâmetro CpfCnpjObrigatorio) é só do servidor, como no legado.
export const MSG_CPF_CNPJ_INVALIDO = 'CPF/CNPJ é inválido. Deseja aceitar assim mesmo ? ';

/**
 * Devolve true quando o campo deve ser limpo. Número válido ou vazio: mantém. Parâmetro
 * AceitaCnpjCpfInvalido desligado: mantém, e o servidor recusa ao gravar. Ligado: pergunta; se o
 * usuário não aceitar, limpa.
 */
export function deveLimparCpfCnpj(valor: string, aceitaInvalido: boolean, confirmar: (pergunta: string) => boolean): boolean {
  const digitos = (valor ?? '').replace(/\D/g, '');
  if (!digitos) return false;
  const valido = digitos.length > 11 ? isValidCNPJ(digitos) : isValidCPF(digitos);
  if (valido) return false;
  if (!aceitaInvalido) return false;
  return !confirmar(MSG_CPF_CNPJ_INVALIDO);
}
