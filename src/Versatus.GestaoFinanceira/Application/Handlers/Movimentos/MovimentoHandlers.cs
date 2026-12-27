using System.Globalization;
using Versatus.Framework.Context;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Application.Handlers.Movimentos;

/// <param name="Movimento">Os campos do lançamento manual (FMovimentoCaixaBanco).</param>
/// <param name="ConfirmarSaldo">DÚVIDA-E5-12 (decisão do usuário, 2026-12-27): a tela já confirmou o valor acima do saldo (VAL-E5-26).</param>
/// <param name="RateioInformado">O pedido traz rateio (porta pendente do MOD-02).</param>
public sealed record IncluirMovimentoCommand(MovimentoFinanceiro Movimento, bool ConfirmarSaldo = false, bool RateioInformado = false);

/// <param name="Movimento">O movimento com os campos editados; <see cref="MovimentoFinanceiro.IdMovimentoFinanceiro"/> identifica o gravado.</param>
public sealed record AlterarMovimentoCommand(MovimentoFinanceiro Movimento, bool ConfirmarSaldo = false, bool RateioInformado = false);

public sealed record ExcluirMovimentoCommand(int IdMovimentoFinanceiro);

// Origem: FMovimentoCaixaBanco.cs (BeforeAction 1491-1497 → ValidarValorMovto 1765-1775; BinderEnableChanging
// 1548-1590) + MovimentoFinanceiro.cs (ExecutarPersistir / ExecutarExcluir). Cobre (E5-T06b): OP-E5-43 → OP-E5-01/02/03.
// 1 handler = 1 transação: o movimento, a linha do período e o saldo do caixa/banco (gravado antes do commit, como o
// Committing do legado); qualquer falha desfaz tudo.

/// <summary>Mensagens e apoio comuns aos handlers do lançamento manual.</summary>
public static class LancamentoManual
{
    /// <summary>FMovimentoCaixaBanco, LangStringItemId 1 (VAL-E5-26).</summary>
    public const string MsgConfirmarSaldo = "O valor informado ({0}) é maior que o saldo disponível ({1}) do período.\r\nDeseja efetuar realmente este movimento ?";

    /// <summary>Campo do erro que pede a confirmação: a tela pergunta e reenvia com ConfirmarSaldo.</summary>
    public const string CampoConfirmarSaldo = "ConfirmarSaldo";

    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    // Funcoes.FormatarValor: MascaraValor "###,###,###,##0.00"
    private static string FormatarValor(decimal valor) => valor.ToString("###,###,###,##0.00", PtBr);

    /// <summary>VAL-E5-26 — sem a confirmação e com valor acima do saldo do período, devolve o pedido de confirmação.</summary>
    internal static async Task<ValidationResult> ValidarValorMovtoAsync(MovimentoFinanceiroService servico, MovimentoFinanceiro movimento,
        bool confirmado, CancellationToken cancellationToken)
    {
        if (confirmado)
            return ValidationResult.Ok();

        var verificacao = await servico.VerificarSaldoDinheiroAsync(movimento, cancellationToken);
        return verificacao.Permite
            ? ValidationResult.Ok()
            : ValidationResult.Fail(new ValidationError(CampoConfirmarSaldo,
                string.Format(PtBr, MsgConfirmarSaldo, FormatarValor(movimento.Valor), FormatarValor(verificacao.SaldoDinheiro ?? 0m))));
    }
}

