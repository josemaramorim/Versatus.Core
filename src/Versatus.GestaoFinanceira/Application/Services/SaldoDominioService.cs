using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.Framework.Context;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;

namespace Versatus.GestaoFinanceira.Application.Services;

// Origem: acesso.global/Saldo/Helpers/SaldoDominioFormaHelper.cs (RecalcularSaldo 327-337, ReiniciarSaldo 343-349,
// GetListaRecalculoSaldo, UpdateSaldoDominio) — o SaldoDominioLactoHelper delega o recálculo a este helper.
// Cobre: OP-E2-16 (movida do E2-T04 em 2026-10-21) · CALC-E2-07.
public class SaldoDominioService(
    IDominioPeriodoRepository repository,
    IRecalculoSaldoDominioConsulta consulta,
    IParametroRepository parametroRepository,
    IContextoExecucao contexto)
{
    public const string ParametroDominioPadrao = "DOMINIOPADRAO";

    /// <summary>
    /// Zera os saldos de todos os domínios da filial e grava a soma do período aberto de cada um
    /// (dinheiro, cheque recebido, cartão — cartão ignorado no domínio padrão). 1 transação.
    /// </summary>
    public async Task RecalcularAsync(CancellationToken cancellationToken = default)
    {
        await using var transacao = await repository.IniciarTransacaoAsync(cancellationToken);

        var valorPadrao = await parametroRepository.GetParametroValorAsync(ParametroDominioPadrao, contexto.IdEmpresa, contexto.IdFilial, cancellationToken);
        var idPadrao = int.TryParse(valorPadrao, out var id) ? id : 0;

        var saldos = SaldoDominioCalculadora.Recalcular(await consulta.ListarAsync(cancellationToken), idPadrao);
        await repository.RedefinirSaldosAsync(saldos, contexto.IdFilial, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        await transacao.CommitAsync(cancellationToken);
    }
}
