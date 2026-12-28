// spec_entidade_parametros EP-06 — DescontoAcrescimoCondicaoPagto (booleano, nível Filial), legado
// FCondicaoPagamento.EmitirAviso: com o parâmetro desligado, marcar "Recebe acréscimo" ou "Recebe desconto" avisa.
const SUFIXO = ", é aconselhável ser configurado o parâmetro que o\r\ndesconto/acréscimo automático é definido pela condição de pagamento.";
export const MSG_RECEBE_ACRESCIMO = "Ao MARCAR a opção 'Recebe acréscimo'" + SUFIXO;
export const MSG_RECEBE_DESCONTO = "Ao MARCAR a opção 'Recebe desconto'" + SUFIXO;

export function avisoDescontoAcrescimo(parametroLigado: boolean, recebeAcrescimo: boolean, recebeDesconto: boolean): string | null {
  if (parametroLigado) return null;
  const avisos = [recebeAcrescimo ? MSG_RECEBE_ACRESCIMO : null, recebeDesconto ? MSG_RECEBE_DESCONTO : null].filter(Boolean);
  return avisos.length ? avisos.join('\r\n') : null;
}
