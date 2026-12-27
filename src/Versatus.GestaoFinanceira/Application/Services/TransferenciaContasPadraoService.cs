using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.Framework.Context;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Application.Services;

/// <summary>
/// O que a tela da transferência mostra depois de um valor padrão: a conta e a operação de cada lado, quais contas
/// ficam travadas (com domínio, o caixa do período) e os avisos das sugestões que a tela recusou (a mensagem de
/// ValidarCaixaBanco / ValidarOperacao, com o campo limpo), na ordem em que apareciam.
/// </summary>
public sealed record EstadoTransferencia(
    AcaoTransferencia Acao,
    int? IdCaixaBancoOrigem = null,
    int? IdOperacaoOrigem = null,
    int? IdCaixaBancoDestino = null,
    int? IdOperacaoDestino = null,
    bool OrigemTravada = false,
    bool DestinoTravada = false)
{
    public IReadOnlyList<string> Avisos { get; init; } = [];
}

/// <summary>
/// Valores padrão da transferência entre contas (E5-T04d2, OP-E5-40) — transcrição sem refatorar (Regra 5) de
/// FTransferenciaContas: SetCaixaDefault (991-1112, VAL-E5-84) e SetOperacaoDefault (1392-1551, VAL-E5-85) ao
/// executar; e, ao trocar um campo, os eventos da tela: a conta de origem sugere a conta do destino no resgate e na
/// aplicação (ValidarCaixaBanco, 489-524) e a operação do lado (SetOperacaoCaixaBancoDefault, 879-949); a operação
/// da origem sugere a do destino (SetOperacaoDefaultDestino, 825-873). Nada é gravado. Cada sugestão passa pelas
/// validações da E5-T04d1, como os lookups da tela: recusada, o campo fica vazio e a mensagem vai para os avisos.
/// </summary>
public class TransferenciaContasPadraoService(
    ITransferenciaCadastroConsulta cadastro,
    TransferenciaContasService validador,
    IPeriodosAbertosService periodosAbertos,
    IParametroRepository parametroRepository,
    IContextoExecucao contexto)
{
    private const string SufixoUsuario = "\r\ne disponível ao usuário se trabalha com usuário vinculado ao caixa/banco.";

    // VAL-E5-84 (SetCaixaDefault).
    public const string MsgContaAplicacao = "Para ação 'Aplicação conta investimento', deve ter conta de investimento cadastrada e ativa\r\n" +
        "e vinculada a uma conta bancária ativa e disponível ao usuário se trabalha com usuário vinculado ao caixa/banco.";
    public const string MsgContaResgate = "Para ação 'Resgate conta investimento', deve ter conta de investimento cadastrada e ativa" + SufixoUsuario;
    public const string MsgContaCaixaNormal = "Para ação '{0}', deve ter conta caixa do tipo 'Normal' cadastrada e ativa" + SufixoUsuario;
    public const string MsgContaCaixaCofre = "Para ação '{0}', deve ter conta caixa do tipo 'Cofre' cadastrada e ativa" + SufixoUsuario;
    public const string MsgContaContaCorrente = "Para ação '{0}', deve ter conta bancária do tipo 'Conta corrente' cadastrada e ativa" + SufixoUsuario;
    public const string MsgContaEntreCaixas = "Para ação 'Transferência entre caixas', deve ter conta caixa do tipo 'Normal' cadastrada e ativa" + SufixoUsuario;
    public const string MsgContaEntreContas = "Para ação 'Transferência entre contas', deve ter conta bancária do tipo 'Conta corrente' cadastrada e ativa" + SufixoUsuario;

    // VAL-E5-85 (SetOperacaoDefault).
    public const string MsgOperacaoTipoBanco = "Para ação '{0}', a operação configurada no parâmetro deve ser do tipo 'Banco'.";
    public const string MsgOperacaoTipoCaixa = "Para ação '{0}', a operação configurada no parâmetro deve ser do tipo 'Caixa'.";
    public const string MsgOperacaoAplicacaoSemInvestimento =
        "Para ação 'Aplicação conta investimento', a operação configurada no parâmetro deve ter uma conta de investimento informada.";
    public const string MsgOperacaoResgateSemMovimentoBanco =
        "Para ação 'Resgate conta investimento', a operação configurada no parâmetro deve ter uma conta de movimento para banco informada.";
    public const string MsgOperacaoDepositoTipo = "Para ação 'Depósito (caixa a banco)', a operação configurada no parâmetro deve ser do tipo 'Caixa'.";
    public const string MsgOperacaoDepositoSemBanco =
        "Para ação 'Depósito (caixa a banco)', a operação configurada no parâmetro deve ter uma operação de banco informada.";
    public const string MsgOperacaoSaqueTipo = "Para ação 'Saque (banco a caixa)', a operação configurada no parâmetro deve ser do tipo 'Banco'.";
    public const string MsgOperacaoSaqueSemCaixa =
        "Para ação 'Saque (banco a caixa)', a operação configurada no parâmetro deve ter uma operação de caixa informada.";
    public const string MsgOperacaoEntreCaixasTipo = "Para ação 'Transferência entre caixas', a operação configurada no parâmetro deve ser do tipo 'Caixa'.";
    public const string MsgOperacaoEntreContasTipo = "Para ação 'Transferência entre contas', a operação configurada no parâmetro deve ser do tipo 'Banco'.";

    public const string TextoAplicacao = "Aplicação conta investimento";
    public const string TextoResgate = "Resgate conta investimento";
    public const string TextoCaixaCofre = "Transferência caixa cofre";
    public const string TextoCofreCaixa = "Transferência cofre caixa";
    public const string TextoDeposito = "Depósito (caixa a banco)";
    public const string TextoSaque = "Saque (banco a caixa)";

    public const string ParametroContaBancoPadrao = "ContaBancoPadrao";
    public const string ParametroContaCaixaPadrao = "ContaCaixaPadrao";
    public const string ParametroContaCaixaCofrePadrao = "ContaCaixaCofrePadrao";
    public const string ParametroVinculaCaixaBancoUsuario = "VinculaCaixaBancoUsuario";
    public const string ParametroOperacaoCaixaBanco = "OperacaoCaixaBanco";
    public const string ParametroOperacaoBancoCaixa = "OperacaoBancoCaixa";
    public const string ParametroOperacaoEntreBancos = "OperacaoEntreBancos";
    public const string ParametroOperacaoEntreCaixas = "OperacaoEntreCaixas";
    public const string ParametroOperacaoContaInvestimento = "OperacaoTransferenciaContaInvestimento";
    public const string ParametroOperacaoInvestimentoConta = "OperacaoTransferenciaInvestimentoConta";
    public const string ParametroOperacaoCaixaCofreCaixa = "OperacaoTransferenciaCaixaCofreCaixa";

    public const string CampoAcao = TransferenciaContasService.CampoAcao;

    private sealed record ContasPadrao(int? IdOrigem, int? IdDestino, bool TravaOrigem, bool TravaDestino);

    private sealed record OperacoesPadrao(int? IdOrigem, int? IdDestino);

    // ---- Executar (OP-E5-40) ---------------------------------------------------------------------------------

    /// <summary>
    /// ExecutarTransferencia (355-368): as validações da execução (E5-T04d1), as contas padrão (VAL-E5-84) e as
    /// operações padrão da ação (VAL-E5-85). As contas sugeridas passam por ValidarCaixaBanco na ordem da tela
    /// (destino, depois origem) e a origem do resgate / da aplicação sugere o destino.
    /// </summary>
    public async Task<Result<EstadoTransferencia>> ExecutarAsync(AcaoTransferencia? acao, DateTime? data, decimal valor,
        CancellationToken cancellationToken = default)
    {
        var r = await validador.ValidarExecucaoAsync(acao, data, valor, cancellationToken);
        if (!r.IsValid)
            return Result<EstadoTransferencia>.Fail([.. r.Errors]);

        var a = acao!.Value;
        var contas = await SetCaixaDefaultAsync(a, cancellationToken);
        if (!contas.IsSuccess)
            return Result<EstadoTransferencia>.Fail([.. contas.Errors]);

        var operacoes = await SetOperacaoDefaultAsync(a, cancellationToken);
        if (!operacoes.IsSuccess)
            return Result<EstadoTransferencia>.Fail([.. operacoes.Errors]);

        var avisos = new List<string>();
        var c = contas.Value!;

        // finally de SetCaixaDefault: o destino e depois a origem; origem vazia limpa o destino (AfterBizObjectUpdate).
        var destino = await AceitarContaAsync(a, TransferenciaTipo.Destino, c.IdDestino, avisos, cancellationToken);
        var origem = await AceitarContaAsync(a, TransferenciaTipo.Origem, c.IdOrigem, avisos, cancellationToken);
        if (origem is null)
            destino = null;
        else
        {
            var sugerido = await GetContaDestinoDaOrigemAsync(a, origem.Value, cancellationToken);
            if (sugerido is not null)
                destino = await AceitarContaAsync(a, TransferenciaTipo.Destino, sugerido, avisos, cancellationToken);
        }

        // finally de SetOperacaoDefault: a origem (sem disparar a do destino) e depois o destino.
        var o = operacoes.Value!;
        var opOrigem = await AceitarOperacaoAsync(a, TransferenciaTipo.Origem, o.IdOrigem, avisos, cancellationToken);
        var opDestino = await AceitarOperacaoAsync(a, TransferenciaTipo.Destino, o.IdDestino, avisos, cancellationToken);

        return Result<EstadoTransferencia>.Ok(new EstadoTransferencia(a, origem, opOrigem, destino, opDestino, c.TravaOrigem, c.TravaDestino)
        {
            Avisos = avisos,
        });
    }

    // ---- Troca de campo --------------------------------------------------------------------------------------

    /// <summary>
    /// A conta da origem: recusada pela VAL-E5-71..77, a troca não acontece. Aceita, o resgate e a aplicação sugerem a
    /// conta do destino (ValidarCaixaBanco); sem origem, o destino é limpo; e a operação da origem vem do parâmetro da
    /// ação (SetOperacaoCaixaBancoDefault), que por sua vez sugere a do destino (SetOperacaoDefaultDestino).
    /// </summary>
    public async Task<Result<EstadoTransferencia>> AlterarContaOrigemAsync(EstadoTransferencia estado, int? idCaixaBanco,
        CancellationToken cancellationToken = default)
    {
        var a = estado.Acao;
        if (idCaixaBanco is int id)
        {
            var r = await validador.ValidarContaAsync(a, TransferenciaTipo.Origem, id, cancellationToken);
            if (!r.IsValid)
                return Result<EstadoTransferencia>.Fail([.. r.Errors]);
        }

        var avisos = new List<string>();
        var e = estado with { IdCaixaBancoOrigem = idCaixaBanco };

        if (idCaixaBanco is int idOrigem)
        {
            var sugerido = await GetContaDestinoDaOrigemAsync(a, idOrigem, cancellationToken);
            if (sugerido is not null)
                e = e with { IdCaixaBancoDestino = await AceitarContaAsync(a, TransferenciaTipo.Destino, sugerido, avisos, cancellationToken) };
        }
        else
            e = e with { IdCaixaBancoDestino = null };

        if (idCaixaBanco is not null)
        {
            var op = await GetOperacaoCaixaBancoDefaultAsync(a, TransferenciaTipo.Origem, cancellationToken);
            e = e with { IdOperacaoOrigem = await AceitarOperacaoAsync(a, TransferenciaTipo.Origem, op, avisos, cancellationToken) };
            e = e with { IdOperacaoDestino = await GetOperacaoDestinoAceitaAsync(e, avisos, cancellationToken) };
        }

        return Result<EstadoTransferencia>.Ok(e with { Avisos = avisos });
    }

    /// <summary>A conta do destino: recusada, a troca não acontece; aceita, a operação do destino vem do parâmetro da ação.</summary>
    public async Task<Result<EstadoTransferencia>> AlterarContaDestinoAsync(EstadoTransferencia estado, int? idCaixaBanco,
        CancellationToken cancellationToken = default)
    {
        var a = estado.Acao;
        if (idCaixaBanco is int id)
        {
            var r = await validador.ValidarContaAsync(a, TransferenciaTipo.Destino, id, cancellationToken);
            if (!r.IsValid)
                return Result<EstadoTransferencia>.Fail([.. r.Errors]);
        }

        var avisos = new List<string>();
        var e = estado with { IdCaixaBancoDestino = idCaixaBanco };
        if (idCaixaBanco is not null)
        {
            var op = await GetOperacaoCaixaBancoDefaultAsync(a, TransferenciaTipo.Destino, cancellationToken);
            e = e with { IdOperacaoDestino = await AceitarOperacaoAsync(a, TransferenciaTipo.Destino, op, avisos, cancellationToken) };
        }

        return Result<EstadoTransferencia>.Ok(e with { Avisos = avisos });
    }

    /// <summary>
    /// A operação da origem: recusada pela VAL-E5-78..80, a troca não acontece; aceita, sugere a do destino
    /// (SetOperacaoDefaultDestino). Fora da aplicação, do resgate, do saque e do depósito, e sem conta no destino, a
    /// operação do destino fica vazia, como no legado.
    /// </summary>
    public async Task<Result<EstadoTransferencia>> AlterarOperacaoOrigemAsync(EstadoTransferencia estado, int? idOperacao,
        CancellationToken cancellationToken = default)
    {
        if (idOperacao is int id)
        {
            var r = await validador.ValidarOperacaoAsync(estado.Acao, TransferenciaTipo.Origem, id, cancellationToken);
            if (!r.IsValid)
                return Result<EstadoTransferencia>.Fail([.. r.Errors]);
        }

        var avisos = new List<string>();
        var e = estado with { IdOperacaoOrigem = idOperacao };
        e = e with { IdOperacaoDestino = await GetOperacaoDestinoAceitaAsync(e, avisos, cancellationToken) };
        return Result<EstadoTransferencia>.Ok(e with { Avisos = avisos });
    }

    /// <summary>
    /// A operação do destino (E5-T07b): lookupEditParaOperacao_BizObjectLoaded (153-160) → ValidarOperacao(Destino)
    /// (VAL-E5-81..83). Recusada, a troca não acontece; aceita, nenhum outro campo muda.
    /// </summary>
    public async Task<Result<EstadoTransferencia>> AlterarOperacaoDestinoAsync(EstadoTransferencia estado, int? idOperacao,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(estado);
        if (idOperacao is int id)
        {
            var r = await validador.ValidarOperacaoAsync(estado.Acao, TransferenciaTipo.Destino, id, cancellationToken);
            if (!r.IsValid)
                return Result<EstadoTransferencia>.Fail([.. r.Errors]);
        }

        return Result<EstadoTransferencia>.Ok(estado with { IdOperacaoDestino = idOperacao, Avisos = [] });
    }

    // ---- SetCaixaDefault (VAL-E5-84) -------------------------------------------------------------------------

    private async Task<Result<ContasPadrao>> SetCaixaDefaultAsync(AcaoTransferencia acao, CancellationToken cancellationToken)
    {
        var idContaPadrao = await ParametroLookupAsync(ParametroContaBancoPadrao, cancellationToken);
        var usaCaixaVinculado = await ParametroLigadoAsync(ParametroVinculaCaixaBancoUsuario, cancellationToken);

        // RetornarIdCaixaPeriodo: com o período Aberto, o caixa do domínio do usuário (0 = nenhum, tratado como vazio).
        int? idPeriodo = null;
        if (await periodosAbertos.ValidarPeriodoAbertoAsync(cancellationToken) == PeriodoStatus.Aberto)
        {
            var idCaixaPeriodo = await periodosAbertos.RetornarIdCaixaBancoAsync(cancellationToken);
            idPeriodo = idCaixaPeriodo == 0 ? null : idCaixaPeriodo;
        }

        if (acao == AcaoTransferencia.AplicacaoContaInvestimento)
        {
            var idOrigem = await GetContaInvestimentoDefaultAsync(acao, usaCaixaVinculado, idContaPadrao, idPeriodo, cancellationToken)
                ?? await GetCaixaBancoPersistidoAsync(acao, null, null, usaCaixaVinculado, ContaTipo.Banco, null, TipoContaBancaria.ContaCorrente, cancellationToken);

            return idOrigem is not null ? Contas(idOrigem, null) : Falha<ContasPadrao>(MsgContaAplicacao);
        }

        if (acao == AcaoTransferencia.ResgateContaInvestimento)
        {
            var idOrigem = await GetCaixaBancoPersistidoAsync(acao, null, null, usaCaixaVinculado, ContaTipo.Banco, null,
                TipoContaBancaria.Investimento, cancellationToken);

            return idOrigem is not null ? Contas(idOrigem, null) : Falha<ContasPadrao>(MsgContaResgate);
        }

        var idCaixaPadrao = await ParametroLookupAsync(ParametroContaCaixaPadrao, cancellationToken);
        if (acao == AcaoTransferencia.CaixaCofre || acao == AcaoTransferencia.CofreCaixa)
        {
            var c = await GetCaixaCofreAsync(acao, idPeriodo, idCaixaPadrao, usaCaixaVinculado, cancellationToken);
            var s = acao == AcaoTransferencia.CaixaCofre ? TextoCaixaCofre : TextoCofreCaixa;
            if (c.IdOrigem is null)
                return Falha<ContasPadrao>(string.Format(MsgContaCaixaNormal, s));

            if (c.IdDestino is null)
                return Falha<ContasPadrao>(string.Format(MsgContaCaixaCofre, s));

            return Result<ContasPadrao>.Ok(c);
        }

        if (acao == AcaoTransferencia.Deposito || acao == AcaoTransferencia.Saque)
        {
            var c = await GetDepositoSaqueAsync(acao, idPeriodo, idCaixaPadrao, idContaPadrao, usaCaixaVinculado, cancellationToken);
            var s = acao == AcaoTransferencia.Deposito ? TextoDeposito : TextoSaque;

            // Os textos são por posição (origem = caixa, destino = banco), também no saque, como no legado.
            if (c.IdOrigem is null)
                return Falha<ContasPadrao>(string.Format(MsgContaCaixaNormal, s));

            if (c.IdDestino is null)
                return Falha<ContasPadrao>(string.Format(MsgContaContaCorrente, s));

            return Result<ContasPadrao>.Ok(c);
        }

        if (acao == AcaoTransferencia.Caixas || acao == AcaoTransferencia.Contas)
        {
            var idOrigem = await GetTransferenciaCaixaBancoAsync(acao, idCaixaPadrao, idContaPadrao, usaCaixaVinculado, cancellationToken);
            if (idOrigem is not null)
                return Contas(idOrigem, null);

            return Falha<ContasPadrao>(acao == AcaoTransferencia.Caixas ? MsgContaEntreCaixas : MsgContaEntreContas);
        }

        return Contas(null, null);
    }

    /// <summary>GetCaixaBancoPersistido (1126-1163): na aplicação, também o vínculo (PossuiContaVinculada / IdContaBancariaVinculada).</summary>
    private Task<int?> GetCaixaBancoPersistidoAsync(AcaoTransferencia acao, int? idCaixaBanco, int? idCaixaVinculado, bool usaCaixaVinculado,
        ContaTipo tipoConta, TipoContaCaixa? contaCaixaTipo, TipoContaBancaria? contaBancariaTipo, CancellationToken cancellationToken)
    {
        bool? possuiVinculo = null;
        int? vinculada = null;
        if (acao == AcaoTransferencia.AplicacaoContaInvestimento)
        {
            possuiVinculo = idCaixaBanco is null && idCaixaVinculado is null;
            vinculada = idCaixaVinculado;
        }

        return cadastro.ObterPrimeiraContaAsync(new FiltroContaTransferencia(tipoConta, idCaixaBanco, contaCaixaTipo, contaBancariaTipo,
            usaCaixaVinculado, possuiVinculo, vinculada), cancellationToken);
    }

    /// <summary>GetCaixaBancoConsulta (1168-1184): sem id, nada.</summary>
    private async Task<CaixaBancoTransferenciaInfo?> GetCaixaBancoConsultaAsync(int? idCaixaBanco, CancellationToken cancellationToken)
        => idCaixaBanco is int id ? await cadastro.ObterContaAsync(id, cancellationToken) : null;

    /// <summary>GetContaInvestimentoDefault (1189-1219): a conta banco padrão, se for conta corrente com investimento vinculado.</summary>
    private async Task<int?> GetContaInvestimentoDefaultAsync(AcaoTransferencia acao, bool usaCaixaVinculado, int? idContaPadrao, int? idPeriodo,
        CancellationToken cancellationToken)
    {
        if (idContaPadrao is null)
            return null;

        var cb = await GetCaixaBancoConsultaAsync(idContaPadrao, cancellationToken);
        if (cb is null)
            return null;

        if (cb.TipoConta != ContaTipo.Banco)
            return null;

        if (cb.ContaBancariaTipo != TipoContaBancaria.ContaCorrente)
            return null;

        if (!cb.PossuiContaVinculada)
            return null;

        if (idPeriodo is not null)
            return idContaPadrao;

        // Com o id informado, GetCaixaBancoPersistido filtra PossuiContaVinculada = falso, e a conta acima tem vínculo:
        // com usuário vinculado ao caixa/banco este caminho nunca devolve a conta padrão (comportamento do legado).
        if (usaCaixaVinculado)
            return await GetCaixaBancoPersistidoAsync(acao, idContaPadrao, null, usaCaixaVinculado, ContaTipo.Banco, null,
                TipoContaBancaria.ContaCorrente, cancellationToken);

        return idContaPadrao;
    }

    /// <summary>GetCaixaCofre (1224-1275): caixa Normal e cofre; com domínio, trava o lado do caixa do período.</summary>
    private async Task<ContasPadrao> GetCaixaCofreAsync(AcaoTransferencia acao, int? idPeriodo, int? idCaixaPadrao, bool usaCaixaVinculado,
        CancellationToken cancellationToken)
    {
        int? idCofre = null;

        var idCofrePadrao = await ParametroLookupAsync(ParametroContaCaixaCofrePadrao, cancellationToken);
        if (idCofrePadrao is not null)
        {
            var cbc = await GetCaixaBancoConsultaAsync(idCofrePadrao, cancellationToken);
            if (cbc is not null && cbc.TipoConta == ContaTipo.Caixa && cbc.ContaCaixaTipo == TipoContaCaixa.Cofre)
                idCofre = idCofrePadrao;
        }

        // O caixa do período ou o padrão, sem conferir o tipo do padrão (comportamento do legado).
        var id = idPeriodo ?? idCaixaPadrao;
        if (usaCaixaVinculado)
        {
            id = await GetCaixaBancoPersistidoAsync(acao, idCaixaPadrao, null, usaCaixaVinculado, ContaTipo.Caixa, TipoContaCaixa.Normal, null, cancellationToken);
            idCofre = await GetCaixaBancoPersistidoAsync(acao, idCofrePadrao, null, usaCaixaVinculado, ContaTipo.Caixa, TipoContaCaixa.Cofre, null, cancellationToken);
        }

        if (id is null)
        {
            var cbc = await GetCaixaBancoConsultaAsync(idCaixaPadrao, cancellationToken);
            if (cbc is not null && cbc.TipoConta == ContaTipo.Caixa && cbc.ContaCaixaTipo == TipoContaCaixa.Normal)
                id = idCaixaPadrao;
        }

        id ??= await GetCaixaBancoPersistidoAsync(acao, null, null, usaCaixaVinculado, ContaTipo.Caixa, TipoContaCaixa.Normal, null, cancellationToken);
        idCofre ??= await GetCaixaBancoPersistidoAsync(acao, null, null, usaCaixaVinculado, ContaTipo.Caixa, TipoContaCaixa.Cofre, null, cancellationToken);

        var caixaCofre = acao == AcaoTransferencia.CaixaCofre;
        var travaOrigem = idPeriodo is not null && caixaCofre;
        var travaDestino = idPeriodo is not null && !caixaCofre;
        return new ContasPadrao(caixaCofre ? id : idCofre, caixaCofre ? idCofre : id, travaOrigem, travaDestino);
    }

    /// <summary>GetDepositoSaque (1280-1346): caixa e banco padrão; com domínio, o caixa do período travado.</summary>
    private async Task<ContasPadrao> GetDepositoSaqueAsync(AcaoTransferencia acao, int? idPeriodo, int? idCaixaPadrao, int? idBancoPadrao,
        bool usaCaixaVinculado, CancellationToken cancellationToken)
    {
        int? idCaixa = null, idBanco = null, idOrigem = null, idDestino = null;
        bool travaOrigem = false, travaDestino = false;

        var cbc = await GetCaixaBancoConsultaAsync(idBancoPadrao, cancellationToken);
        if (cbc is not null && cbc.TipoConta == ContaTipo.Banco && cbc.ContaBancariaTipo == TipoContaBancaria.ContaCorrente)
            idBanco = idBancoPadrao;

        cbc = await GetCaixaBancoConsultaAsync(idCaixaPadrao, cancellationToken);
        if (cbc is not null && cbc.TipoConta == ContaTipo.Caixa && cbc.ContaCaixaTipo == TipoContaCaixa.Normal)
            idCaixa = idCaixaPadrao;

        if (acao == AcaoTransferencia.Deposito)
        {
            if (idPeriodo is not null)
            {
                idOrigem = idPeriodo;
                idDestino = idBanco;
                travaOrigem = true;
            }

            if (usaCaixaVinculado)
            {
                idOrigem = await GetCaixaBancoPersistidoAsync(acao, idCaixaPadrao, null, usaCaixaVinculado, ContaTipo.Caixa, null, null, cancellationToken);
                idDestino = await GetCaixaBancoPersistidoAsync(acao, idBancoPadrao, null, usaCaixaVinculado, ContaTipo.Banco, null,
                    TipoContaBancaria.ContaCorrente, cancellationToken);
            }

            idOrigem ??= idCaixa;
            idDestino ??= idBanco;

            idOrigem ??= await GetCaixaBancoPersistidoAsync(acao, null, null, usaCaixaVinculado, ContaTipo.Caixa, TipoContaCaixa.Normal, null, cancellationToken);
            idDestino ??= await GetCaixaBancoPersistidoAsync(acao, null, null, usaCaixaVinculado, ContaTipo.Banco, null,
                TipoContaBancaria.ContaCorrente, cancellationToken);

            return new ContasPadrao(idOrigem, idDestino, travaOrigem, travaDestino);
        }

        if (idPeriodo is not null)
        {
            idOrigem = idBanco;
            idDestino = idPeriodo;
            travaDestino = true;
        }

        // No saque, com usuário vinculado, o legado filtra pelas contas já conferidas (idBanco / idCaixa), não pelos parâmetros.
        if (usaCaixaVinculado)
        {
            idOrigem = await GetCaixaBancoPersistidoAsync(acao, idBanco, null, usaCaixaVinculado, ContaTipo.Banco, null,
                TipoContaBancaria.ContaCorrente, cancellationToken);
            idDestino = await GetCaixaBancoPersistidoAsync(acao, idCaixa, null, usaCaixaVinculado, ContaTipo.Caixa, null, null, cancellationToken);
        }

        idOrigem ??= idBanco;
        idDestino ??= idCaixa;

        idOrigem ??= await GetCaixaBancoPersistidoAsync(acao, null, null, usaCaixaVinculado, ContaTipo.Banco, null,
            TipoContaBancaria.ContaCorrente, cancellationToken);
        idDestino ??= await GetCaixaBancoPersistidoAsync(acao, null, null, usaCaixaVinculado, ContaTipo.Caixa, TipoContaCaixa.Normal, null, cancellationToken);

        return new ContasPadrao(idOrigem, idDestino, travaOrigem, travaDestino);
    }

    /// <summary>GetTransferenciaCaixaBanco (1350-1387): a origem de entre caixas / entre contas (o destino fica para o usuário).</summary>
    private async Task<int?> GetTransferenciaCaixaBancoAsync(AcaoTransferencia acao, int? idCaixaPadrao, int? idBancoPadrao, bool usaCaixaVinculado,
        CancellationToken cancellationToken)
    {
        int? id = null;
        if (acao == AcaoTransferencia.Caixas)
        {
            if (usaCaixaVinculado)
                id = await GetCaixaBancoPersistidoAsync(acao, idCaixaPadrao, null, usaCaixaVinculado, ContaTipo.Caixa, TipoContaCaixa.Normal, null, cancellationToken);

            if (id is null)
            {
                var cbc = await GetCaixaBancoConsultaAsync(idCaixaPadrao, cancellationToken);
                if (cbc is not null && cbc.TipoConta == ContaTipo.Caixa && cbc.ContaCaixaTipo == TipoContaCaixa.Normal)
                    id = idCaixaPadrao;
            }

            return id ?? await GetCaixaBancoPersistidoAsync(acao, null, null, usaCaixaVinculado, ContaTipo.Caixa, TipoContaCaixa.Normal, null, cancellationToken);
        }

        if (usaCaixaVinculado)
            id = await GetCaixaBancoPersistidoAsync(acao, idBancoPadrao, null, usaCaixaVinculado, ContaTipo.Banco, null,
                TipoContaBancaria.ContaCorrente, cancellationToken);

        if (id is null)
        {
            var cbc = await GetCaixaBancoConsultaAsync(idBancoPadrao, cancellationToken);
            if (cbc is not null && cbc.TipoConta == ContaTipo.Banco && cbc.ContaBancariaTipo == TipoContaBancaria.ContaCorrente)
                id = idBancoPadrao;
        }

        return id ?? await GetCaixaBancoPersistidoAsync(acao, null, null, usaCaixaVinculado, ContaTipo.Banco, null,
            TipoContaBancaria.ContaCorrente, cancellationToken);
    }

    /// <summary>
    /// ValidarCaixaBanco (489-524), a origem aceita: no resgate, a conta vinculada à conta de investimento; na aplicação,
    /// a conta de investimento vinculada à conta corrente.
    /// </summary>
    private async Task<int?> GetContaDestinoDaOrigemAsync(AcaoTransferencia acao, int idOrigem, CancellationToken cancellationToken)
    {
        if (acao == AcaoTransferencia.ResgateContaInvestimento)
            return (await cadastro.ObterContaAsync(idOrigem, cancellationToken))?.IdContaBancariaVinculada;

        if (acao == AcaoTransferencia.AplicacaoContaInvestimento)
        {
            var usaCaixaVinculado = await ParametroLigadoAsync(ParametroVinculaCaixaBancoUsuario, cancellationToken);
            return await GetCaixaBancoPersistidoAsync(acao, null, idOrigem, usaCaixaVinculado, ContaTipo.Banco, null,
                TipoContaBancaria.Investimento, cancellationToken);
        }

        return null;
    }

    // ---- SetOperacaoDefault (VAL-E5-85) e operações sugeridas ------------------------------------------------

    private async Task<Result<OperacoesPadrao>> SetOperacaoDefaultAsync(AcaoTransferencia acao, CancellationToken cancellationToken)
    {
        var op = await GetOperacaoParametroAsync(acao, cancellationToken);
        if (op is null)
            return Result<OperacoesPadrao>.Ok(new OperacoesPadrao(null, null));

        if (acao == AcaoTransferencia.AplicacaoContaInvestimento || acao == AcaoTransferencia.ResgateContaInvestimento)
        {
            var s = acao == AcaoTransferencia.AplicacaoContaInvestimento ? TextoAplicacao : TextoResgate;
            if (op.IdTipoOperacao != (int)OperacaoTipo.Banco)
                return Falha<OperacoesPadrao>(string.Format(MsgOperacaoTipoBanco, s));

            if (acao == AcaoTransferencia.AplicacaoContaInvestimento)
            {
                return op.IdOperacaoContaInvestimento is int idInvestimento
                    ? Result<OperacoesPadrao>.Ok(new OperacoesPadrao(op.IdOperacao, idInvestimento))
                    : Falha<OperacoesPadrao>(MsgOperacaoAplicacaoSemInvestimento);
            }

            return op.IdOperacaoBancoMovimento is int idBancoMovimento
                ? Result<OperacoesPadrao>.Ok(new OperacoesPadrao(op.IdOperacao, idBancoMovimento))
                : Falha<OperacoesPadrao>(MsgOperacaoResgateSemMovimentoBanco);
        }

        if (acao == AcaoTransferencia.CaixaCofre || acao == AcaoTransferencia.CofreCaixa)
        {
            var s = acao == AcaoTransferencia.CaixaCofre ? TextoCaixaCofre : TextoCofreCaixa;
            if (op.IdTipoOperacao != (int)OperacaoTipo.Caixa)
                return Falha<OperacoesPadrao>(string.Format(MsgOperacaoTipoCaixa, s));

            return Result<OperacoesPadrao>.Ok(new OperacoesPadrao(op.IdOperacao, op.IdOperacao));
        }

        if (acao == AcaoTransferencia.Deposito)
        {
            if (op.IdTipoOperacao != (int)OperacaoTipo.Caixa)
                return Falha<OperacoesPadrao>(MsgOperacaoDepositoTipo);

            return op.IdOperacaoBancoMovtoCaixa is int idBanco
                ? Result<OperacoesPadrao>.Ok(new OperacoesPadrao(op.IdOperacao, idBanco))
                : Falha<OperacoesPadrao>(MsgOperacaoDepositoSemBanco);
        }

        if (acao == AcaoTransferencia.Saque)
        {
            if (op.IdTipoOperacao != (int)OperacaoTipo.Banco)
                return Falha<OperacoesPadrao>(MsgOperacaoSaqueTipo);

            return op.IdOperacaoCaixaMovtoFinanceiro is int idCaixa
                ? Result<OperacoesPadrao>.Ok(new OperacoesPadrao(op.IdOperacao, idCaixa))
                : Falha<OperacoesPadrao>(MsgOperacaoSaqueSemCaixa);
        }

        if (acao == AcaoTransferencia.Caixas)
        {
            if (op.IdTipoOperacao != (int)OperacaoTipo.Caixa)
                return Falha<OperacoesPadrao>(MsgOperacaoEntreCaixasTipo);

            return Result<OperacoesPadrao>.Ok(new OperacoesPadrao(op.IdOperacao, null));
        }

        // Entre contas: só a origem (DÚVIDA-E5-10, mantido o legado).
        if (op.IdTipoOperacao != (int)OperacaoTipo.Banco)
            return Falha<OperacoesPadrao>(MsgOperacaoEntreContasTipo);

        return Result<OperacoesPadrao>.Ok(new OperacoesPadrao(op.IdOperacao, null));
    }

    /// <summary>GetOperacaoCaixaBancoDefault (898-949): a operação do parâmetro da ação para o lado, ou a derivada dela no destino.</summary>
    private async Task<int?> GetOperacaoCaixaBancoDefaultAsync(AcaoTransferencia acao, TransferenciaTipo lado, CancellationToken cancellationToken)
    {
        var op = await GetOperacaoParametroAsync(acao, cancellationToken);
        if (op is null)
            return null;

        if (acao is AcaoTransferencia.CaixaCofre or AcaoTransferencia.CofreCaixa or AcaoTransferencia.Caixas or AcaoTransferencia.Contas)
            return op.IdOperacao;

        if (lado == TransferenciaTipo.Origem)
            return op.IdOperacao;

        return acao switch
        {
            AcaoTransferencia.AplicacaoContaInvestimento => op.IdOperacaoContaInvestimento,
            AcaoTransferencia.ResgateContaInvestimento => op.IdOperacaoBancoMovimento,
            AcaoTransferencia.Deposito => op.IdOperacaoBancoMovtoCaixa,
            AcaoTransferencia.Saque => op.IdOperacaoCaixaMovtoFinanceiro,
            _ => null,
        };
    }

    /// <summary>
    /// SetOperacaoDefaultDestino (825-873): sem operação na origem ou sem conta no destino, o destino fica vazio; senão
    /// a derivada da operação da origem na aplicação, no resgate, no saque e no depósito; nas demais ações, vazio.
    /// </summary>
    private async Task<int?> GetOperacaoDestinoAceitaAsync(EstadoTransferencia e, List<string> avisos, CancellationToken cancellationToken)
    {
        if (e.IdOperacaoOrigem is not int idOrigem || idOrigem == 0 || e.IdCaixaBancoDestino is null)
            return null;

        // No legado, uma operação de outro tipo lança no cast da OperacaoPadrao e o destino fica vazio; aqui também.
        var op = await cadastro.ObterOperacaoAsync(idOrigem, cancellationToken);
        var id = e.Acao switch
        {
            AcaoTransferencia.AplicacaoContaInvestimento => op?.IdOperacaoContaInvestimento,
            AcaoTransferencia.ResgateContaInvestimento => op?.IdOperacaoBancoMovimento,
            AcaoTransferencia.Saque => op?.IdOperacaoCaixaMovtoFinanceiro,
            AcaoTransferencia.Deposito => op?.IdOperacaoBancoMovtoCaixa,
            _ => null,
        };

        return await AceitarOperacaoAsync(e.Acao, TransferenciaTipo.Destino, id, avisos, cancellationToken);
    }

    /// <summary>GetParametroOperacaoAcao (1576-1600) + RetornarParametroLookup + GetOperacaoDefault.</summary>
    private async Task<OperacaoTransferenciaInfo?> GetOperacaoParametroAsync(AcaoTransferencia acao, CancellationToken cancellationToken)
    {
        var nome = acao switch
        {
            AcaoTransferencia.Deposito => ParametroOperacaoCaixaBanco,
            AcaoTransferencia.Saque => ParametroOperacaoBancoCaixa,
            AcaoTransferencia.Contas => ParametroOperacaoEntreBancos,
            AcaoTransferencia.Caixas => ParametroOperacaoEntreCaixas,
            AcaoTransferencia.AplicacaoContaInvestimento => ParametroOperacaoContaInvestimento,
            AcaoTransferencia.ResgateContaInvestimento => ParametroOperacaoInvestimentoConta,
            AcaoTransferencia.CaixaCofre or AcaoTransferencia.CofreCaixa => ParametroOperacaoCaixaCofreCaixa,
            _ => null,
        };
        if (nome is null)
            return null;

        var idPadrao = await ParametroLookupAsync(nome, cancellationToken);
        return idPadrao is int id ? await cadastro.ObterOperacaoAsync(id, cancellationToken) : null;
    }

    // ---- Aceite das sugestões (os lookups da tela) ----------------------------------------------------------

    private async Task<int?> AceitarContaAsync(AcaoTransferencia acao, TransferenciaTipo lado, int? id, List<string> avisos,
        CancellationToken cancellationToken)
    {
        if (id is not int idConta)
            return null;

        var r = await validador.ValidarContaAsync(acao, lado, idConta, cancellationToken);
        if (r.IsValid)
            return idConta;

        avisos.Add(r.Errors[0].Mensagem);
        return null;
    }

    private async Task<int?> AceitarOperacaoAsync(AcaoTransferencia acao, TransferenciaTipo lado, int? id, List<string> avisos,
        CancellationToken cancellationToken)
    {
        if (id is not int idOperacao)
            return null;

        var r = await validador.ValidarOperacaoAsync(acao, lado, idOperacao, cancellationToken);
        if (r.IsValid)
            return idOperacao;

        avisos.Add(r.Errors[0].Mensagem);
        return null;
    }

    // ---- Apoio -----------------------------------------------------------------------------------------------

    private static Result<ContasPadrao> Contas(int? idOrigem, int? idDestino) => Result<ContasPadrao>.Ok(new ContasPadrao(idOrigem, idDestino, false, false));

    private static Result<T> Falha<T>(string mensagem) => Result<T>.Fail(new ValidationError(CampoAcao, mensagem));

    /// <summary>RetornarParametroLookup: o id do parâmetro, ou vazio (sem valor, inválido ou 0).</summary>
    private async Task<int?> ParametroLookupAsync(string nome, CancellationToken cancellationToken)
        => int.TryParse(await parametroRepository.GetParametroValorAsync(nome, contexto.IdEmpresa, contexto.IdFilial, cancellationToken), out var id)
           && id != 0 ? id : null;

    private async Task<bool> ParametroLigadoAsync(string nome, CancellationToken cancellationToken)
        => bool.TryParse(await parametroRepository.GetParametroValorAsync(nome, contexto.IdEmpresa, contexto.IdFilial, cancellationToken), out var ligado)
           && ligado;
}