/// <summary>Inclusão do lançamento manual (OP-E5-43 → OP-E5-01).</summary>
public sealed class IncluirMovimentoHandler(MovimentoFinanceiroService servico, MovimentoFinanceiroPersistencia persistencia,
    SaldoCaixaBancoPersistencia saldo, IMovimentoFinanceiroRepository repository, IContextoExecucao contexto)
{
    public async Task<Result<MovimentoFinanceiro>> ExecutarAsync(IncluirMovimentoCommand comando, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        ArgumentNullException.ThrowIfNull(comando.Movimento);

        var movimento = comando.Movimento;
        // O lançamento da tela é sempre um movimento novo de origem própria (CaixaBanco), na filial logada
        movimento.IdMovimentoFinanceiro = 0;
        movimento.IdFilial = contexto.IdFilial;
        movimento.IdProcessoOrigem = ProcessoOrigem.CaixaBanco;
        movimento.IdOrigem = null;
        movimento.IdSituacao = SituacaoMovimento.Normal;
        movimento.IdDominioPeriodo = null;
        await persistencia.AplicarPeriodoNovoAsync(movimento, cancellationToken);

        var travas = await servico.ValidarTravasInclusaoAsync(movimento, cancellationToken);                 // VAL-E5-96/97
        if (!travas.IsValid)
            return Result<MovimentoFinanceiro>.Fail([.. travas.Errors]);

        var confirmacao = await LancamentoManual.ValidarValorMovtoAsync(servico, movimento, comando.ConfirmarSaldo, cancellationToken);
        if (!confirmacao.IsValid)
            return Result<MovimentoFinanceiro>.Fail([.. confirmacao.Errors]);

        await using var transacao = await repository.IniciarTransacaoAsync(cancellationToken);
        var acumulador = new AcumuladorSaldoCaixa();
        var gravado = await persistencia.GravarAsync(movimento, ControleSaldoMovimento.Novo(), persistido: false, acumulador,
            new GravacaoMovimentoOpcoes(comando.RateioInformado), cancellationToken);
        if (!gravado.IsValid)
            return Result<MovimentoFinanceiro>.Fail([.. gravado.Errors]);   // sem commit: o Dispose desfaz

        await saldo.PersistirAsync(acumulador, cancellationToken);
        await transacao.CommitAsync(cancellationToken);
        return Result<MovimentoFinanceiro>.Ok(movimento);
    }
}

/// <summary>Alteração do lançamento manual (OP-E5-43 → OP-E5-02): só histórico, documento e entidade (VAL-E5-95).</summary>
public sealed class AlterarMovimentoHandler(MovimentoFinanceiroService servico, MovimentoFinanceiroPersistencia persistencia,
    SaldoCaixaBancoPersistencia saldo, IMovimentoFinanceiroRepository repository, IContextoExecucao contexto)
{
    public async Task<Result<MovimentoFinanceiro>> ExecutarAsync(AlterarMovimentoCommand comando, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        ArgumentNullException.ThrowIfNull(comando.Movimento);

        var gravado = await repository.ObterParaEdicaoAsync(comando.Movimento.IdMovimentoFinanceiro, contexto.IdFilial, cancellationToken);
        if (gravado is null)
            return Result<MovimentoFinanceiro>.Fail(new ValidationError(nameof(MovimentoFinanceiro.IdMovimentoFinanceiro),
                MovimentoFinanceiroService.MsgNaoEncontrado));

        var travas = MovimentoFinanceiroService.ValidarTravasAlteracao(gravado, comando.Movimento, comando.RateioInformado);   // VAL-E5-95
        if (!travas.IsValid)
            return Result<MovimentoFinanceiro>.Fail([.. travas.Errors]);

        // valorCarregado / conciliadoCarregado: o estado gravado, antes da edição
        var controle = ControleSaldoMovimento.Carregado(gravado);
        gravado.Historico = comando.Movimento.Historico;
        gravado.Documento = comando.Movimento.Documento;
        gravado.IdEntidade = comando.Movimento.IdEntidade;

        var confirmacao = await LancamentoManual.ValidarValorMovtoAsync(servico, gravado, comando.ConfirmarSaldo, cancellationToken);
        if (!confirmacao.IsValid)
            return Result<MovimentoFinanceiro>.Fail([.. confirmacao.Errors]);

        await using var transacao = await repository.IniciarTransacaoAsync(cancellationToken);
        var acumulador = new AcumuladorSaldoCaixa();
        var resultado = await persistencia.GravarAsync(gravado, controle, persistido: true, acumulador,
            new GravacaoMovimentoOpcoes(comando.RateioInformado), cancellationToken);
        if (!resultado.IsValid)
            return Result<MovimentoFinanceiro>.Fail([.. resultado.Errors]);

        await saldo.PersistirAsync(acumulador, cancellationToken);
        await transacao.CommitAsync(cancellationToken);
        return Result<MovimentoFinanceiro>.Ok(gravado);
    }
}

