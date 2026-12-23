using Versatus.GestaoFinanceira.Application.Handlers.Periodo;
using Versatus.GestaoFinanceira.Domain.Dominio;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Application.Services;

/// <summary>
/// Conversão entre os DTOs do contrato <c>contracts/dominio-periodo.md</c> (E2-T06) e os comandos/resultados
/// das operações de período. Só copia campos: não há regra aqui.
/// </summary>
public static class PeriodoDtoMapper
{
    public static AbrirPeriodoCommand ParaComando(this AbrirPeriodoDto dto)
        => new(dto.IdUsuarioCaixa, dto.IdUsuarioSangria, dto.Valor);

    public static FecharPeriodoCommand ParaComando(this FecharPeriodoDto dto)
        => new(dto.IdUsuarioCaixa, dto.IdUsuarioSuprimento, ParaInformadas(dto.Formas) ?? []);

    public static SuprimentoDinheiroCommand ParaComando(this SuprimentoDinheiroDto dto)
        => new(dto.IdUsuarioSuprimento, dto.Valor);

    public static AbrirDominioPadraoCommand ParaComando(this AbrirDominioPadraoDto dto)
        => new(dto.IdDominio, dto.Descricao, dto.IdCaixaBanco, dto.Usuarios, dto.IdsPerfis);

    public static IReadOnlyList<FormaInformada>? ParaInformadas(IReadOnlyList<FormaInformadaDto>? formas)
        => formas?.Select(f => new FormaInformada((FormaPagtoTipo)f.TipoFormaPagto, f.Quantidade, f.ValorInformado)).ToList();

    public static FechamentoPeriodoDto ParaDto(this FechamentoPeriodo fechamento)
        => new([.. fechamento.Formas.Select(ParaDto)], [.. fechamento.Divergentes.Select(ParaDto)],
            fechamento.TotalCalculado, fechamento.TotalConferencia);

    public static FormaFechamentoDto ParaDto(this FormaFechamentoPeriodo f)
        => new(f.IdDominioPeriodo, (int)f.TipoFormaPagto, f.Descricao, f.Credito, f.Debito, f.Saldo, f.ValorCalculado,
            f.Quantidade, f.ValorInformado, f.ValorConferencia, f.Diferenca);
}
