using Versatus.GestaoFinanceira.Domain.DTOs;

namespace Versatus.GestaoFinanceira.Application.Services;

/// <summary>Estado da tela da transferência ↔ DTO (E5-T07b).</summary>
public static class TransferenciaDtoMapper
{
    public static EstadoTransferencia ParaEstado(EstadoTransferenciaDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);
        return new EstadoTransferencia(dto.Acao, dto.IdCaixaBancoOrigem, dto.IdOperacaoOrigem, dto.IdCaixaBancoDestino,
            dto.IdOperacaoDestino, dto.OrigemTravada, dto.DestinoTravada);
    }

    public static EstadoTransferenciaDto ParaDto(EstadoTransferencia e)
    {
        ArgumentNullException.ThrowIfNull(e);
        return new EstadoTransferenciaDto(e.Acao, e.IdCaixaBancoOrigem, e.IdOperacaoOrigem, e.IdCaixaBancoDestino, e.IdOperacaoDestino,
            e.OrigemTravada, e.DestinoTravada, e.Avisos);
    }

    public static PedidoTransferencia ParaPedido(TransferirDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);
        return new PedidoTransferencia(dto.Acao, dto.Data, dto.Valor, dto.IdCaixaBancoOrigem, dto.IdOperacaoOrigem, dto.IdCaixaBancoDestino,
            dto.IdOperacaoDestino, dto.Historico);
    }
}
