using Versatus.GestaoFinanceira.Domain.Movimentos;

namespace Versatus.GestaoFinanceira.Domain.DTOs;

// Transferência entre contas (E5-T07b) — contracts/movimento.md §Transferência entre contas.

/// <summary>
/// O estado da tela da transferência: a ação, as contas e as operações dos dois lados e as travas dos campos. Avisos são
/// as mensagens das sugestões recusadas (o campo fica vazio), só na resposta.
/// </summary>
public sealed record EstadoTransferenciaDto(
    AcaoTransferencia Acao,
    int? IdCaixaBancoOrigem = null,
    int? IdOperacaoOrigem = null,
    int? IdCaixaBancoDestino = null,
    int? IdOperacaoDestino = null,
    bool OrigemTravada = false,
    bool DestinoTravada = false,
    IReadOnlyList<string>? Avisos = null);

/// <summary>Executar a ação (ExecutarTransferencia): valida ação, data e valor e devolve as contas e operações padrão.</summary>
public sealed record ExecutarTransferenciaDto(AcaoTransferencia? Acao, DateTime? Data, decimal Valor);

/// <summary>Troca de uma conta ou operação na tela (Id nulo = campo limpo).</summary>
public sealed record EdicaoTransferenciaDto(EstadoTransferenciaDto Estado, int? Id);

/// <summary>A transferência (OP-E5-39): os dois movimentos numa transação.</summary>
/// <param name="ConfirmarSaldo">A tela já confirmou o valor acima do saldo do período (VAL-E5-26).</param>
/// <param name="RateioInformado">O pedido traz rateio (porta pendente do MOD-02: recusado).</param>
public sealed record TransferirDto(
    AcaoTransferencia? Acao,
    DateTime? Data,
    decimal Valor,
    int IdCaixaBancoOrigem,
    int IdOperacaoOrigem,
    int IdCaixaBancoDestino,
    int IdOperacaoDestino,
    string? Historico,
    string? Documento = null,
    bool ConfirmarSaldo = false,
    bool RateioInformado = false);

/// <summary>Os dois movimentos gravados.</summary>
public sealed record TransferenciaRealizadaDto(MovimentoDto Origem, MovimentoDto Destino);
