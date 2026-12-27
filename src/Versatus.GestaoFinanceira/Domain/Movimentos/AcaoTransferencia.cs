namespace Versatus.GestaoFinanceira.Domain.Movimentos;

// Origem: geral/TipoEnumeradoObjeto.cs:1087 (AcaoTransferencia) — a ação escolhida na transferência entre contas
// (FTransferenciaContas). Não é coluna: só existe no pedido de transferência (E5-T04d1).
public enum AcaoTransferencia
{
    Deposito = 1,
    Saque = 2,
    Contas = 3,
    Caixas = 4,
    AplicacaoContaInvestimento = 5,
    ResgateContaInvestimento = 6,
    CaixaCofre = 7,
    CofreCaixa = 8,
}
