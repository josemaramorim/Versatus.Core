using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Application.Services;

/// <param name="RateioInformado">O pedido traz rateio (porta pendente do MOD-02, VAL-E5-20).</param>
/// <param name="TipoTransferencia">Origem/Destino quando o movimento é de uma transferência (E5-T06c).</param>
public sealed record GravacaoMovimentoOpcoes(bool RateioInformado = false, TransferenciaTipo? TipoTransferencia = null);

// Origem: servidor/objeto de negócio/gestao.financeira/MovimentoFinanceiro.cs — ExecutarPersistir (197-214),
// PersistirDominioPeriodo (219-235), ExecutarPersistirSaldo (240-244), PersitirMovtoEntidade (249-267),
// PersistirAdiantamento (272-291), PermiteGerarRateio (296-325), ExecutarExcluir (360-369), ExcluiDominioPeriodo
// (502-519), ExecutarExcluirSaldo (483-497); a fábrica do legado (servidor.factory/Factory.cs:SetMovimentoPeriodo
// 176-197) para o período do movimento novo. Cobre (E5-T06b): OP-E5-01, 02, 03, 09, 15, 17, 18;
// (E5-T06c) OP-E5-04 — PersistirConciliacao (2027-2061).
//
// Roda dentro da transação do chamador (o handler ou o lançamento do domínio). O saldo do caixa/banco vai para o
// acumulador da transação: o legado o grava no Committing (OP-E5-10); quem chama grava com
// SaldoCaixaBancoPersistencia.PersistirAsync antes do commit.
//
// Portas pendentes (decisões do usuário, 2026-12-24/27 — mesma política do E4): o movimento de entidade (MOD-02) e o
// adiantamento (E10) só existem com LancaMovtoEntidade, que é recusado antes de gravar qualquer coisa; o rateio do
// MOD-02 recusa quando o pedido traz rateio, quando a operação tem regra (VAL-E5-20) e, na alteração e na exclusão,
// quando o movimento tem rateio gravado.
public sealed class MovimentoFinanceiroPersistencia(
    MovimentoFinanceiroService servico,
    IMovimentoFinanceiroRepository repository,
    IMovimentoCadastroConsulta cadastro,
    IFormaPagamentoCadastroConsulta formas,
    IPeriodosAbertosService periodosAbertos,
    DominioPeriodoFormaPagtoService periodoFormaPagto,
    IDominioPeriodoRepository dominioPeriodo,
    ICaixaBancoRepository caixaBancoRepository,
    IGeradorSequencial geradorSequencial,
    IContextoExecucao contexto)
{
    /// <summary>[AutoSequencial("IdMovimentoFinanceiro", SequencialTipo.Filial)] — o nome do objeto, como nas demais tabelas.</summary>
    public const string NomeSequencial = "MovimentoFinanceiro";

    public const string MsgMovtoEntidadePendente =
        "Lançar movimento de entidade depende do movimento de entidade do MOD-02 (e do adiantamento do E10), ainda não migrados.";
    public const string MsgRateioGravado = "O movimento tem rateio gravado: regravar o rateio depende do rateio do MOD-02, ainda não migrado.";
    public const string MsgRateioExclusao = "O movimento tem rateio gravado: excluir o rateio depende do rateio do MOD-02, ainda não migrado.";
    public const string MsgSemFormaDinheiro = "Forma de pagamento do tipo Dinheiro não encontrada.";

    /// <summary>Q27 (decisão do usuário, 2026-12-27 — E5-T06c): o legado gera o item de conciliação em 01/01/0001 e a gravação falha.</summary>
    public const string MsgDesconciliarSemDataAnterior = "Não foi possível desconciliar o movimento: data da conciliação anterior não informada.";

    /// <summary>
    /// Factory.SetMovimentoPeriodo (176-197), que o legado aplica ao instanciar o movimento: com período que não seja
    /// NaoAplicavel nem Fechado, o movimento novo nasce no período logado (sem período logado, nada muda).
    /// </summary>
    public async Task AplicarPeriodoNovoAsync(MovimentoFinanceiro movimento, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(movimento);

        var status = await periodosAbertos.ValidarPeriodoAbertoAsync(cancellationToken);
        if (status is PeriodoStatus.NaoAplicavel or PeriodoStatus.Fechado)
            return;

        var periodo = await periodosAbertos.RetornarIdPeriodoAsync(cancellationToken);
        if (periodo.IsSuccess && periodo.Value is { } id)
            movimento.IdDominioPeriodo = id;
    }

    /// <summary>
    /// Factory.SetMovimentoPeriodo inteiro (176-197), como o legado ao instanciar um movimento para a tela (E5-T09a, FM-B1):
    /// o período logado (como <see cref="AplicarPeriodoNovoAsync"/>) e, em seguida, <c>IdCaixaBanco =
    /// PeriodosAbertos.RetornarIdCaixaBanco</c> (192-196) — inclusive sem domínio (NaoAplicavel/Fechado). Só quando o
    /// período aplicável não tem id o legado sai antes (186-187) e a conta não muda. Não usar na gravação: lá a conta
    /// escolhida pelo usuário já está no movimento.
    /// </summary>
    public async Task AplicarMovimentoPeriodoAsync(MovimentoFinanceiro movimento, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(movimento);

        var status = await periodosAbertos.ValidarPeriodoAbertoAsync(cancellationToken);
        if (status is not (PeriodoStatus.NaoAplicavel or PeriodoStatus.Fechado))
        {
            var periodo = await periodosAbertos.RetornarIdPeriodoAsync(cancellationToken);
            if (!periodo.IsSuccess || periodo.Value is not { } id)
                return;
            movimento.IdDominioPeriodo = id;
        }

        movimento.IdCaixaBanco = await periodosAbertos.RetornarIdCaixaBancoAsync(cancellationToken);
    }

    /// <summary>
    /// OP-E5-01 (novo) / OP-E5-02 (gravado). <paramref name="controle"/>: <see cref="ControleSaldoMovimento.Novo"/> ou
    /// <see cref="ControleSaldoMovimento.Carregado"/> do movimento como estava gravado.
    /// </summary>
    public async Task<ValidationResult> GravarAsync(MovimentoFinanceiro movimento, ControleSaldoMovimento controle, bool persistido,
        AcumuladorSaldoCaixa acumulador, GravacaoMovimentoOpcoes? opcoes = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(movimento);
        ArgumentNullException.ThrowIfNull(controle);
        ArgumentNullException.ThrowIfNull(acumulador);
        opcoes ??= new GravacaoMovimentoOpcoes();

        // Movimento de entidade (OP-E5-17) e adiantamento (OP-E5-18): portas pendentes
        if (movimento.LancaMovtoEntidade)
            return Falha(nameof(MovimentoFinanceiro.LancaMovtoEntidade), MsgMovtoEntidadePendente);

        // Validate (VAL-E5-01..20, nessa ordem; sem VAL-E5-06/07 no gravado — Q4)
        var validacao = await servico.ValidarAsync(movimento,
            new OpcoesValidacaoMovimento(persistido, opcoes.TipoTransferencia, opcoes.RateioInformado), cancellationToken);
        if (!validacao.IsValid)
            return validacao;

        // Q27: desconciliado sem a data da conciliação anterior — o item de conciliação iria para 01/01/0001
        if (persistido && controle.ConciliadoCarregado && !movimento.Conciliado && controle.DataConciliacaoAnterior is null)
            return Falha(nameof(MovimentoFinanceiro.DataConciliacao), MsgDesconciliarSemDataAnterior);

        // PersistirRateio só se PermiteGerarRateio (296-325). No gravado ele termina em RateioMovto.PermitePersistirRateio,
        // verdadeiro quando o rateio carregado tem a origem do movimento — o rateio gravado dele. Regravá-lo depende do MOD-02.
        if (persistido && await repository.ExisteRateioAsync(movimento, cancellationToken))
            return Falha("Rateio", MsgRateioGravado);

        // OnBeforeExecutarPersistir (OP-E5-06)
        await servico.PrepararGravacaoAsync(movimento, persistido, cancellationToken);

        if (!persistido)
        {
            movimento.IdMovimentoFinanceiro = await geradorSequencial.ProximoAsync(NomeSequencial, SequencialTipo.Filial, cancellationToken);
            // ObjectGenerator sem origem geradora: a origem é o próprio movimento
            if (movimento.IdOrigem is null or 0)
                movimento.IdOrigem = movimento.IdMovimentoFinanceiro;
            await repository.AddAsync(movimento, cancellationToken);
        }

        // INSERT/UPDATE FINMOVIMENTO — um comando só (a trigger trata uma linha por comando, DÚVIDA-E5-5)
        await repository.SaveChangesAsync(cancellationToken);

        // Persitir lançamento avulso qdo trabalha com domínio (OP-E5-15)
        var periodo = await PersistirDominioPeriodoAsync(movimento, persistido, cancellationToken);
        if (!periodo.IsValid)
            return periodo;

        // ExecutarPersistirSaldo (OP-E5-10)
        SaldoCaixaBancoCalculo.ValidarControleSaldo(movimento, controle, persistido);
        await RegistrarSaldoAsync(movimento, controle, acumulador, 1, cancellationToken);

        // Atualizando o indicador de conciliado carregado
        SaldoCaixaBancoCalculo.ConcluirGravacao(movimento, controle);
        return ValidationResult.Ok();
    }

    /// <summary>
    /// OP-E5-03 — ExecutarExcluir: ValidarExclusaoMovtoFinanceiro (com período aberto e do logado, apaga as linhas do
    /// período geradas pelo movimento) → movimento de entidade → adiantamento → saldo (subtrai) → DELETE.
    /// <paramref name="permiteSempre"/>: Remove(allowRemove) ou movimento de cheque emitido (OP-E5-09).
    /// </summary>
    public async Task<ValidationResult> ExcluirAsync(MovimentoFinanceiro movimento, ControleSaldoMovimento controle, AcumuladorSaldoCaixa acumulador,
        bool permiteSempre = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(movimento);
        ArgumentNullException.ThrowIfNull(controle);
        ArgumentNullException.ThrowIfNull(acumulador);

        if (movimento.LancaMovtoEntidade)
            return Falha(nameof(MovimentoFinanceiro.LancaMovtoEntidade), MsgMovtoEntidadePendente);

        // base.ExecutarExcluir → ExcluirRateio
        if (await repository.ExisteRateioAsync(movimento, cancellationToken))
            return Falha("Rateio", MsgRateioExclusao);

        var validacao = await servico.ValidarExclusaoAsync(movimento, permiteSempre || movimento.IdProcessoOrigem == ProcessoOrigem.MovimentoChequeEmitido,
            cancellationToken);
        if (!validacao.IsValid)
            return validacao;

        // ExcluiDominioPeriodo: o único caminho da validação que chega aqui com período é o período aberto do logado
        if (movimento.IdDominioPeriodo is { } idPeriodo && await periodosAbertos.ValidarPeriodoAbertoAsync(cancellationToken) == PeriodoStatus.Aberto)
        {
            foreach (var forma in await dominioPeriodo.ListarFormasPagtoPorOrigemAsync(contexto.IdFilial, idPeriodo, movimento.IdMovimentoFinanceiro,
                         ProcessoOrigem.CaixaBanco, cancellationToken))
            {
                var tipo = (await formas.ObterFormaPagamentoAsync(forma.IdFormaPagamento, cancellationToken))?.Tipo ?? FormaPagtoTipo.Dinheiro;
                await periodoFormaPagto.ExcluirAsync(forma, tipo, cancellationToken);
            }
        }

        // ExecutarExcluirSaldo
        SaldoCaixaBancoCalculo.ExecutarExcluirSaldo(movimento, controle);
        await RegistrarSaldoAsync(movimento, controle, acumulador, -1, cancellationToken);

        // DELETE FINMOVIMENTO — um comando só
        await repository.DeleteAsync(movimento, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        return ValidationResult.Ok();
    }

    /// <summary>
    /// OP-E5-04 — PersistirConciliacao (2027-2061): marca (concilia) ou desmarca (desconcilia) um movimento gravado e
    /// carregado para edição. Só as colunas da conciliação mudam (o EF grava só as colunas alteradas, como o UPDATE do
    /// legado), num comando só; depois o saldo vai para o acumulador (ExecutarPersistirSaldo). Sem Validate, como o
    /// legado. Estado igual ao gravado: nada a fazer.
    /// </summary>
    public async Task<ValidationResult> ConciliarAsync(MovimentoFinanceiro movimento, bool marcado, DateTime dataConciliacao,
        AcumuladorSaldoCaixa acumulador, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(movimento);
        ArgumentNullException.ThrowIfNull(acumulador);

        var controle = ControleSaldoMovimento.Carregado(movimento);
        if (controle.ConciliadoCarregado == marcado)
            return ValidationResult.Ok();

        if (!marcado)
        {
            // this.DataConciliacaoAnterior = this.DataConciliacao (2039); sem ela, Q27
            if (movimento.DataConciliacao is null)
                return Falha(nameof(MovimentoFinanceiro.DataConciliacao), MsgDesconciliarSemDataAnterior);
            controle.DataConciliacaoAnterior = movimento.DataConciliacao;
        }

        movimento.Conciliado = marcado;
        // DATACONCILIACAO = data | NULL
        movimento.DataConciliacao = marcado ? dataConciliacao.Date : null;
        if (marcado)
        {
            movimento.DataEfetivacaoConciliacao = DateTime.Today;
            movimento.HoraEfetivacaoConciliacao = DateTime.Now;
            movimento.IdUsuarioEfetivacaoConciliacao = contexto.IdUsuario;
        }
        else
        {
            movimento.DataDesconciliacao = DateTime.Today;
            movimento.HoraDesconciliacao = DateTime.Now;
            movimento.IdUsuarioDesconciliacao = contexto.IdUsuario;
        }

        // UPDATE FINMOVIMENTO — um comando por movimento (a trigger trata uma linha por comando, DÚVIDA-E5-5)
        await repository.SaveChangesAsync(cancellationToken);

        // ExecutarPersistirSaldo(IsPersisted = true)
        SaldoCaixaBancoCalculo.ValidarControleSaldo(movimento, controle, persistido: true);
        await RegistrarSaldoAsync(movimento, controle, acumulador, 1, cancellationToken);
        SaldoCaixaBancoCalculo.ConcluirGravacao(movimento, controle);
        return ValidationResult.Ok();
    }

    // PersistirDominioPeriodo (219-235): só o novo, com período Aberto, origem CaixaBanco e conta caixa — a linha da
    // forma Dinheiro no período do movimento (DominioPeriodoFormaPagto.Assimilar(IMovimentoFinanceiro), OP-E2-12 (b)).
    private async Task<ValidationResult> PersistirDominioPeriodoAsync(MovimentoFinanceiro movimento, bool persistido, CancellationToken cancellationToken)
    {
        if (persistido)
            return ValidationResult.Ok();

        if (await periodosAbertos.ValidarPeriodoAbertoAsync(cancellationToken) != PeriodoStatus.Aberto)
            return ValidationResult.Ok();

        var caixa = await caixaBancoRepository.ObterAsync(movimento.IdCaixaBanco, movimento.IdFilial, cancellationToken);
        if (movimento.IdProcessoOrigem != ProcessoOrigem.CaixaBanco || caixa?.TipoConta != ContaTipo.Caixa)
            return ValidationResult.Ok();

        var dinheiro = await formas.ObterFormaPagamentoDoTipoAsync(FormaPagtoTipo.Dinheiro, cancellationToken);
        if (dinheiro is null)
            return Falha(nameof(MovimentoFinanceiro.IdCaixaBanco), MsgSemFormaDinheiro);   // VAL-E5-06 já recusa antes

        // dominioPeriodo.Id = Convert.ToInt32(mf.IdDominioPeriodo): null vira 0
        var forma = await periodoFormaPagto.MontarAsync(dinheiro.IdFormaPagamento, movimento.Valor, movimento.IdNatureza,
            movimento.IdMovimentoFinanceiro, ProcessoOrigem.CaixaBanco, movimento.IdDominioPeriodo ?? 0, cancellationToken);
        if (!forma.IsSuccess)
            return ValidationResult.Fail([.. forma.Errors]);

        await periodoFormaPagto.GravarAsync(forma.Value!, FormaPagtoTipo.Dinheiro, cancellationToken);
        return ValidationResult.Ok();
    }

    // SaldoManager.AdicionarSaldo / SubtrairSaldo → SaldoCaixaHelper (MovimentoFinanceiro e MovtoFinanceiroCheque)
    private async Task RegistrarSaldoAsync(MovimentoFinanceiro movimento, ControleSaldoMovimento controle, AcumuladorSaldoCaixa acumulador, int index,
        CancellationToken cancellationToken)
    {
        var operacao = await cadastro.ObterOperacaoAsync(movimento.IdOperacao, cancellationToken);
        var operacaoBanco = operacao?.IdTipoOperacao == (int)OperacaoTipo.Banco;
        var cheque = movimento.IdProcessoOrigem == ProcessoOrigem.MovimentoChequeEmitido;   // MovtoFinanceiroCheque (OP-E5-09)
        acumulador.Registrar(movimento, controle, operacaoBanco, cheque, operacaoBanco && operacao!.LancaConciliado, index);
    }

    private static ValidationResult Falha(string campo, string mensagem) => ValidationResult.Fail(new ValidationError(campo, mensagem));
}
