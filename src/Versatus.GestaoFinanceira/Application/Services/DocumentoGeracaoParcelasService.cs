using System.Globalization;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Domain.Bases;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Application.Services;

// Origem: gestao.financeira/ParcelaBase.cs (ValidarVencimento:79-130, ValidarVenctoParcelaAlterada:135-176,
// ValidarNumeroParcela:181-269, ValidarValorMinimo:275-291, ValidarValor:318-333, CalcularTotalParcelas:447-481)
// + ParcelaBaseLanguage.cs (itens 1..14) + ItemFinanceiroBase.cs (Dias.set:282, Valor.set:320).
// Cobre (E4-T05c): VAL-E1-12..26 (matriz-rtv.md#E1).
//
// Implementação concreta de GeracaoParcelasService para a parcela do documento: as validações de
// alteração de vencimento, número e valor (no legado, setters da parcela). A geração e o recálculo das
// parcelas pela condição (OP-E1-10, OP-E4-18..21) são da E4-T07 e recusam até lá.
//
// Mensagens: texto exato do legado com o prefixo da exceção —
// CondicaoPagamentoNaoPodeAlterar = "A definição da condição de pagamento não permite alteração {0}.";
// ValorInvalidoException = "Valor inválido.\r\n" + texto; ValidacaoValidar = "{0}".
public class DocumentoGeracaoParcelasService(ICadastroDocumentoConsulta cadastro) : GeracaoParcelasService
{
    public const string MsgCondicaoNaoPermite = "A definição da condição de pagamento não permite alteração {0}.";
    public const string ItemVencimento = "da data de vencimento";                                                     // pbl 1
    public const string ItemNumero = "do número da parcela";                                                         // pbl 2
    public const string ItemValorMinimo = "do valor mínimo da parcela ({0})";                                         // pbl 3
    public const string MsgValorMaiorParcelado = "O valor da parcela é maior ou igual ao valor parcelado";            // pbl 4
    public const string MsgSomaMaiorParcelado = "A soma das parcelas é maior que o valor parcelado";                 // pbl 5
    public const string MsgSomaAtingida = "A soma das parcelas devem ser menores que o valor parcelado";             // pbl 6
    public const string MsgVencimentoInferiorEmissao = "A data de vencimento não pode ser inferior '{0}'.";            // pbl 11
    public const string MsgVencimentoInferiorAnterior = "A data de vencimento não pode ser igual ou inferior '{0}'."; // pbl 13
    public const string MsgNumeroFaixa = "O número da parcela deve ser maior que 0 e menor que 1000. Verifique.";      // pbl 14
    public const string MsgNumeroZero = "O número da parcela deve ser maior que zero (0).";
    public const string MsgNumeroMenorAnterior = "O número da parcela '{0}' informada, deve ser maior que o da parcela anterior ({1}).";
    public const string MsgNumeroRepetido = "Este número de parcela já foi informado.";
    public const string MsgValorNegativo = "O valor da parcela deve ser maior que zero (0).";

    public const string MsgPendenteE4T07 = "Gerar e recalcular as parcelas pela condição de pagamento será implementado na E4-T07.";

    private const string PrefixoValorInvalido = DocumentoValidador.PrefixoValorInvalido;
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    // ---- Uso pelo documento ----------------------------------------------------------------------------

    /// <summary>Monta o contexto da parcela: condição do documento, posição na lista, emissão e valor parcelado.</summary>
    public async Task<ContextoParcelamento> MontarContextoAsync(Documento documento, DocumentoParcela parcela, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documento);
        ArgumentNullException.ThrowIfNull(parcela);

        var condicao = documento.IdCondicaoPagamento == 0
            ? null
            : await cadastro.ObterCondicaoParcelamentoAsync(documento.IdCondicaoPagamento, cancellationToken);

