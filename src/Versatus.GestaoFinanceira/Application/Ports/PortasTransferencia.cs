using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Application.Ports;

// Portas dos valores padrão da transferência entre contas (E5-T04d2): a VWLCAIXABANCOUSUARIO (ICaixaBancoConsulta do
// legado) e as operações derivadas de GLOOPERACAOBANCO / GLOOPERACAOCAIXA, lidas por referência do MOD-02 (D2).

/// <summary>Uma linha da VWLCAIXABANCOUSUARIO (FTransferenciaContas.GetCaixaBancoConsulta).</summary>
public sealed record CaixaBancoTransferenciaInfo(
    int IdCaixaBanco,
    ContaTipo TipoConta,
    TipoContaCaixa? ContaCaixaTipo,
    TipoContaBancaria? ContaBancariaTipo,
    bool PossuiContaVinculada,
    int? IdContaBancariaVinculada);

/// <summary>
/// Os filtros de FTransferenciaContas.GetCaixaBancoPersistido (1126-1163) sobre a VWLCAIXABANCOUSUARIO: filial logada,
/// ativa e o tipo da conta sempre; os demais só quando informados. <paramref name="UsaCaixaVinculado"/> acrescenta
/// "USUARIO LIKE '%|usuário|%' OR USUARIO IS NULL".
/// </summary>
public sealed record FiltroContaTransferencia(
    ContaTipo TipoConta,
    int? IdCaixaBanco = null,
    TipoContaCaixa? ContaCaixaTipo = null,
    TipoContaBancaria? ContaBancariaTipo = null,
    bool UsaCaixaVinculado = false,
    bool? PossuiContaVinculada = null,
    int? IdContaBancariaVinculada = null);

/// <summary>A operação com as operações derivadas que a transferência usa para o destino (OP-E5-40).</summary>
/// <param name="IdOperacaoContaInvestimento">GLOOPERACAOBANCO.IDOPERACAOCONTAINVESTIMENTO (aplicação).</param>
/// <param name="IdOperacaoBancoMovimento">GLOOPERACAOBANCO.IDOPERACAOBANCOMOVIMENTO (resgate).</param>
/// <param name="IdOperacaoCaixaMovtoFinanceiro">GLOOPERACAOBANCO.IDOPERACAOCAIXAMOVTOFINANCEIRO (saque).</param>
/// <param name="IdOperacaoBancoMovtoCaixa">GLOOPERACAOCAIXA.IDOPERACAOBANCOMOVTOCAIXA (depósito).</param>
public sealed record OperacaoTransferenciaInfo(
    int IdOperacao,
    int IdTipoOperacao,
    int? IdOperacaoContaInvestimento,
    int? IdOperacaoBancoMovimento,
    int? IdOperacaoCaixaMovtoFinanceiro,
    int? IdOperacaoBancoMovtoCaixa);

public interface ITransferenciaCadastroConsulta
{
    /// <summary>GetCaixaBancoConsulta (1168-1184): a conta na filial logada, ativa ou não.</summary>
    Task<CaixaBancoTransferenciaInfo?> ObterContaAsync(int idCaixaBanco, CancellationToken cancellationToken = default);

    /// <summary>GetCaixaBancoPersistido: a primeira conta que atende os filtros (por id, ver o adapter), ou null.</summary>
    Task<int?> ObterPrimeiraContaAsync(FiltroContaTransferencia filtro, CancellationToken cancellationToken = default);

    /// <summary>GetOperacaoDefault (1557-1571) com OperacaoPadrao (operação de banco ou de caixa).</summary>
    Task<OperacaoTransferenciaInfo?> ObterOperacaoAsync(int idOperacao, CancellationToken cancellationToken = default);
}
