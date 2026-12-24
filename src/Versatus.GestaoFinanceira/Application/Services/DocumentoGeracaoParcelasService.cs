using System.Globalization;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.Framework.Context;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Domain.Bases;
using Versatus.GestaoFinanceira.Domain.Documentos;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Application.Services;

// Origem: gestao.financeira/ParcelaBase.cs (ValidarVencimento:79-130, ValidarVenctoParcelaAlterada:135-176,
// ValidarNumeroParcela:181-269, ValidarValorMinimo:275-291, ValidarValor:318-333, CalcularTotalParcelas:447-481)
// + ParcelaBaseLanguage.cs (itens 1..14) + ItemFinanceiroBase.cs (Dias.set:282, Valor.set:320).
// Cobre (E4-T05c): VAL-E1-12..26 (matriz-rtv.md#E1).
// Cobre (E4-T07a1): OP-E4-18..21 (matriz-rot.md#E4-parcela) — ParcelaBaseLista.cs (SetInfoParcela:62-82,
// Add:203-225, AddParcela:453-480, SetPortadorParcela:528-541, SetCobrancaParcela:555-587 e 637-650,
// SetParcelasCondicaoPagto:678-706, RecalcularValorParcela:711-763, RetornarDataVecto:843-859) +
// DocumentoParcelaLista.cs (GetPortadorDefaultParcela:173-184, GetFormaCobrancaDefaultParcela:190-202,
// AddPortadorParcela:207-210, AddFormaCobrancaParcela:215-218) + ParcelaBase.SetParcela:709-715 +
// DocumentoParcela():71-79.
//
// Implementação concreta de GeracaoParcelasService para a parcela do documento: as validações de
// alteração de vencimento, número e valor (no legado, setters da parcela) e a geração, inclusão,
// recálculo e propagação das parcelas pela condição de pagamento. As fórmulas são as de
// CondicaoPagamentoCalculo (CALC-E4-20/26) e CalculoDocumentoFinanceiro (CALC-E4-17..19).
//
// Mensagens: texto exato do legado com o prefixo da exceção —
// CondicaoPagamentoNaoPodeAlterar = "A definição da condição de pagamento não permite alteração {0}.";
// ValorInvalidoException = "Valor inválido.\r\n" + texto; ValidacaoValidar = "{0}".
public class DocumentoGeracaoParcelasService(
    ICadastroDocumentoConsulta cadastro,
    ICalendarioConsulta calendario,
    IParametroRepository parametroRepository,
    IContextoExecucao contexto) : GeracaoParcelasService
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

    /// <summary>Parametros.ContaBancoPadrao (SetCobrancaParcela com setCaixaBanco).</summary>
    public const string ParametroContaBancoPadrao = "ContaBancoPadrao";

    /// <summary>StatusEnvioMailNFE.AguardandoEnvio — o legado cria a parcela com este status (DocumentoParcela():78).</summary>
    public const int StatusEnvioAguardandoEnvio = 912;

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

    // ---- OP-E4-18..21 ------------------------------------------------------------------------------------

    /// <summary>DocumentoParcela() do legado: ativa, sem boleto/remessa, Aberto, Normal, e-mail aguardando envio.</summary>
    public static DocumentoParcela NovaParcela(Documento documento)
    {
        ArgumentNullException.ThrowIfNull(documento);
        return new DocumentoParcela
        {
            IdFilial = documento.IdFilial,
            IdDocumento = documento.IdDocumento,
            Ativo = true,
            Boleto = false,
            Remessa = false,
            IdSituacao = SituacaoDocumento.Aberto,
            TipoRegistro = RegistroDocumentoTipo.Normal,
            StatusEnvioEmailBoleto = StatusEnvioAguardandoEnvio,
        };
    }

    /// <summary>
    /// OP-E4-18 — ParcelaBaseLista.SetParcelasCondicaoPagto: limpa as parcelas; sem condição, ou condição que
    /// altera parcelas, fica sem parcelas; senão gera pela condição (CALC-E4-26), inclui cada uma com número
    /// sequencial e arredonda a diferença (CALC-E4-17). <c>InsertParcelaVista()</c> é false no documento.
    /// </summary>
    public async Task<ValidationResult> GerarPelaCondicaoAsync(Documento documento, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documento);

        documento.LimparParcelas();

        var condicoes = await ObterCondicoesAsync(documento, cancellationToken);
        if (condicoes is null || condicoes.Value.Parcelamento.AlteraParcelas)
            return ValidationResult.Ok();

        var (cp, geracao) = condicoes.Value;

        var valorParcelado = documento.ValorParcelado ?? 0m;
        IReadOnlyList<ParcelaCondicao>? novas;
        try
        {
            novas = await ComFeriadosAsync(ehFeriado => CondicaoPagamentoCalculo.GerarParcela(geracao, valorParcelado, documento.DataEmissao, ehFeriado),
                cancellationToken);
        }
        catch (InvalidOperationException e) when (e.Message == CondicaoPagamentoCalculo.MsgSemanalSemDia)
        {
            return Falha("IdCondicaoPagamento", e.Message);   // DÚVIDA-E4-12
        }

        if (novas is null)
            return ValidationResult.Ok();

        foreach (var nova in novas)
        {
            // AddParcela(vencimento, valor, 0, …): número pela posição; vencimento já informado (RetornarDataVecto devolve o mesmo).
            var parcela = NovaParcela(documento);
            documento.AdicionarParcela(parcela);
            SetInfoParcela(documento.Parcelas, documento.Parcelas.Count - 1, parcela);
            SetParcela(parcela, nova.Vencimento, nova.Valor, liquidada: false);
        }

        return ArredondarParcela(documento, cp.Arredondamento);
    }

    /// <summary>
    /// OP-E4-19 — ParcelaBaseLista.Add de uma parcela NÃO gravada: número = anterior + 1; valor = restante
    /// (CALC-E4-18); vencimento = RetornarDataVecto (CALC-E4-20); portador e forma de cobrança = os da última
    /// parcela já na lista (a própria nova), se informados, senão os do documento.
    /// </summary>
    public async Task<DocumentoParcela> AdicionarParcelaAsync(Documento documento, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documento);

        var anteriores = documento.Parcelas.Select(p => p.Valor).ToList();
        var parcela = NovaParcela(documento);
        documento.AdicionarParcela(parcela);
        var index = documento.Parcelas.Count - 1;
        SetInfoParcela(documento.Parcelas, index, parcela);

        var valor = CalculoDocumentoFinanceiro.ValorParcelaNova(documento.ValorParcelado ?? 0m, anteriores);
        var geracao = documento.IdCondicaoPagamento == 0 ? null : await cadastro.ObterCondicaoGeracaoAsync(documento.IdCondicaoPagamento, cancellationToken);
        var vencimentos = documento.Parcelas.Select(p => p.DataVencimento).ToList();
        var vencimento = await ComFeriadosAsync(ehFeriado => CondicaoPagamentoCalculo.RetornarDataVecto(geracao, index, DateTime.MinValue,
            documento.DataEmissao, vencimentos, ehFeriado), cancellationToken);
        SetParcela(parcela, vencimento, valor, parcela.ParcelaLiquidada);

        // GetPortadorDefaultParcela / GetFormaCobrancaDefaultParcela olham this[Count - 1] — a própria parcela nova.
        parcela.IdPortador = parcela.IdPortador > 0 ? parcela.IdPortador : documento.IdPortador;
        parcela.IdFormaCobrancaParcela = parcela.IdFormaCobrancaParcela > 0 ? parcela.IdFormaCobrancaParcela : documento.IdFormaCobranca;
        return parcela;
    }

    /// <summary>
    /// OP-E4-20 — ParcelaBaseLista.RecalcularValorParcela (CALC-E4-19, com o arredondamento CALC-E4-17).
    /// Valor negativo: recusa sem alterar as parcelas (a exceção do legado).
    /// </summary>
    public async Task<ValidationResult> RecalcularAsync(Documento documento, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documento);
        if (documento.Parcelas.Count == 0)
            return ValidationResult.Ok();

        var condicoes = await ObterCondicoesAsync(documento, cancellationToken);
        CalculoDocumentoFinanceiro.CondicaoRecalculo? recalculo = null;
        if (condicoes is { } c)
            recalculo = new CalculoDocumentoFinanceiro.CondicaoRecalculo(c.Parcelamento.AlteraParcelas, c.Geracao.Tipo,
                c.Geracao.TipoDivisao == DivisaoParcelamentoTipo.Percentual, c.Geracao.QuantidadeParcela,
                [.. c.Geracao.Parceladas.Select(regra => regra.PercentualDivisao)], c.Geracao.Arredondamento);

        var valores = documento.Parcelas.Select(p => p.Valor).ToList();
        var r = CalculoDocumentoFinanceiro.RecalcularValorParcela(recalculo, documento.ValorParcelado ?? 0m, valores);
        if (r.ValorNegativo)
            return Falha("Valor", CalculoDocumentoFinanceiro.MensagemValorNegativo);

        if (r.Recalculou)
            for (var i = 0; i < valores.Count; i++)
                documento.Parcelas[i].Valor = valores[i];

        return ValidationResult.Ok();
    }

    /// <summary>
    /// OP-E4-21 — Documento.SetPortadorParcela → ParcelaBaseLista.SetPortadorParcela: todas as parcelas recebem o
    /// portador; <c>-1</c> mantém o de cada parcela; <c>0</c> limpa.
    /// </summary>
    public static void PropagarPortador(Documento documento, int idPortador)
    {
        ArgumentNullException.ThrowIfNull(documento);
        foreach (var parcela in documento.Parcelas)
        {
            var id = idPortador != -1 ? idPortador : parcela.IdPortador;
            parcela.IdPortador = id;   // AddPortadorParcela: null/0 → 0
        }
    }

    /// <summary>
    /// OP-E4-21 — Documento.SetFormaCobrancaParcela → ParcelaBaseLista.SetCobrancaParcela(IFormaCobranca): com
    /// forma informada, cada parcela recebe a forma e, se ela não é depósito, perde os dados da conta do
    /// favorecido (AssimlarParcelaConta(dp, null)). Forma 0: não faz nada.
    /// </summary>
    public async Task PropagarFormaCobrancaAsync(Documento documento, int idFormaCobranca, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documento);
        if (idFormaCobranca <= 0)
            return;

        var tipo = await cadastro.ObterTipoFormaCobrancaAsync(idFormaCobranca, cancellationToken);
        if (tipo is null)
            return;

        foreach (var parcela in documento.Parcelas)
        {
            if (tipo != FormaCobrancaTipo.Deposito)
                LimparContaFavorecido(parcela);

            parcela.IdFormaCobrancaParcela = idFormaCobranca;
        }
    }

    /// <summary>
    /// OP-E4-21 — ParcelaBaseLista.SetCobrancaParcela(object, bool setCaixaBanco): <c>-1</c> mantém a forma de cada
    /// parcela, <c>0</c> limpa; com <paramref name="setCaixaBanco"/>, a parcela cuja forma (antes da troca) é
    /// boleto recebe a conta do parâmetro ContaBancoPadrao e as demais ficam sem conta.
    /// </summary>
    public async Task PropagarCobrancaAsync(Documento documento, int idFormaCobranca, bool setCaixaBanco, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documento);

        int? idContaPadrao = null;
        if (setCaixaBanco)
        {
            var valor = await parametroRepository.GetParametroValorAsync(ParametroContaBancoPadrao, contexto.IdEmpresa, contexto.IdFilial, cancellationToken);
            if (int.TryParse(valor, out var idConta) && idConta > 0)
                idContaPadrao = idConta;
        }

        foreach (var parcela in documento.Parcelas)
        {
            if (setCaixaBanco)
            {
                parcela.IdCaixaBancoParcela = null;
                if (parcela.IdFormaCobrancaParcela > 0
                    && await cadastro.ObterTipoFormaCobrancaAsync(parcela.IdFormaCobrancaParcela, cancellationToken) == FormaCobrancaTipo.Boleto)
                    parcela.IdCaixaBancoParcela = idContaPadrao;
            }

            var id = idFormaCobranca != -1 ? idFormaCobranca : parcela.IdFormaCobrancaParcela;
            parcela.IdFormaCobrancaParcela = id;   // AddFormaCobrancaParcela: null/0 → 0
        }
    }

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

    /// <summary>A condição do documento nos dois recortes que a geração usa (null sem condição ou inexistente).</summary>
    private async Task<(CondicaoParcelamento Parcelamento, CondicaoGeracao Geracao)?> ObterCondicoesAsync(Documento documento,
        CancellationToken cancellationToken)
    {
        if (documento.IdCondicaoPagamento == 0)
            return null;

        var cp = await cadastro.ObterCondicaoParcelamentoAsync(documento.IdCondicaoPagamento, cancellationToken);
        var geracao = await cadastro.ObterCondicaoGeracaoAsync(documento.IdCondicaoPagamento, cancellationToken);
        return cp is null || geracao is null ? null : (cp, geracao);
    }

    /// <summary>
    /// O cálculo da condição pergunta os feriados de forma síncrona (AcessoGlobalFactory.VerificarDataFeriado);
    /// a porta do calendário é assíncrona. Executa o cálculo, busca os feriados das datas perguntadas que ainda
    /// não conhece e repete até nenhuma data nova ser perguntada — o resultado final só usou datas conhecidas.
    /// </summary>
    private async Task<T> ComFeriadosAsync<T>(Func<Func<DateTime, bool>, T> calculo, CancellationToken cancellationToken)
    {
        var conhecidos = new Dictionary<DateTime, bool>();
        while (true)
        {
            var novos = new HashSet<DateTime>();
            var resultado = calculo(data =>
            {
                if (conhecidos.TryGetValue(data.Date, out var feriado))
                    return feriado;
                novos.Add(data.Date);
                return false;
            });

            if (novos.Count == 0)
                return resultado;

            foreach (var data in novos)
                conhecidos[data] = await calendario.EhFeriadoAsync(data, cancellationToken);
        }
    }

    /// <summary>ParcelaBaseLista.SetInfoParcela(index, 0, true, pb): número = posição + 1, ou o da anterior + 1.</summary>
    private static void SetInfoParcela(IReadOnlyList<DocumentoParcela> parcelas, int index, DocumentoParcela parcela)
    {
        int numParcela = (index + 1);
        if (index > 0)
            numParcela = (parcelas[index - 1].NumeroParcela + 1);

        parcela.NumeroParcela = numParcela;
    }

    /// <summary>ParcelaBase.SetParcela: vencimento e vencimento definido; valor arredondado a 2 casas.</summary>
    private static void SetParcela(DocumentoParcela parcela, DateTime dataVencimento, decimal valor, bool liquidada)
    {
        parcela.ParcelaLiquidada = liquidada;
        parcela.DataVencimento = dataVencimento;
        parcela.DataVencimentoDefinida = dataVencimento;
        parcela.Valor = Convert.ToDecimal(ArredondamentoFinanceiro.Arredondar((double)valor, 2));
    }

    /// <summary>ParcelaBaseLista.ArredondarParcela (CALC-E4-17) sobre as parcelas do documento.</summary>
    private static ValidationResult ArredondarParcela(Documento documento, ParcelamentoArredondamento? arredondamento)
    {
        var valores = documento.Parcelas.Select(p => p.Valor).ToList();
        if (!CalculoDocumentoFinanceiro.ArredondarParcela(true, arredondamento, documento.ValorParcelado ?? 0m, valores))
            return Falha("Valor", CalculoDocumentoFinanceiro.MensagemValorNegativo);

        for (var i = 0; i < valores.Count; i++)
            documento.Parcelas[i].Valor = valores[i];
        return ValidationResult.Ok();
    }

    /// <summary>ParcelaBaseLista.AssimlarParcelaConta(pb, null): limpa banco e dados do favorecido.</summary>
    private static void LimparContaFavorecido(DocumentoParcela parcela)
    {
        parcela.IdBanco = null;
        parcela.NumeroAgencia = null;
        parcela.DigitoAgencia = null;
        parcela.ContaCorrente = null;
        parcela.DigitoConta = null;
        parcela.Favorecido = null;
        parcela.TipoConta = null;
        parcela.CpfCnpjFavorecido = null;
        parcela.Complemento = null;
    }

    private static ValidationResult NaoPermite(string campo, string item)
        => Falha(campo, string.Format(PtBr, MsgCondicaoNaoPermite, item));

    private static string Curta(DateTime data) => data.ToString("d", PtBr);

    private static ValidationResult Falha(string campo, string mensagem) => ValidationResult.Fail(new ValidationError(campo, mensagem));
}
