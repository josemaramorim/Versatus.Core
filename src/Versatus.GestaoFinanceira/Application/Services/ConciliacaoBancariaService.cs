using Versatus.Framework.Context;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.GestaoFinanceira.Domain.Repositories;

namespace Versatus.GestaoFinanceira.Application.Services;

/// <summary>
/// Regras de servidor da tela de conciliação bancária (E5-T04b2). Origem (legado):
/// <c>aplicativo.gestao.financeira/FConciliacaoBancaria.cs</c> — <c>ValidarFiltroConciliacao</c> (383-422),
/// <c>Filtrar</c> (149-204), <c>FiltrarAdicionar</c> (209-317) e <c>ValidateBaseProcesso</c> (524-537).
/// Matriz: VAL-E5-86..88, 90, 91, OP-E5-42. A gravação da conciliação em lote (OP-E5-41) é o handler da E5-T06;
/// o aviso de data futura (VAL-E5-89) e as mensagens de grade (VAL-E5-92, 93) são só de tela (E5-T09).
/// </summary>
public class ConciliacaoBancariaService(
    IMovimentoFinanceiroRepository repository,
    IDataBloqueioPorta dataBloqueio,
    IContextoExecucao contexto)
{
    public const string RotuloDataBloqueio = "conciliação";

    public const string MsgContaObrigatoria = "Deve ser selecionado conta bancária.";                     // VAL-E5-86
    public const string MsgDataObrigatoria = "Deve ser informado a data de conciliação.";                // VAL-E5-87
    public const string MsgListaVazia = "Não há lançamento(s) para ser(em) conciliado(s).";              // VAL-E5-90
    public const string MsgValorInicialNegativo = "O valor inicial deve ser MAIOR que zero(0).";         // VAL-E5-91
    public const string MsgValorFinalNegativo = "O valor final deve ser MAIOR que zero(0).";             // VAL-E5-91

    /// <summary>ValidarFiltroConciliacao (383-411): conta, data e data de bloqueio "conciliação", nessa ordem.</summary>
    public async Task<ValidationResult> ValidarFiltroAsync(int? idCaixaBanco, DateTime? dataConciliacao,
        CancellationToken cancellationToken = default)
    {
        if (idCaixaBanco is null or 0)
            return Falha(nameof(MovimentoFinanceiro.IdCaixaBanco), MsgContaObrigatoria);                  // VAL-E5-86

        if (dataConciliacao is null || dataConciliacao.Value == DateTime.MinValue)
            return Falha(nameof(MovimentoFinanceiro.DataConciliacao), MsgDataObrigatoria);               // VAL-E5-87

        var bloqueio = await dataBloqueio.ValidarAsync(RotuloDataBloqueio, dataConciliacao.Value, cancellationToken);
        return string.IsNullOrEmpty(bloqueio)
            ? ValidationResult.Ok()
            : Falha(nameof(MovimentoFinanceiro.DataConciliacao), bloqueio);                               // VAL-E5-88
    }

    /// <summary>Filtrar (149-204): valida o filtro e lista os movimentos já conciliados na data (OP-E5-42).</summary>
    public async Task<Result<IReadOnlyList<MovimentoFinanceiro>>> ListarConciliadosAsync(int? idCaixaBanco, DateTime? dataConciliacao,
        CancellationToken cancellationToken = default)
    {
        var valido = await ValidarFiltroAsync(idCaixaBanco, dataConciliacao, cancellationToken);
        if (!valido.IsValid)
            return Result<IReadOnlyList<MovimentoFinanceiro>>.Fail([.. valido.Errors]);

        var lista = await repository.ListarConciliadosAsync(contexto.IdFilial, idCaixaBanco!.Value, dataConciliacao!.Value, cancellationToken);
        return Result<IReadOnlyList<MovimentoFinanceiro>>.Ok(lista);
    }

    /// <summary>FiltrarAdicionar (209-306): valores não negativos (VAL-E5-91) e os movimentos a conciliar (OP-E5-42).</summary>
    public async Task<Result<IReadOnlyList<MovimentoFinanceiro>>> ListarAConciliarAsync(FiltroMovimentoAConciliarDto filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);

        if (filtro.ValorInicial is < 0m)
            return Result<IReadOnlyList<MovimentoFinanceiro>>.Fail(
                new ValidationError(nameof(FiltroMovimentoAConciliarDto.ValorInicial), MsgValorInicialNegativo));
        if (filtro.ValorFinal is < 0m)
            return Result<IReadOnlyList<MovimentoFinanceiro>>.Fail(
                new ValidationError(nameof(FiltroMovimentoAConciliarDto.ValorFinal), MsgValorFinalNegativo));

        var lista = await repository.ListarAConciliarAsync(contexto.IdFilial, filtro, cancellationToken);
        return Result<IReadOnlyList<MovimentoFinanceiro>>.Ok(lista);
    }

    /// <summary>ValidateBaseProcesso (524-537): a grade da conciliação não pode estar vazia (VAL-E5-90).</summary>
    public static ValidationResult ValidarLista(IReadOnlyCollection<int>? idsMovimentos)
        => idsMovimentos is null || idsMovimentos.Count == 0
            ? Falha(nameof(MovimentoFinanceiro.IdMovimentoFinanceiro), MsgListaVazia)
            : ValidationResult.Ok();

    private static ValidationResult Falha(string campo, string mensagem) => ValidationResult.Fail(new ValidationError(campo, mensagem));
}
