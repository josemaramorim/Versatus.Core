using System.Globalization;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.Framework.Context;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Domain.Bases;
using Versatus.GestaoFinanceira.Domain.Movimentos.Formas;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Application.Services;

/// <summary>O que a validação das formas lê da liquidação dona (ILiquidacao.PagarReceber e ILiquidacao.Data).</summary>
public sealed record LiquidacaoFormaInfo(PagarReceberTipo PagarReceber, DateTime Data);

/// <summary>
/// Resultado de ParcelaBaseLista.GetValidacaoFormaPagamento (VAL-E4-42 / VAL-E5-50): <see cref="Resultado"/> traz os
/// erros; <see cref="AvisoVencimento"/> é o aviso de vencimento (ref msgParcelaVencto), que a tela só informa; e
/// <see cref="ParcelasFormaCobrancaPrazo"/> são os índices das parcelas pagas com cobrança a prazo (ref htFormaCobranca).
/// </summary>
public sealed record ValidacaoParcelasFormaPagamento(ValidationResult Resultado, string? AvisoVencimento, IReadOnlyList<int> ParcelasFormaCobrancaPrazo);

/// <summary>
/// Validação das formas de pagamento de movimento (E5-T04c2) — transcrição sem refatorar (Regra 5) de
/// FormaPagamentoMovLista.ValidarFormaPagamento / ValidarTroco (formapagamentomovlista.cs:89-311, 424-475) e de
/// ParcelaBaseLista.GetValidacaoFormaPagamento (ParcelaBaseLista.cs:133-149, 969-1030). Cobre VAL-E5-32..50 e
/// VAL-E4-42. O troco corrige os dois defeitos do legado (DÚVIDA-E5-1/2, decisão do usuário, 2026-12-26). Os textos
/// acumulados vão como uma única mensagem, consumida pela liquidação (E6).
/// </summary>
public class FormaPagamentoMovListaService(
    IFormaPagamentoCadastroConsulta cadastro,
    ICadastroDocumentoConsulta cadastroDocumento,
    IPeriodosAbertosService periodosAbertos,
    ICaixaBancoRepository caixaBancoRepository,
    ICaixaBancoService caixaBancoService,
    IParametroRepository parametroRepository,
    IContextoExecucao contexto)
{
    public const string MsgValor = "Deve ser informado valor.\r\n";                                           // VAL-E5-32
    public const string MsgCaixa = "Deve ser informado o caixa.\r\n";                                         // VAL-E5-33
    public const string MsgBancoDeposito = "Deve ser informado o banco para depósito.\r\n";                   // VAL-E5-35
    public const string MsgCheque = "Deve ser informado dados do cheque.\r\n";                                // VAL-E5-36
    public const string MsgInstituicaoCartao = "Deve ser informado a instituição financeira no cadastro da forma de pagamento, na opção 'Recebe dados filial'.\r\n"; // VAL-E5-37
    public const string MsgDadosCartao = "Deve ser informado a bandeira e o número de autorização do cartão.\r\n"; // VAL-E5-38
    public const string MsgFormaFilial = "Deve ser informado os dados da forma na filial logada ({0}).\r\n";   // VAL-E5-39
    public const string MsgGerarControle = "Para controle de cartão do tipo '{0}', deve estar MARCADO para gerar controle de cartão.\r\n"; // VAL-E5-40
    public const string MsgRegraCartao = "Para controle de cartão do tipo '{0}', deve ser informado a regra de cartão.\r\n"; // VAL-E5-41
    public const string MsgTaxaRegra = "Para controle de cartão do tipo '{0}', deve ser informado para a regra de cartão ({1} - {2})\r\nvigência e percentual da taxa.\r\n"; // VAL-E5-42
    public const string MsgParametroOperacao = "Deve ser configurado o parâmetro de operação para o movimento de cartão.\r\n"; // VAL-E5-43
    public const string MsgOperacaoTipo = "A operação padrão do movimento de cartão '{0} - {1}' configurada, deve ser do tipo 'Movimento cartão'.\r\n";
    public const string MsgParametroCondicao = "Deve ser configurado o parâmetro de condição de pagamento para o movimento de cartão.\r\n"; // VAL-E5-44
    public const string MsgCondicaoTipo = "A condição de pagamento para o movimento de cartão '{0} - {1}' configurada, deve ser do tipo 'Parcelada'.\r\n";
    public const string MsgCondicaoDisponibilidade = "A condição de pagamento para o movimento de cartão '{0} - {1}' configurada, deve ter disponibilidade 'Ambas'.\r\n";
    public const string MsgCondicaoAlteraParcelas = "A condição de pagamento para o movimento de cartão '{0} - {1}' configurada, deve permitir alterar parcela(s).\r\n";
    public const string MsgParametroFormaCobranca = "Deve ser configurado o parâmetro da forma de cobrança para movimento de cartão.\r\n"; // VAL-E5-45
    public const string MsgLinha = "**** Lin {0}:  Forma pagamento: {1} - {2}       Erro(s):\r\n{3}\r\n\r\n";       // VAL-E5-46
    public const string MsgLinhaTroco = "**** Lin {0}:  Forma pagamento troco: {1} - {2}       Erro(s):\r\n{3}\r\n\r\n";
    public const string MsgChequeTrocoNaoCliente = "Para o(s) seguinte(s) cheque(s) recebido(s) informado(s) no troco, a entidade deve ser do tipo 'Cliente':\r\n{0}"; // VAL-E5-48
    public const string MsgChequeTrocoLinha = "Cheque: {0} Conta: {1} Banco: {2} Entidade: {3}\r\n";
    public const string MsgTrocoZero = "Para a(s) forma(s) de pagamento informada no troco NÃO deve conter valor igual a zero (0)."; // VAL-E5-49

    // VAL-E4-42 (ParcelaBaseLista.cs).
    public const string MsgPrimeiroVencimento = "A data de vencimento para 1º parcela deve ser MAIOR ou IGUAL a data '{0}'.\r\n";
    public const string MsgVencimentoSequencia = "Parc.: {0}   Data de vencimento deve ser MAIOR que a data '{1}'.\r\n";
    public const string MsgContaBancariaBoleto = "Parc:{0}  Deve ser informada conta bancária.\r\n";
    public const string MsgTotalParcelamento = "O total do parcelamento ({0}) está DIFERENTE do valor parcelado '{1}'.";
    public const string MsgParcelas = "Para a(s) parcela(s) abaixo, verificar o(s) seguinte(s) erro(s):\r\n\r\n{0}";

    public const string ParametroObrigatorioDadosCartao = "ObrigatorioDadosCartao";
    public const string ParametroControleCartaoTipo = "ControleCartaoTipo";
    public const string ParametroOperacaoMovimentoCartao = "OperacaoPadraoDocumentoMovimentoCartao";
    public const string ParametroCondicaoPagamentoMovCartao = "CondicaoPagamentoGeracaoDoctoMovCartao";
    public const string ParametroFormaCobrancaMovCartao = "FormaCobrancaGeracaoDoctoMovCartao";

    /// <summary>Campo dos erros devolvidos (as mensagens acumuladas do legado).</summary>
    public const string CampoFormas = "FormasPagamento";

    // Operadores (geral/tipoenumerado.cs:1445-1470).
    private const int Igual = 271, Diferente = 272, MaiorQue = 273, MaiorIgualQue = 274, MenorQue = 275, MenorIgualQue = 276;

    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    // ---- Formas da liquidação (VAL-E5-32..46) --------------------------------------------------------------------

    /// <summary>
    /// ValidarFormaPagamento (424-444): os erros de cada linha (VAL-E5-32..45) juntos no texto da VAL-E5-46; o domínio
    /// só vale com o período Aberto. Sem erro, Ok.
    /// </summary>
    public async Task<ValidationResult> ValidarFormaPagamentoAsync(IReadOnlyList<FormaPagamentoMov> formas, LiquidacaoFormaInfo liquidacao,
        CancellationToken cancellationToken = default)
    {
        var usaDominio = await periodosAbertos.ValidarPeriodoAbertoAsync(cancellationToken) == PeriodoStatus.Aberto;
        var cartaoObrigatorio = await ParametroLigadoAsync(ParametroObrigatorioDadosCartao, cancellationToken);
        var tipoCartao = DocumentoPersistencia.ValorEnumerado<TipoControleCartao>(await ParametroAsync(ParametroControleCartaoTipo, cancellationToken));

        var countCartao = 0;
        string? msg = null;
        for (var i = 0; i < formas.Count; i++)
        {
            var fpm = formas[i];
            var (s, contados) = await GetValidacaoFormaPagamentoAsync(usaDominio, cartaoObrigatorio, tipoCartao, liquidacao, fpm, countCartao, cancellationToken);
            countCartao = contados;
            if (string.IsNullOrEmpty(s))
                continue;

            msg += string.Format(PtBr, MsgLinha, i + 1, fpm.IdFormaPagamento, fpm.FormaDescricao, s);
        }

        return Resultado(msg);
    }

    /// <summary>GetValidacaoFormaPagamento (89-144): valor; caixa/banco do domínio; cheques; cartão (conta o 1º cartão).</summary>
    private async Task<(string? Mensagem, int CountCartao)> GetValidacaoFormaPagamentoAsync(bool usaDominio, bool cartaoObrigatorio,
        TipoControleCartao tipoCartao, LiquidacaoFormaInfo l, FormaPagamentoMov fpm, int countCartao, CancellationToken cancellationToken)
    {
        if (FormaPagamentoMovCalculo.Valor(fpm) == 0)
            return (MsgValor, countCartao);                                                         // VAL-E5-32

        var tipoForma = fpm.FormaTipo;
        if (usaDominio)
        {
            if (tipoForma == FormaPagtoTipo.Dinheiro)
                return (await ValidarCaixaDominioAsync(fpm, MsgCaixa, cancellationToken), countCartao);   // VAL-E5-33/34

            if (tipoForma == FormaPagtoTipo.Deposito)
                return (await ValidarCaixaDominioAsync(fpm, MsgBancoDeposito, cancellationToken), countCartao); // VAL-E5-35/34
        }

        if (tipoForma == FormaPagtoTipo.ChequeCliente || tipoForma == FormaPagtoTipo.ChequeEmpresa)
        {
            var fmc = fpm.FormaInfo as FormaMovInfoCheque;
            if (fmc is null || fmc.Cheques.Count == 0)
                return (MsgCheque, countCartao);                                                    // VAL-E5-36

            return (null, countCartao);
        }

        if (tipoForma == FormaPagtoTipo.CartaoCredito || tipoForma == FormaPagtoTipo.CartaoDebito)
        {
            countCartao++;
            return (await GetValidacaoCartaoAsync(cartaoObrigatorio, countCartao == 1, tipoCartao, l, fpm, cancellationToken), countCartao);
        }

        return (null, countCartao);
    }

    /// <summary>
    /// O caixa do dinheiro / o banco do depósito com domínio: sem conta, a mensagem do tipo; senão
    /// CaixaBanco.ValidarCaixaPeriodo (VAL-E3-10) com a mensagem do período. Vale também para o troco: lá o legado
    /// tem a condição do depósito invertida (DÚVIDA-E5-1), corrigida por decisão do usuário.
    /// </summary>
    private async Task<string?> ValidarCaixaDominioAsync(FormaPagamentoMov fpm, string msgSemConta, CancellationToken cancellationToken)
    {
        var idCaixaBanco = (fpm.FormaInfo as FormaMovInfoDinheiro)?.IdCaixaBanco ?? 0;
        if (idCaixaBanco == 0)
            return msgSemConta;

        // No legado, um caixa inexistente lança no acesso a CaixaBanco; aqui não há o que validar.
        var caixa = await caixaBancoRepository.ObterAsync(idCaixaBanco, contexto.IdFilial, cancellationToken);
        if (caixa is null)
            return null;

        var r = await caixaBancoService.ValidarCaixaPeriodoAsync(caixa, cancellationToken);
        if (!r.IsValid)
            return string.Format(PtBr, "{0}\r\n", r.Errors[0].Mensagem);

        return null;
    }

    /// <summary>GetValidacaoCartao (149-245): VAL-E5-37..45, acumuladas.</summary>
    private async Task<string?> GetValidacaoCartaoAsync(bool cartaoObrigatorio, bool validarInfoControleCartao, TipoControleCartao tipoCartao,
        LiquidacaoFormaInfo l, FormaPagamentoMov fpm, CancellationToken cancellationToken)
    {
        string? s = null;
        var fmc = fpm.FormaInfo as FormaMovInfoCartao ?? new FormaMovInfoCartao();

        // No legado, sem a linha da forma na filial o acesso a fpf.IdInstituicaoFinanceiraSped lança; aqui conta como
        // instituição não informada (e, adiante, como forma sem dados na filial).
        var fpf = await cadastro.ObterFormaPagamentoFilialAsync(fpm.IdFormaPagamento, cancellationToken);
        if (fpf?.IdInstituicaoFinanceiraSped is null)
            s += MsgInstituicaoCartao;                                                              // VAL-E5-37

        if (cartaoObrigatorio)
        {
            if (fmc.IdBandeiraCartao is null || string.IsNullOrEmpty(fmc.NumeroAutorizacaoCartao))
                s += MsgDadosCartao;                                                                // VAL-E5-38
        }

        if (l.PagarReceber != PagarReceberTipo.Receber)
            return s;

        if (tipoCartao == TipoControleCartao.Nenhum)
            return s;

        if (fpf is null && tipoCartao == TipoControleCartao.Total)
        {
            s += string.Format(PtBr, MsgFormaFilial, contexto.IdFilial);                             // VAL-E5-39
            return s;
        }

        if (fpf is null)
            return s;

        var sTipoCartao = await cadastroDocumento.ObterRotuloEnumeradoAsync((int)tipoCartao, cancellationToken) ?? tipoCartao.ToString();
        if (!fpf.GerarControleCartao)
        {
            if (tipoCartao == TipoControleCartao.Total)
            {
                s += string.Format(PtBr, MsgGerarControle, sTipoCartao);                            // VAL-E5-40
                return s;
            }

            return s;
        }

        if (fpf.IdRegraCartao is not int idRegra)
        {
            s += string.Format(PtBr, MsgRegraCartao, sTipoCartao);                                  // VAL-E5-41
            return s;
        }

        var rc = await cadastro.ObterRegraCartaoAsync(idRegra, cancellationToken);
        if (rc is not null && rc.UsaTaxaCartao)
        {
            var percTaxa = await GetPercentualTaxaAsync(idRegra, fmc.NumeroParcelas, fmc.IdBandeiraCartao, l.Data, cancellationToken);
            if (percTaxa == 0)
            {
                s += string.Format(PtBr, MsgTaxaRegra, sTipoCartao, rc.IdRegraCartao, rc.Descricao);  // VAL-E5-42
                return s;
            }
        }

        if (!validarInfoControleCartao)
            return s;

        var id = await ParametroIntAsync(ParametroOperacaoMovimentoCartao, cancellationToken);    // VAL-E5-43
        if (id == 0)
            s += MsgParametroOperacao;
        else
        {
            // No legado, uma operação inexistente lança em Factory.Retornar; aqui conta como não configurada.
            var op = await cadastroDocumento.ObterOperacaoAsync(id, cancellationToken);
            if (op is null)
                s += MsgParametroOperacao;
            else if (op.IdTipoOperacao != (int)OperacaoTipo.MovimentoCartao)
                s += string.Format(PtBr, MsgOperacaoTipo, id, op.Descricao);
        }

        id = await ParametroIntAsync(ParametroCondicaoPagamentoMovCartao, cancellationToken);    // VAL-E5-44
        if (id == 0)
            s += MsgParametroCondicao;
        else
        {
            var cp = await cadastro.ObterCondicaoPagamentoAsync(id, cancellationToken);
            if (cp is null)
                s += MsgParametroCondicao;
            else
            {
                if (cp.Tipo != CondicaoPagtoTipo.Parcelada)
                    s += string.Format(PtBr, MsgCondicaoTipo, id, cp.Descricao);

                if (cp.Disponibilidade != Disponibilidade.Ambas)
                    s += string.Format(PtBr, MsgCondicaoDisponibilidade, id, cp.Descricao);

                if (!cp.AlteraParcelas)
                    s += string.Format(PtBr, MsgCondicaoAlteraParcelas, id, cp.Descricao);
            }
        }

        id = await ParametroIntAsync(ParametroFormaCobrancaMovCartao, cancellationToken);        // VAL-E5-45
        if (id == 0)
            s += MsgParametroFormaCobranca;

        return s;
    }

    /// <summary>
    /// RegraCartao.GetPercentualTaxa (RegraCartao.cs:397-413): sem vigência na data, 0; senão a 1ª taxa válida para o
    /// número de parcelas (GetTaxa ≥ 0), dividida por 100; nenhuma válida, 0.
    /// </summary>
    public async Task<decimal> GetPercentualTaxaAsync(int idRegraCartao, int numParcelas, int? idBandeira, DateTime dataBase,
        CancellationToken cancellationToken = default)
    {
        var taxas = await cadastro.ListarTaxasVigentesRegraCartaoAsync(idRegraCartao, dataBase, cancellationToken);
        if (taxas is null)
            return 0m;

        foreach (var rcvt in taxas)
        {
            var taxa = await GetTaxaAsync(rcvt, numParcelas, idBandeira, cancellationToken);
            if (taxa < 0)
                continue;

            return taxa / 100;
        }

        return 0m;
    }

    /// <summary>RegraCartaoVigenciaTaxa.GetTaxa (283-307): −1 fora do operador; sem bandeira, a taxa; com taxa por bandeira, a dela se houver.</summary>
    private async Task<decimal> GetTaxaAsync(RegraCartaoTaxaInfo rcvt, int numParcelas, int? idBandeira, CancellationToken cancellationToken)
    {
        if (!ValidarTaxa(rcvt.IdOperador, rcvt.NumeroParcela, numParcelas))
            return -1m;

        var t = rcvt.Taxa;
        if (idBandeira is not int bandeira)
            return t;

        if (rcvt.UsaTaxaBandeira)
            return await cadastro.ObterTaxaBandeiraAsync(rcvt.IdRegraCartaoVigenciaTaxa, bandeira, cancellationToken) ?? t;

        return t;
    }

    /// <summary>RegraCartaoVigenciaTaxa.ValidarTaxa (69-90): o número de parcelas atende o operador da taxa.</summary>
    public static bool ValidarTaxa(int idOperador, int numeroParcelasTaxa, int numParcelas)
    {
        if (idOperador == Igual && numeroParcelasTaxa == numParcelas)
            return true;

        if (idOperador == Diferente && numeroParcelasTaxa != numParcelas)
            return true;

        if (idOperador == MaiorIgualQue && numParcelas >= numeroParcelasTaxa)
            return true;

        if (idOperador == MaiorQue && numParcelas > numeroParcelasTaxa)
            return true;

        if (idOperador == MenorIgualQue && numParcelas <= numeroParcelasTaxa)
            return true;

        if (idOperador == MenorQue && numParcelas < numeroParcelasTaxa)
            return true;

        return false;
    }

    // ---- Troco (VAL-E5-47..49) -----------------------------------------------------------------------------------

    /// <summary>
    /// ValidarTroco (449-475), com as correções decididas (DÚVIDA-E5-2): total zero é recusado (VAL-E5-49) e os
    /// erros por linha (VAL-E5-47/48) acompanham; com total diferente de zero, os erros por linha também recusam — no
    /// legado eles eram descartados.
    /// </summary>
    public async Task<ValidationResult> ValidarTrocoAsync(IReadOnlyList<FormaPagamentoMov> formas, CancellationToken cancellationToken = default)
    {
        var usaDominio = await periodosAbertos.ValidarPeriodoAbertoAsync(cancellationToken) == PeriodoStatus.Aberto;

        string? msg = null;
        decimal total = 0m;
        for (var i = 0; i < formas.Count; i++)
        {
            var fpm = formas[i];

            total += FormaPagamentoMovCalculo.Valor(fpm);
            var s = await GetValidacaoTrocoAsync(usaDominio, fpm, cancellationToken);
            if (string.IsNullOrEmpty(s))
                continue;

            msg += string.Format(PtBr, MsgLinhaTroco, i + 1, fpm.IdFormaPagamento, fpm.FormaDescricao, s);
        }

        string? msgErro = null;
        if (total == 0)
            msgErro = MsgTrocoZero;

        if (!string.IsNullOrEmpty(msg) && !string.IsNullOrEmpty(msgErro))
            msgErro = string.Format(PtBr, "{0}\r\n{1}", msgErro, msg);
        else if (!string.IsNullOrEmpty(msg))
            msgErro = msg;                                                                          // DÚVIDA-E5-2 (correção)

        return Resultado(msgErro);
    }

    /// <summary>
    /// GetValidacaoTroco (250-311): com domínio, o caixa do dinheiro e o banco do depósito — o depósito recusa só com o
    /// banco inválido, com a mensagem do período (DÚVIDA-E5-1, correção); cheque do cliente com cheques e entidade cliente.
    /// </summary>
    private async Task<string?> GetValidacaoTrocoAsync(bool usaDominio, FormaPagamentoMov fpm, CancellationToken cancellationToken)
    {
        var tipoForma = fpm.FormaTipo;
        if (usaDominio)
        {
            if (tipoForma == FormaPagtoTipo.Dinheiro)
                return await ValidarCaixaDominioAsync(fpm, MsgCaixa, cancellationToken);          // VAL-E5-47

            if (tipoForma == FormaPagtoTipo.Deposito)
                return await ValidarCaixaDominioAsync(fpm, MsgBancoDeposito, cancellationToken);   // VAL-E5-47 (DÚVIDA-E5-1)
        }

        if (tipoForma == FormaPagtoTipo.ChequeCliente)
        {
            var fmc = fpm.FormaInfo as FormaMovInfoCheque;
            if (fmc is null || fmc.Cheques.Count == 0)
                return MsgCheque;                                                                   // VAL-E5-48

            string? msg = null;
            foreach (var c in fmc.Cheques)
            {
                if (c.IdEntidade == 0)
                    continue;

                // No legado, uma entidade inexistente lança em Factory.Retornar; aqui conta como não cliente.
                var e = await cadastroDocumento.ObterEntidadeAsync(c.IdEntidade, cancellationToken);
                if (e is not null && e.Cliente)
                    continue;

                var banco = c.IdBanco == 0 ? null : await cadastro.ObterDescricaoBancoAsync(c.IdBanco, cancellationToken);
                msg += string.Format(PtBr, MsgChequeTrocoLinha, c.Numero, c.NumeroConta, banco, c.IdEntidade);
            }

            if (!string.IsNullOrEmpty(msg))
                msg = string.Format(PtBr, MsgChequeTrocoNaoCliente, msg);

            return msg;
        }

        return null;
    }

    // ---- Parcelas da forma (VAL-E4-42 / VAL-E5-50) ---------------------------------------------------------------

    /// <summary>
    /// ParcelaBaseLista.GetValidacaoFormaPagamento (969-1030): vencimentos (aviso), conta bancária do boleto
    /// (GetValidacaoContaBancariaBoleto, 133-149), parcelas pagas com cobrança a prazo e o total parcelado.
    /// </summary>
    /// <param name="dataEmissao">GetDataEmissao() da lista concreta (abstrato no legado).</param>
    public async Task<ValidacaoParcelasFormaPagamento> ValidarParcelasFormaPagamentoAsync(IReadOnlyList<ParcelaBase> parcelas,
        DateTime dataEmissao, bool permiteContaBancariaBoleto, decimal valorParcelado, ProcessoOrigem po,
        CancellationToken cancellationToken = default)
    {
        string? msg = null;
        string? msgParcelaVencto = null;
        var htFormaCobranca = new List<int>();
        decimal totalParcela = 0m;
        var dVecto = DateTime.MinValue;
        var dataAtual = DateTime.Today;

        for (var i = 0; i < parcelas.Count; i++)
        {
            var pb = parcelas[i];

            totalParcela = ArredondamentoFinanceiro.Arredondar(totalParcela + pb.Valor, 8);

            if (i == 0)
            {
                dVecto = pb.DataVencimento;
                var dEmissao = dataEmissao;
                if (dVecto == DateTime.MinValue || dVecto < dEmissao)
                    msgParcelaVencto += string.Format(PtBr, MsgPrimeiroVencimento, dEmissao.ToString("d", PtBr));
            }

            if (i > 0)
            {
                if (pb.DataVencimento <= dVecto)
                    msgParcelaVencto += string.Format(PtBr, MsgVencimentoSequencia, pb.NumeroParcela, dVecto.ToString("d", PtBr));

                dVecto = pb.DataVencimento;
            }

            var tipoCobranca = pb.IdFormaCobrancaParcela == 0
                ? null
                : await cadastroDocumento.ObterTipoFormaCobrancaAsync(pb.IdFormaCobrancaParcela, cancellationToken);

            var s = GetValidacaoContaBancariaBoleto(permiteContaBancariaBoleto, pb, tipoCobranca);
            if (!string.IsNullOrEmpty(s))
                msg += s;

            if (!pb.ParcelaLiquidada)
                continue;

            if (tipoCobranca is not FormaCobrancaTipo tipo)
                continue;

            if (tipo != FormaCobrancaTipo.Boleto && tipo != FormaCobrancaTipo.Duplicata && tipo != FormaCobrancaTipo.Promissoria)
                continue;

            if (po != ProcessoOrigem.Venda && po != ProcessoOrigem.OrdemServico && po != ProcessoOrigem.Transporte && po != ProcessoOrigem.NotaFiscalServico)
            {
                if (pb.DataVencimento <= dataAtual)
                    continue;
            }

            htFormaCobranca.Add(i);
        }

        totalParcela = ArredondamentoFinanceiro.Arredondar(totalParcela, 2);
        if (totalParcela != valorParcelado)
            msg += string.Format(PtBr, MsgTotalParcelamento, FormatarValor(totalParcela), FormatarValor(valorParcelado));

        if (!string.IsNullOrEmpty(msg))
            msg = string.Format(PtBr, MsgParcelas, msg);

        return new ValidacaoParcelasFormaPagamento(Resultado(msg), msgParcelaVencto, htFormaCobranca);
    }

    /// <summary>GetValidacaoContaBancariaBoleto (133-149): boleto sem conta bancária, quando a tela permite a conta.</summary>
    private static string? GetValidacaoContaBancariaBoleto(bool permiteContaBancariaBoleto, ParcelaBase pb, FormaCobrancaTipo? tipoCobranca)
    {
        // A princípio conta bancária boleto somente venda/balcão/CT-e.
        if (!permiteContaBancariaBoleto)
            return null;

        if (pb.IdFormaCobrancaParcela == 0)
            return null;

        // No legado, uma forma de cobrança inexistente lança no acesso ao tipo; aqui não é boleto.
        if (tipoCobranca != FormaCobrancaTipo.Boleto)
            return null;

        if (pb.IdCaixaBancoParcela is not null)
            return null;

        return string.Format(PtBr, MsgContaBancariaBoleto, pb.NumeroParcela);
    }

    // ---- Apoio ---------------------------------------------------------------------------------------------------

    /// <summary>Funcoes.FormatarValor — máscara "###,###,###,##0.00".</summary>
    private static string FormatarValor(decimal valor) => valor.ToString("###,###,###,##0.00", PtBr);

    private static ValidationResult Resultado(string? mensagem)
        => string.IsNullOrEmpty(mensagem) ? ValidationResult.Ok() : ValidationResult.Fail(new ValidationError(CampoFormas, mensagem));

    private Task<string?> ParametroAsync(string nome, CancellationToken cancellationToken)
        => parametroRepository.GetParametroValorAsync(nome, contexto.IdEmpresa, contexto.IdFilial, cancellationToken);

    private async Task<int> ParametroIntAsync(string nome, CancellationToken cancellationToken)
        => int.TryParse(await ParametroAsync(nome, cancellationToken), out var numero) ? numero : 0;

    private async Task<bool> ParametroLigadoAsync(string nome, CancellationToken cancellationToken)
        => bool.TryParse(await ParametroAsync(nome, cancellationToken), out var ligado) && ligado;
}