/// <summary>Exclusão do lançamento manual (OP-E5-43 → OP-E5-03).</summary>
public sealed class ExcluirMovimentoHandler(MovimentoFinanceiroPersistencia persistencia, SaldoCaixaBancoPersistencia saldo,
    IMovimentoFinanceiroRepository repository, IContextoExecucao contexto)
{
    public async Task<Result<MovimentoFinanceiro>> ExecutarAsync(ExcluirMovimentoCommand comando, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var movimento = await repository.ObterParaEdicaoAsync(comando.IdMovimentoFinanceiro, contexto.IdFilial, cancellationToken);
        if (movimento is null)
            return Result<MovimentoFinanceiro>.Fail(new ValidationError(nameof(MovimentoFinanceiro.IdMovimentoFinanceiro),
                MovimentoFinanceiroService.MsgNaoEncontrado));

        await using var transacao = await repository.IniciarTransacaoAsync(cancellationToken);
        var acumulador = new AcumuladorSaldoCaixa();
        var excluido = await persistencia.ExcluirAsync(movimento, ControleSaldoMovimento.Carregado(movimento), acumulador,
            cancellationToken: cancellationToken);
        if (!excluido.IsValid)
            return Result<MovimentoFinanceiro>.Fail([.. excluido.Errors]);

        await saldo.PersistirAsync(acumulador, cancellationToken);
        await transacao.CommitAsync(cancellationToken);
        return Result<MovimentoFinanceiro>.Ok(movimento);
    }
}

/// <summary>
/// OP-E5-16 — a porta do E2 (IGeradorMovimentoPeriodo): DominioPeriodoLacto.GerarMovimentoFinanceiro (158-190) monta
/// cada movimento (sangria/suprimento) e o grava pelo OP-E5-01, na transação do lançamento do domínio.
/// </summary>
public sealed class GeradorMovimentoPeriodo(MovimentoFinanceiroService servico, MovimentoFinanceiroPersistencia persistencia,
    SaldoCaixaBancoPersistencia saldo, IMovimentoCadastroConsulta cadastro, IContextoExecucao contexto) : IGeradorMovimentoPeriodo
{
    public async Task<ValidationResult> GerarAsync(MovimentoPeriodo dados, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dados);

        // Factory.Instanciar + mf.IdFilial + SetDadosOrigemGerador(this)
        var movimento = new MovimentoFinanceiro
        {
            IdFilial = contexto.IdFilial,
            IdProcessoOrigem = dados.IdProcessoOrigem,
            IdOrigem = dados.IdOrigem
        };
        await persistencia.AplicarPeriodoNovoAsync(movimento, cancellationToken);

        movimento.IdCaixaBanco = dados.IdCaixaBanco;
        var operacao = await servico.AlterarOperacaoAsync(movimento, dados.IdOperacao, cancellationToken);   // setter IdOperacao
        if (!operacao.IsSuccess)
            return ValidationResult.Fail([.. operacao.Errors]);

        movimento.Valor = dados.Valor;
        movimento.IdDominioPeriodo = dados.IdDominioPeriodo;
        movimento.DataMovimento = dados.DataMovimento;

        // if (mf.Operacao != null): natureza e histórico padrão da operação de caixa/banco
        if (await cadastro.ObterOperacaoAsync(dados.IdOperacao, cancellationToken) is { } info)
        {
            if (info.IdNatureza is { } natureza)
                movimento.IdNatureza = natureza;
            movimento.Historico = info.TextoHistoricoPadrao;
        }

        // mf.Persist(transacao): o saldo do movimento é gravado logo em seguida, dentro da mesma transação
        var acumulador = new AcumuladorSaldoCaixa();
        var gravado = await persistencia.GravarAsync(movimento, ControleSaldoMovimento.Novo(), persistido: false, acumulador,
            cancellationToken: cancellationToken);
        if (!gravado.IsValid)
            return gravado;

        await saldo.PersistirAsync(acumulador, cancellationToken);
        return ValidationResult.Ok();
    }
}