        var parcelas = documento.Parcelas.Cast<ParcelaBase>().ToList();
        return new ContextoParcelamento(parcelas, parcelas.IndexOf(parcela), condicao, documento.DataEmissao, documento.ValorParcelado ?? 0m);
    }

    /// <summary>DataVencimento.set — valida (VAL-E1-13..16) e aplica.</summary>
    public ValidationResult AlterarVencimento(ContextoParcelamento contexto, ParcelaBase parcela, DateTime novoVencimento)
    {
        ArgumentNullException.ThrowIfNull(parcela);
        if (parcela.DataVencimento == novoVencimento)
            return ValidationResult.Ok();

        var resultado = ValidarVencimento(contexto, parcela, novoVencimento);
        if (resultado.IsValid)
            parcela.DataVencimento = novoVencimento;
        return resultado;
    }

    /// <summary>NumeroParcela.set — valida (VAL-E1-17..21), renumera as seguintes e aplica.</summary>
    public ValidationResult AlterarNumero(ContextoParcelamento contexto, ParcelaBase parcela, int novoNumero)
    {
        ArgumentNullException.ThrowIfNull(parcela);
        if (parcela.NumeroParcela == novoNumero)
            return ValidationResult.Ok();

        var resultado = ValidarNumeroParcela(contexto, parcela, novoNumero);
        if (resultado.IsValid)
            parcela.NumeroParcela = novoNumero;
        return resultado;
    }

    /// <summary>Valor.set — valida (VAL-E1-22..26), recalcula o percentual novo e aplica.</summary>
    public ValidationResult AlterarValor(ContextoParcelamento contexto, ParcelaBase parcela, decimal novoValor)
    {
        ArgumentNullException.ThrowIfNull(parcela);
        if (parcela.Valor == novoValor)
            return ValidationResult.Ok();

        var resultado = ValidarValor(contexto, parcela, novoValor);
        if (resultado.IsValid)
            parcela.Valor = novoValor;
        return resultado;
    }

    /// <summary>VAL-E1-12 — ItemFinanceiroBase: valor e dias do item financeiro não podem ser negativos.</summary>
    public static ValidationResult ValidarFaixaItemFinanceiro(decimal valor, int? dias)
        => valor < 0m || dias < 0
            ? Falha("ItensFinanceiros", DocumentoValidador.MsgValorForaFaixa)
            : ValidationResult.Ok();

    // ---- VAL-E1-13..16 ----------------------------------------------------------------------------------

    protected override ValidationResult ValidarVencimento(ContextoParcelamento contexto, ParcelaBase parcela, DateTime novoVencimento)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        var cp = contexto.Condicao;
        if (cp is null)
            return ValidationResult.Ok();

        // VAL-E1-13
        if (cp.Tipo is CondicaoPagtoTipo.FaixaDias or CondicaoPagtoTipo.Semanal)
            return NaoPermite("DataVencimento", ItemVencimento);

        var index = contexto.Indice;
        if (index < 0)
            return ValidationResult.Ok();

        if (cp.AlteraParcelas)
            return ValidarVencimentoParcelaAlterada(contexto, novoVencimento);

        // VAL-E1-14
        if (index == 0 && cp.PrimeiraParcelaAVista)
            return novoVencimento != contexto.DataEmissao ? NaoPermite("DataVencimento", ItemVencimento) : ValidationResult.Ok();

        // VAL-E1-15
        if (index < cp.Parceladas.Count && parcela.DataVencimentoDefinida is { } definida && definida != DateTime.MinValue)
        {
            var dias = Math.Abs((definida - novoVencimento).Days);
            if (dias > cp.Parceladas[index].DiasLiberado)
                return NaoPermite("DataVencimento", ItemVencimento);
        }

        return ValidationResult.Ok();
    }

    protected override ValidationResult ValidarVencimentoParcelaAlterada(ContextoParcelamento contexto, DateTime novoVencimento)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        var index = contexto.Indice;

        if (index == 0)
            return novoVencimento >= contexto.DataEmissao
                ? ValidationResult.Ok()
                : Falha("DataVencimento", PrefixoValorInvalido + string.Format(PtBr, MsgVencimentoInferiorEmissao, Curta(contexto.DataEmissao)));

        if (contexto.Parcelas.Count == 0 || index < 0)
            return ValidationResult.Ok();

        var anterior = contexto.Parcelas[index - 1].DataVencimento;
        return novoVencimento > anterior
            ? ValidationResult.Ok()
            : Falha("DataVencimento", PrefixoValorInvalido + string.Format(PtBr, MsgVencimentoInferiorAnterior, Curta(anterior)));
    }

    // ---- VAL-E1-17..21 ----------------------------------------------------------------------------------

    protected override ValidationResult ValidarNumeroParcela(ContextoParcelamento contexto, ParcelaBase parcela, int novoNumero)
    {
        ArgumentNullException.ThrowIfNull(contexto);

        // VAL-E1-17
        if (novoNumero == 0)
            return Falha("NumeroParcela", MsgNumeroZero);

        var cp = contexto.Condicao;
        if (cp is null)
            return ValidationResult.Ok();

        // VAL-E1-18
        if (!cp.AlteraNroParcela)
            return NaoPermite("NumeroParcela", ItemNumero);

        // VAL-E1-19
        if (novoNumero < 0 || novoNumero >= 1000)
            return Falha("NumeroParcela", PrefixoValorInvalido + MsgNumeroFaixa);

        var lista = contexto.Parcelas;
        for (var i = 0; i < lista.Count; i++)
        {
            var pb = lista[i];
            if (ReferenceEquals(pb, parcela))
            {
                // VAL-E1-20 — só fora da 1ª parcela; na 1ª o legado sai do laço (sem checar repetição).
                if (i > 0 && novoNumero < lista[i - 1].NumeroParcela)
                    return Falha("NumeroParcela", string.Format(PtBr, MsgNumeroMenorAnterior, novoNumero, lista[i - 1].NumeroParcela));

                if (i == 0)
                    break;
            }

            // VAL-E1-21
            if (pb.NumeroParcela == novoNumero && !ReferenceEquals(pb, parcela))
                return Falha("NumeroParcela", MsgNumeroRepetido);
        }

        // Renumera as parcelas seguintes a partir do número informado (SetNumeroParcela, sem validar).
        var indice = -1;
        var numero = 0;
        for (var i = 0; i < lista.Count; i++)
        {
            if (ReferenceEquals(lista[i], parcela))
            {
                indice = i;
                numero = novoNumero;
            }

            if (indice < 0)
                continue;

            if (i > indice)
                lista[i].NumeroParcela = ++numero;
        }

        return ValidationResult.Ok();
    }

    // ---- VAL-E1-22..26 ----------------------------------------------------------------------------------

    protected override ValidationResult ValidarValorMinimo(ContextoParcelamento contexto, decimal novoValor)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        var cp = contexto.Condicao;
        if (cp is null || cp.AlteraParcelas)
            return ValidationResult.Ok();

        // Fora das regras parceladas o legado quebrava no índice (cp.Parceladas[index]); aqui não valida.
        var index = contexto.Indice;
        if (index < 0 || index >= cp.Parceladas.Count)
            return ValidationResult.Ok();

        var regra = cp.Parceladas[index];
        if (regra.PercentualValorMinimo == 0m)
            return ValidationResult.Ok();

        var valorMinimo = CalcularValorMinimo(contexto.ValorParcelamento, regra.PercentualDivisao, regra.PercentualValorMinimo);
        return valorMinimo == 0m || novoValor < valorMinimo
            ? NaoPermite("Valor", string.Format(PtBr, ItemValorMinimo, ((double)valorMinimo).ToString(PtBr)))
            : ValidationResult.Ok();
    }

    protected override ValidationResult ValidarValor(ContextoParcelamento contexto, ParcelaBase parcela, decimal novoValor)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(parcela);

        // VAL-E1-23
        if (novoValor < 0m)
            return Falha("Valor", MsgValorNegativo);

        // VAL-E1-22
        var minimo = ValidarValorMinimo(contexto, novoValor);
        if (!minimo.IsValid)
            return minimo;

        // VAL-E1-24..26
        var total = CalcularTotalParcelas(contexto, novoValor);
        if (!total.IsValid)
            return total;

        parcela.PercentualDivisaoNovo = CalcularPercentualNovo(novoValor, contexto.ValorParcelamento);
        return ValidationResult.Ok();
    }

    /// <summary>
    /// ParcelaBase.CalcularTotalParcelas:447-481, transcrito sem refatorar: soma as parcelas ANTERIORES à alterada
    /// (o ramo <c>i == index</c> do laço nunca executa) e recusa quando essa soma já atinge o valor parcelado.
    /// </summary>
    private static ValidationResult CalcularTotalParcelas(ContextoParcelamento contexto, decimal valorParcela)
    {
        var lista = contexto.Parcelas;
        if (lista.Count == 0)
            return ValidationResult.Ok();

        var valorParcelado = contexto.ValorParcelamento;

        // VAL-E1-24
        if (valorParcela > valorParcelado)
            return Falha("Valor", PrefixoValorInvalido + MsgValorMaiorParcelado);

        var index = contexto.Indice;
        var total = 0m;
        for (var i = 0; i < index; i++)
        {
            // VAL-E1-25
            if (total > valorParcelado)
                return Falha("Valor", PrefixoValorInvalido + MsgSomaMaiorParcelado);

            total += i == index ? valorParcela : lista[i].Valor;
        }

        total = ArredondamentoFinanceiro.Arredondar(total, 2);

        // VAL-E1-26
        if (total == valorParcelado && index < lista.Count)
            return Falha("Valor", PrefixoValorInvalido + MsgSomaAtingida);

        // VAL-E1-25
        return total > valorParcelado
            ? Falha("Valor", PrefixoValorInvalido + MsgSomaMaiorParcelado)
            : ValidationResult.Ok();
    }

    // ---- Membros da base que são de outras tarefas ------------------------------------------------------

    /// <summary>VAL-E1-27 — a regra da conta corrente está no CaixaBancoService (E3-T05); na parcela, E4-T07.</summary>
    protected override ValidationResult ValidarCaixaBanco(ParcelaBase parcela)
        => Falha("IdCaixaBancoParcela", MsgPendenteE4T07);

    /// <summary>OP-E1-10 — E4-T07.</summary>
    protected override IReadOnlyList<ParcelaBase> Rebalancear(IReadOnlyList<ParcelaBase> parcelas, int indiceAlterado, decimal valorParcelamentoTotal)
        => throw new NotSupportedException(MsgPendenteE4T07);

    // ---- Apoio ------------------------------------------------------------------------------------------

    private static ValidationResult NaoPermite(string campo, string item)
        => Falha(campo, string.Format(PtBr, MsgCondicaoNaoPermite, item));

    private static string Curta(DateTime data) => data.ToString("d", PtBr);

    private static ValidationResult Falha(string campo, string mensagem) => ValidationResult.Fail(new ValidationError(campo, mensagem));
}
