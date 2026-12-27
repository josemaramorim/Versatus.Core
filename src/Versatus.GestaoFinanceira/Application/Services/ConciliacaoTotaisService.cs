using Versatus.Framework.Context;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;

namespace Versatus.GestaoFinanceira.Application.Services;

/// <summary>
/// Totais da tela de conciliação (E5-T07b, CALC-E5-24) — FConciliacaoBancaria.UpdateTotalConciliacao (427-453): o saldo
/// conciliado do dia anterior à data (CaixaBanco.GetSaldoConciliadoAnterior), a quantidade e a soma dos movimentos marcados
/// pelo ValorMovtoConciliacao (CALC-E5-02) e o novo saldo. Nada é gravado. Na tela, os totais só existiam depois do filtro
/// (VAL-E5-86..88), que aqui é conferido antes; os movimentos são lidos da filial e precisam ser da conta do filtro.
/// </summary>
public class ConciliacaoTotaisService(ConciliacaoBancariaService conciliacao, IMovimentoFinanceiroRepository repository,
    ISaldoCalculadora saldos, IContextoExecucao contexto)
{
    public async Task<Result<TotalConciliacaoDto>> CalcularAsync(ConciliarMovimentosDto dto, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var filtro = await conciliacao.ValidarFiltroAsync(dto.IdCaixaBanco, dto.DataConciliacao, cancellationToken);
        if (!filtro.IsValid)
            return Result<TotalConciliacaoDto>.Fail([.. filtro.Errors]);

        var linhas = new List<(bool Marcado, decimal ValorMovtoConciliacao)>();
        foreach (var item in dto.Movimentos ?? [])
        {
            var movimento = await repository.ObterAsync(item.IdMovimentoFinanceiro, contexto.IdFilial, cancellationToken);
            if (movimento is null || movimento.IdCaixaBanco != dto.IdCaixaBanco)
                return Result<TotalConciliacaoDto>.Fail(new ValidationError(nameof(MovimentoFinanceiro.IdMovimentoFinanceiro),
                    MovimentoFinanceiroService.MsgNaoEncontrado));
            linhas.Add((item.Marcado, SaldoCaixaBancoCalculo.ValorMovtoConciliacao(movimento.IdNatureza, movimento.Valor)));
        }

        var anterior = await saldos.RetornarSaldoConciliadoAnteriorAsync(dto.IdCaixaBanco!.Value, dto.DataConciliacao!.Value, cancellationToken);
        var total = SaldoCaixaBancoCalculo.CalcularTotalConciliacao(anterior, linhas);
        return Result<TotalConciliacaoDto>.Ok(new TotalConciliacaoDto(total.SaldoAnterior, total.QtdeMarcada, total.TotalMarcado, total.NovoSaldo));
    }
}
