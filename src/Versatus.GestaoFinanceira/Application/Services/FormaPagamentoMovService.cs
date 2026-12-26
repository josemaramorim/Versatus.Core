using System.Globalization;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.Framework.Context;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Bases;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Domain.Movimentos.Formas;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Application.Services;

/// <summary>
/// Resposta do processo dono ao evento ValidarTipoForma (ValidateValueArgs do legado): <see cref="Valido"/> falso
/// recusa a forma (VAL-E5-29). O legado testa <see cref="InfoValidate"/> e acrescenta <see cref="AdditionalInfo"/>.
/// </summary>
public sealed record ValidacaoTipoForma(bool Valido, string? InfoValidate = null, string? AdditionalInfo = null);

/// <summary>
/// Montagem das formas de pagamento de movimento (E5-T04c1) — transcrição sem refatorar (Regra 5) de
/// FormaPagamentoMov (formapagamentomov.cs), das 11 FormaMovInfo* e de TrocoDinheiro. Cobre VAL-E5-27..31 e
/// OP-E5-19..24. A validação da lista e do troco (VAL-E5-32..50) é da E5-T04c2. A cópia de uma forma distribuída
/// (Assimilar(IDistFormaPagto)) fica para o módulo que migrar a distribuição de formas (decisão do usuário, 2026-12-26).
/// </summary>
public class FormaPagamentoMovService(
    IFormaPagamentoCadastroConsulta cadastro,
    ICadastroDocumentoConsulta cadastroDocumento,
    IPeriodosAbertosService periodosAbertos,
    IDominioRepository dominioRepository,
    ICaixaBancoRepository caixaBancoRepository,
    IDocumentoRepository documentoRepository,
    IParametroRepository parametroRepository,
    IContextoExecucao contexto)
{
    // formapagamentomov.cs / FormaPagamentoMovLanguage / FormaMovInfoLanguage / FormaMovInfoAbatimento.
    public const string MsgFormaJaInformada = "Esta forma de pagamento já foi informada.";                         // VAL-E5-27
    public const string MsgAlterarFormaSalva = "NÃO é permitido alterar forma de pagamento após ter sido salvo.";   // VAL-E5-28
    public const string MsgFormaDinheiroNaoCadastrada = "A forma de pagamento 'Dinheiro' deve estar cadastrada. Verifique."; // VAL-E5-30
    public const string TextoDisponivel = "Disponível ";                                     // FormaMovInfoLanguage 1
    public const string TextoSemDisponivel = "Não há valor disponível para esta forma";      // FormaMovInfoLanguage 2
    public const string TextoSemSaldoAbatimento = "Não há saldo para abatimento";             // FormaMovInfoAbatimento.Info
    public const string TextoChequeEmpresaNenhum = "Nenhum cheque digitado";                  // 3
    public const string TextoChequeEmpresaUm = "Cheque {0} do banco {1}, agência {2}, vencimento {3}"; // 4
    public const string TextoChequeEmpresaVarios = "{0} cheques informados";                  // 5
    public const string TextoChequeClienteNenhum = "Nenhum cheque digitado";                  // 7
    public const string TextoChequeClienteUm = "Cheque {0} do banco {1}, agência {2}, vencimento {3:dd/MM/yyyy}"; // 8
    public const string TextoChequeClienteVarios = "{0} cheques informados";                  // 9

    public const string ParametroContaCaixaPadrao = "ContaCaixaPadrao";
    public const string ParametroContaBancoPadrao = "ContaBancoPadrao";
    public const string ParametroVinculaCaixaBancoUsuario = "VinculaCaixaBancoUsuario";

    /// <summary>Funcoes.SimboloMoeda.</summary>
    public const string SimboloMoeda = "R$";

    // EntidadeTipo (geral/tipoenumerado.cs:28-35).
    private const int EntidadeFornecedor = 5, EntidadeCliente = 6;

    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    // ---- Troca da forma (setter de IdFormaPagamento) --------------------------------------------------------------

    /// <summary>
    /// FormaPagamentoMov.IdFormaPagamento (set, formapagamentomov.cs:243-274): mesma forma não faz nada; forma já
    /// gravada não pode ser trocada (VAL-E5-28); 0 não faz nada; a forma não pode repetir na lista (VAL-E5-27); o
    /// processo dono pode recusar o tipo (VAL-E5-29); zera o valor e recria os dados da forma (OP-E5-19).
    /// </summary>
    /// <param name="lista">A lista dona (ListMaster); null quando a forma não está numa lista.</param>
    /// <param name="validarTipoForma">O evento ValidarTipoForma do processo dono; null quando ninguém assina.</param>
    public async Task<ValidationResult> DefinirFormaPagamentoAsync(FormaPagamentoMov forma, int idFormaPagamento,
        IReadOnlyList<FormaPagamentoMov>? lista = null,
        Func<FormaPagamentoMov, FormaPagamentoInfo, ValidacaoTipoForma>? validarTipoForma = null,
        CancellationToken cancellationToken = default)
    {
        if (forma.IdFormaPagamento == idFormaPagamento)
            return ValidationResult.Ok();

        if (forma.IdFormaPagamento != 0 && forma.Persistido)
            return Falha(MsgAlterarFormaSalva);                                                  // VAL-E5-28

        if (idFormaPagamento == 0)
            return ValidationResult.Ok();

        var unica = ValidarFormaUnica(forma, idFormaPagamento, lista);                           // VAL-E5-27
        if (!unica.IsValid)
            return unica;

        var fp = await cadastro.ObterFormaPagamentoAsync(idFormaPagamento, cancellationToken);
        var tipo = await OnValidarFormaTipoAsync(forma, fp, validarTipoForma, cancellationToken);  // VAL-E5-29
        if (!tipo.IsValid)
            return tipo;

        AtribuirForma(forma, idFormaPagamento, fp);
        FormaPagamentoMovCalculo.DefinirValor(forma, 0m);                                        // Valor = 0

        forma.FormaInfo = null;
        await IniciarFormaInfoAsync(forma, fp, cancellationToken);
        return ValidationResult.Ok();
    }

    /// <summary>ValidarFormaUnica (formapagamentomov.cs:207-223): repetir a forma só é aceito em cartão e depósito.</summary>
    public static ValidationResult ValidarFormaUnica(FormaPagamentoMov forma, int idFormaPagamento, IReadOnlyList<FormaPagamentoMov>? lista)
    {
        if (lista is null)
            return ValidationResult.Ok();

        foreach (var fpm in lista)
        {
            if (fpm.IdFormaPagamento == idFormaPagamento && !ReferenceEquals(fpm, forma))
            {
                var tipo = fpm.FormaTipo;
                if (tipo == FormaPagtoTipo.CartaoCredito || tipo == FormaPagtoTipo.CartaoDebito || tipo == FormaPagtoTipo.Deposito)
                    continue;

                return Falha(MsgFormaJaInformada);
            }
        }

        return ValidationResult.Ok();
    }

    /// <summary>
    /// OnValidarFormaTipo / AoValidarFormaTipo (formapagamentomov.cs:59-103): sem quem assine o evento, aceita. A
    /// mensagem leva o rótulo do tipo (GetLabelEnum), o aviso de integração eletrônica e o AdditionalInfo quando o
    /// InfoValidate vem preenchido.
    /// </summary>
    private async Task<ValidationResult> OnValidarFormaTipoAsync(FormaPagamentoMov forma, FormaPagamentoInfo? fp,
        Func<FormaPagamentoMov, FormaPagamentoInfo, ValidacaoTipoForma>? validarTipoForma, CancellationToken cancellationToken)
    {
        // No legado, Factory.Retornar lança para uma forma inexistente; aqui ela segue sem validação de tipo.
        if (validarTipoForma is null || fp is null)
            return ValidationResult.Ok();

        var e = validarTipoForma(forma, fp);
        if (e.Valido)
            return ValidationResult.Ok();

        var s = await cadastroDocumento.ObterRotuloEnumeradoAsync((int)fp.Tipo, cancellationToken) ?? fp.Tipo.ToString();
        s = string.Format(PtBr, "A forma pagamento ({0} - {1}) do tipo '{2}' ", fp.IdFormaPagamento, fp.Descricao, s);
        if (fp.UsaIntegracaoEletronica)
            s = string.Format(PtBr, "{0} com integração eletrônica\r\n", s);

        s = string.Format(PtBr, "{0}NÃO é válida para esta operação.", s);
        if (!string.IsNullOrEmpty(e.InfoValidate))
            s += "\r\n" + e.AdditionalInfo;

        return Falha(s);
    }

    // ---- Outras formas de definir a forma ------------------------------------------------------------------------

    /// <summary>
    /// SetFormaPagamento (formapagamentomov.cs:423-439): sem as travas do setter; recria os dados da forma e grava o
    /// valor direto (sem DefinirValor). Com <paramref name="zerarValorFormaPagto"/>, cheques ficam com 0.
    /// </summary>
    public async Task SetFormaPagamentoAsync(FormaPagamentoMov forma, int idFormaPagamento, decimal valorForma, bool zerarValorFormaPagto,
        CancellationToken cancellationToken = default)
    {
        var fp = idFormaPagamento == 0 ? null : await cadastro.ObterFormaPagamentoAsync(idFormaPagamento, cancellationToken);
        AtribuirForma(forma, idFormaPagamento, fp);

        forma.FormaInfo = null;
        await IniciarFormaInfoAsync(forma, fp, cancellationToken);

        if (zerarValorFormaPagto)
        {
            if (forma.FormaTipo == FormaPagtoTipo.ChequeCliente || forma.FormaTipo == FormaPagtoTipo.ChequeEmpresa)
                valorForma = 0m;
        }

        forma.ValorInformado = valorForma;
    }

    /// <summary>SetFormaPagamentoDinheiroCaixa (formapagamentomov.cs:444-449): dinheiro com o caixa informado, sem montagem.</summary>
    public async Task SetFormaPagamentoDinheiroCaixaAsync(FormaPagamentoMov forma, int idFormaPagamento, int idCaixaBanco, decimal valorForma,
        CancellationToken cancellationToken = default)
    {
        var fp = idFormaPagamento == 0 ? null : await cadastro.ObterFormaPagamentoAsync(idFormaPagamento, cancellationToken);
        AtribuirForma(forma, idFormaPagamento, fp);
        forma.FormaInfo = new FormaMovInfoDinheiro { IdCaixaBanco = idCaixaBanco };
        forma.ValorInformado = valorForma;
    }

    /// <summary>
    /// Assimilar(FormaPagamentoMov) (formapagamentomov.cs:454-459): copia a forma, o valor (já com RetornarValor) e
    /// os mesmos dados da forma (a referência, como no legado).
    /// </summary>
    public static void Assimilar(FormaPagamentoMov destino, FormaPagamentoMov origem)
    {
        destino.IdFormaPagamento = origem.IdFormaPagamento;
        destino.FormaDescricao = origem.FormaDescricao;
        destino.TipoFormaCadastro = origem.TipoFormaCadastro;
        destino.FormaAtiva = origem.FormaAtiva;
        destino.ValorInformado = FormaPagamentoMovCalculo.Valor(origem);
        destino.FormaInfo = origem.FormaInfo;
    }

    // ---- Dados por tipo (IniciarFormaInfo, OP-E5-19..24) ---------------------------------------------------------

    /// <summary>
    /// IniciarFormaInfo (formapagamentomov.cs:112-201): o objeto de dados do tipo da forma. Dinheiro, depósito e
    /// cheques não são recriados quando já são do tipo. Um tipo sem correspondência deixa os dados nulos.
    /// </summary>
    private async Task IniciarFormaInfoAsync(FormaPagamentoMov forma, FormaPagamentoInfo? fp, CancellationToken cancellationToken)
    {
        switch (forma.FormaTipo)
        {
            case FormaPagtoTipo.Dinheiro:
                if (forma.FormaInfo is FormaMovInfoDinheiro)   // "is FormaMovInfoDinheiro" também vale para o depósito (subclasse)
                    return;
                forma.FormaInfo = new FormaMovInfoDinheiro
                {
                    IdCaixaBanco = await GetIdCaixaBancoDinheiroAsync(forma, fp, deposito: false, cancellationToken),
                };
                return;

            case FormaPagtoTipo.Deposito:
                if (forma.FormaInfo is FormaMovInfoDeposito)
                    return;
                forma.FormaInfo = new FormaMovInfoDeposito
                {
                    IdCaixaBanco = await GetIdCaixaBancoDinheiroAsync(forma, fp, deposito: true, cancellationToken),
                };
                return;

            case FormaPagtoTipo.ChequeEmpresa:
                if (forma.FormaInfo is FormaMovInfoChequeEmpresa)
                    return;
                forma.FormaInfo = new FormaMovInfoChequeEmpresa();
                return;

            case FormaPagtoTipo.ChequeCliente:
                if (forma.FormaInfo is FormaMovInfoChequeCliente)
                    return;
                forma.FormaInfo = new FormaMovInfoChequeCliente();
                return;

            case FormaPagtoTipo.CartaoCredito:
            case FormaPagtoTipo.CartaoDebito:
                forma.FormaInfo = await MontarCartaoAsync(fp, cancellationToken);
                return;

            case FormaPagtoTipo.PixEstatico:
            case FormaPagtoTipo.PixDinamico:
                forma.FormaInfo = await MontarPixAsync(forma, fp, cancellationToken);
                return;

            case FormaPagtoTipo.Credito:
                forma.FormaInfo = new FormaMovInfoCredito { TipoEntrada = ModoEntrada.Normal };
                return;

            case FormaPagtoTipo.Abatimento:
                forma.FormaInfo = new FormaMovInfoAbatimento();
                return;

            case FormaPagtoTipo.CreditoPortador:
            case FormaPagtoTipo.Outros:
                forma.FormaInfo = new FormaMovInfoOutros();
                return;

            case FormaPagtoTipo.ParcelamentoProprio:
                forma.FormaInfo = new FormaMovInfoCrediario();
                return;

            case FormaPagtoTipo.ParcelamentoFinanceira:
                forma.FormaInfo = new FormaMovInfoFinanceira();
                return;
        }
    }

    /// <summary>
    /// FormaMovInfoDinheiro.GetIdCaixaBanco (FormaMovInfoDinheiro.cs:84-100), com as sobrescritas do depósito
    /// (FormaMovInfoDeposito.cs:36-72): dinheiro pelo período/domínio; depósito pela conta padrão da forma; sem conta,
    /// o parâmetro (ContaCaixaPadrao / ContaBancoPadrao); depois o caixa vinculado ao usuário (Caixa / Banco).
    /// </summary>
    private async Task<int> GetIdCaixaBancoDinheiroAsync(FormaPagamentoMov forma, FormaPagamentoInfo? fp, bool deposito, CancellationToken cancellationToken)
    {
        var cbDefault = forma.CaixaBancoDefault;

        int id;
        if (forma.FormaTipo == FormaPagtoTipo.Dinheiro)
            id = await GetIdCaixaDinheiroAsync(cbDefault, cancellationToken);
        else
            id = deposito
                ? await GetIdContaBancariaDefaultDepositoAsync(cbDefault, fp, cancellationToken)
                : cbDefault?.IdCaixaBanco ?? 0;

        if (id == 0)
            id = await ParametroIntAsync(deposito ? ParametroContaBancoPadrao : ParametroContaCaixaPadrao, cancellationToken);

        return await GetCaixaBancoVinculadoUsuarioAsync(id, deposito ? ContaTipo.Banco : ContaTipo.Caixa, cancellationToken);
    }

    /// <summary>
    /// GetIdCaixaDinheiro (FormaMovInfoDinheiro.cs:105-129): período aberto → caixa do período; fechado → caixa do
    /// domínio do usuário; senão (ou sem os dois) o CaixaBancoDefault.
    /// </summary>
    private async Task<int> GetIdCaixaDinheiroAsync(CaixaBancoPadraoForma? cbDefault, CancellationToken cancellationToken)
    {
        int? id = null;

        var status = await periodosAbertos.ValidarPeriodoAbertoAsync(cancellationToken);
        if (status == PeriodoStatus.Aberto)
            id = await periodosAbertos.RetornarIdCaixaBancoAsync(cancellationToken);

        if (status == PeriodoStatus.Fechado)
        {
            var d = await dominioRepository.ObterDominioDoUsuarioAsync(contexto.IdUsuario, contexto.IdFilial, cancellationToken);
            if (d is not null)
                id = d.IdCaixaBanco;
        }

        if (id is int idCaixa)
            return idCaixa;

        if (cbDefault is not null)
            return cbDefault.IdCaixaBanco;

        return 0;
    }

    /// <summary>
    /// FormaMovInfoDeposito.GetIdContaBancariaDefault (FormaMovInfoDeposito.cs:52-72): CaixaBancoDefault; senão, com
    /// ReceberDadosFilial, a conta da forma na filial ou a conta da instituição Sped na filial.
    /// </summary>
    private async Task<int> GetIdContaBancariaDefaultDepositoAsync(CaixaBancoPadraoForma? cbDefault, FormaPagamentoInfo? fp, CancellationToken cancellationToken)
    {
        var id = cbDefault?.IdCaixaBanco ?? 0;
        if (id > 0)
            return id;

        if (fp is null || !fp.ReceberDadosFilial)
            return 0;

        // No legado, sem a linha da forma na filial o acesso a fpf lança (NullReferenceException); aqui, sem conta.
        var fpf = await cadastro.ObterFormaPagamentoFilialAsync(fp.IdFormaPagamento, cancellationToken);
        if (fpf is null)
            return 0;

        if (fpf.IdContaBancaria is int idConta)
            return idConta;

        if (fpf.IdInstituicaoFinanceiraSped is int idInstituicao)
        {
            // Sem a linha da instituição na filial o legado instancia uma vazia: Convert.ToInt32(null) = 0.
            var iff = await cadastro.ObterInstituicaoFinanceiraFilialAsync(idInstituicao, cancellationToken);
            return iff?.IdContaBancaria ?? 0;
        }

        return id;
    }

    /// <summary>
    /// GetCaixaBancoVinculadoUsuario (FormaMovInfoDinheiro.cs:134-190 e FormaMovInfoPix.cs:144-199): sem o parâmetro
    /// VinculaCaixaBancoUsuario, o padrão; com ele, os caixas do usuário na view: nenhum → o padrão; mais de um → o
    /// padrão se estiver entre eles, senão 0; um → ele.
    /// </summary>
    private async Task<int> GetCaixaBancoVinculadoUsuarioAsync(int idCaixaBancoPadrao, ContaTipo tipo, CancellationToken cancellationToken)
    {
        if (!await ParametroLigadoAsync(ParametroVinculaCaixaBancoUsuario, cancellationToken))
            return idCaixaBancoPadrao;

        var l = (await cadastro.ListarCaixasBancoVinculadosUsuarioAsync((int)tipo, cancellationToken)).Distinct().ToList();

        var count = l.Count;
        if (count == 0)
            return idCaixaBancoPadrao;

        if (count > 1)
            return l.Contains(idCaixaBancoPadrao) ? idCaixaBancoPadrao : 0;

        return l[0];
    }

    /// <summary>
    /// FormaMovInfoCartao(FormaPagamentoMov) → Assimilar(IFormaPagamento) (FormaMovInfoCartao.cs:31-66): 1 parcela, o
    /// tipo (sem a regra do débito), integração, indicador de parcela e a instituição Sped da forma na filial.
    /// </summary>
    private async Task<FormaMovInfoCartao> MontarCartaoAsync(FormaPagamentoInfo? fp, CancellationToken cancellationToken)
    {
        var info = new FormaMovInfoCartao();
        if (fp is null)
            return info;

        // No legado, sem a linha da forma na filial o acesso a fpf lança; aqui a instituição fica nula.
        var fpf = await cadastro.ObterFormaPagamentoFilialAsync(fp.IdFormaPagamento, cancellationToken);

        info.NumeroParcelas = 1;
        info.AtribuirFormaTipo(fp.Tipo);
        info.UsaIntegracaoEletronica = fp.UsaIntegracaoEletronica;
        info.IdIndicadorParcelaCartaoCredito = fp.IdIndicadorParcelaCartaoCredito;
        info.IdInstituicaoFinanceiraFiscal = fpf?.IdInstituicaoFinanceiraSped;
        return info;
    }

    /// <summary>
    /// FormaMovInfoPix(FormaPagamentoMov) → Assimilar(true, fp) (FormaMovInfoPix.cs:34-72): tipo e integração; a conta
    /// (GetIdCaixaBanco) e a instituição Sped da forma na filial.
    /// </summary>
    private async Task<FormaMovInfoPix> MontarPixAsync(FormaPagamentoMov forma, FormaPagamentoInfo? fp, CancellationToken cancellationToken)
    {
        var info = new FormaMovInfoPix();
        if (fp is null)
            return info;

        info.FormaTipo = fp.Tipo;
        info.UsaIntegracaoEletronica = fp.UsaIntegracaoEletronica;

        var fpf = await cadastro.ObterFormaPagamentoFilialAsync(fp.IdFormaPagamento, cancellationToken);
        info.IdCaixaBanco = await GetIdCaixaBancoPixAsync(forma, fpf, cancellationToken);

        // Convert.ToInt32(fpf.IdInstituicaoFinanceiraSped): null = 0 (sem a linha na filial o legado lança).
        info.IdInstituicaoFinanceira = fpf?.IdInstituicaoFinanceiraSped ?? 0;
        return info;
    }

    /// <summary>
    /// FormaMovInfoPix.GetIdCaixaBanco (FormaMovInfoPix.cs:97-112): CaixaBancoDefault do tipo Banco; senão a conta da
    /// instituição Sped da forma na filial (GetContaBancariaFormaPagto); senão ContaBancoPadrao com o vínculo do
    /// usuário — no PIX o tipo de conta 176 é fixo no SQL (Q6), igual a ContaTipo.Banco.
    /// </summary>
    private async Task<int> GetIdCaixaBancoPixAsync(FormaPagamentoMov forma, FormaPagamentoFilialInfo? fpf, CancellationToken cancellationToken)
    {
        var cbDefault = forma.CaixaBancoDefault;
        if (cbDefault is not null && cbDefault.TipoConta == ContaTipo.Banco)
            return cbDefault.IdCaixaBanco;

        var id = await GetContaBancariaFormaPagtoAsync(fpf, cancellationToken);
        if (id > 0)
            return id;

        var idCaixaBancoPadrao = await ParametroIntAsync(ParametroContaBancoPadrao, cancellationToken);
        return await GetCaixaBancoVinculadoUsuarioAsync(idCaixaBancoPadrao, ContaTipo.Banco, cancellationToken);
    }

    /// <summary>
    /// GetContaBancariaFormaPagto (FormaMovInfoPix.cs:117-139): forma na filial → instituição Sped → instituição na
    /// filial → conta bancária existente → seu IdCaixaBanco; qualquer elo ausente = 0.
    /// </summary>
    private async Task<int> GetContaBancariaFormaPagtoAsync(FormaPagamentoFilialInfo? fpf, CancellationToken cancellationToken)
    {
        if (fpf?.IdInstituicaoFinanceiraSped is not int idInstituicao)
            return 0;

        var ifi = await cadastro.ObterInstituicaoFinanceiraFilialAsync(idInstituicao, cancellationToken);
        if (ifi is null || !ifi.ContaBancariaExiste || ifi.IdContaBancaria is not int idConta)
            return 0;

        return idConta;
    }

    // ---- Disponível do crédito e do abatimento (OP-E5-24) --------------------------------------------------------

    /// <summary>
    /// FormaMovInfoCredito.IdEntidade (set) → SetValorDisponivel (FormaMovInfoCredito.cs:49-59): sem entidade o
    /// disponível é 0; senão o saldo atual da entidade (cliente a receber, fornecedor nos demais) na data do sistema.
    /// O setter de ValorDisponivel liga o limite nos dois casos. Informe PagarReceber antes.
    /// </summary>
    public async Task DefinirEntidadeCreditoAsync(FormaMovInfoCredito info, int idEntidade, CancellationToken cancellationToken = default)
    {
        info.IdEntidade = idEntidade;

        if (info.IdEntidade == 0)
        {
            DefinirDisponivel(info, 0m);
            return;
        }

        var et = info.PagarReceber == PagarReceberTipo.Receber ? EntidadeCliente : EntidadeFornecedor;
        DefinirDisponivel(info, await cadastro.ObterSaldoAtualEntidadeAsync(info.IdEntidade, et, DateTime.Today, cancellationToken));
    }

    /// <summary>
    /// FormaMovInfoAbatimento.IdDocumento (set) → SetValorDisponivel (FormaMovInfoAbatimento.cs:35-44): sem documento
    /// o disponível é 0; senão Arredondar(Valor − ValorLiquidado − ValorCancelado, 2) (CALC-E5-10).
    /// </summary>
    public async Task DefinirDocumentoAbatimentoAsync(FormaMovInfoAbatimento info, int idDocumento, CancellationToken cancellationToken = default)
    {
        info.IdDocumento = idDocumento;

        var documento = idDocumento == 0 ? null : await documentoRepository.ObterAsync(idDocumento, contexto.IdFilial, cancellationToken);
        if (documento is null)
        {
            DefinirDisponivel(info, 0m);
            return;
        }

        // Valores anuláveis lidos pelo double do legado: NULL = 0.
        DefinirDisponivel(info, ArredondamentoFinanceiro.Arredondar(
            documento.Valor - (documento.ValorLiquidado ?? 0m) - (documento.ValorCancelado ?? 0m), 2));
    }

    /// <summary>FormaMovInfo.ValorDisponivel (set): grava o valor e liga LimitarValorDisponivel.</summary>
    public static void DefinirDisponivel(FormaMovInfo info, decimal valor)
    {
        info.ValorDisponivel = valor;
        info.LimitarValorDisponivel = true;
    }

    // ---- Texto da coluna Info (VAL-E5-31) ------------------------------------------------------------------------

    /// <summary>FormaPagamentoMov.Info (formapagamentomov.cs:301-311): "" sem dados; senão o Info do tipo (null em Outros/Crediário/Financeira).</summary>
    public async Task<string?> RetornarInfoAsync(FormaPagamentoMov forma, CancellationToken cancellationToken = default)
    {
        if (forma.FormaInfo is null)
            return string.Empty;

        return forma.FormaInfo switch
        {
            FormaMovInfoDinheiro d => await InfoCaixaAsync(d.IdCaixaBanco, d, cancellationToken),
            FormaMovInfoPix p => await InfoCaixaAsync(p.IdCaixaBanco, p, cancellationToken),
            FormaMovInfoCartao c => await InfoCartaoAsync(c, cancellationToken),
            FormaMovInfoCredito cr => cr.ValorDisponivel == 0 ? string.Empty : GetDisponivel(cr),
            FormaMovInfoAbatimento a => a.ValorDisponivel == 0 ? TextoSemSaldoAbatimento : GetDisponivel(a),
            FormaMovInfoChequeEmpresa ce => await InfoChequeAsync(ce, TextoChequeEmpresaNenhum, TextoChequeEmpresaUm, TextoChequeEmpresaVarios, cancellationToken),
            FormaMovInfoChequeCliente cc => await InfoChequeAsync(cc, TextoChequeClienteNenhum, TextoChequeClienteUm, TextoChequeClienteVarios, cancellationToken),
            _ => null,
        };
    }

    /// <summary>
    /// GetDisponivel (FormaMovInfo.cs:51-62): com limite, "Disponível R$ {valor}" ou "Não há valor disponível para
    /// esta forma"; sem limite, "".
    /// </summary>
    public static string GetDisponivel(FormaMovInfo info)
    {
        if (info.LimitarValorDisponivel)
        {
            if (info.ValorDisponivel > 0)
                return TextoDisponivel + FormatarValorMoeda(info.ValorDisponivel);

            return TextoSemDisponivel;
        }

        return string.Empty;
    }

    /// <summary>Info do dinheiro, depósito e PIX: "{id} - {descrição}" do caixa/banco (quando existe) e " ({disponível})".</summary>
    private async Task<string> InfoCaixaAsync(int idCaixaBanco, FormaMovInfo info, CancellationToken cancellationToken)
    {
        var s = string.Empty;
        var caixa = idCaixaBanco == 0 ? null : await caixaBancoRepository.ObterAsync(idCaixaBanco, contexto.IdFilial, cancellationToken);
        if (caixa is not null)
            s = string.Format(PtBr, "{0} - {1}", idCaixaBanco, caixa.Descricao);

        var disp = GetDisponivel(info);
        if (!string.IsNullOrEmpty(disp))
            s = string.Format(PtBr, "{0} ({1})", s, disp);

        return s;
    }

    /// <summary>FormaMovInfoCartao.Info (FormaMovInfoCartao.cs:249-262): "{autorização} {n}X {bandeira}".</summary>
    private async Task<string> InfoCartaoAsync(FormaMovInfoCartao info, CancellationToken cancellationToken)
    {
        var s = string.Format(PtBr, "{0}X", info.NumeroParcelas);
        if (!string.IsNullOrEmpty(info.NumeroAutorizacaoCartao))
            s = string.Format(PtBr, "{0} {1}", info.NumeroAutorizacaoCartao, s);

        var bandeira = info.IdBandeiraCartao is int idBandeira
            ? await cadastro.ObterDescricaoBandeiraCartaoAsync(idBandeira, cancellationToken)
            : null;
        if (bandeira is not null)
            s = string.Format(PtBr, "{0} {1}", s, bandeira);

        return s;
    }

    /// <summary>
    /// FormaMovInfoChequeCliente/ChequeEmpresa.Info: nenhum, um (número, banco, agência, vencimento) ou "{n} cheques
    /// informados". O vencimento do cheque emitido sai no formato padrão do DateTime (data e hora).
    /// </summary>
    private async Task<string> InfoChequeAsync(FormaMovInfoCheque info, string nenhum, string um, string varios, CancellationToken cancellationToken)
    {
        if (info.Cheques.Count == 0)
            return nenhum;

        if (info.Cheques.Count == 1)
        {
            var ch = info.Cheques[0];
            // No legado, sem o banco o acesso a Banco.Descricao lança; aqui a descrição fica vazia.
            var banco = ch.IdBanco == 0 ? null : await cadastro.ObterDescricaoBancoAsync(ch.IdBanco, cancellationToken);
            return string.Format(PtBr, um, ch.Numero, banco ?? string.Empty, ch.Agencia, ch.DataVencimento);
        }

        return string.Format(PtBr, varios, info.Cheques.Count);
    }

    /// <summary>Funcoes.FormatarValorMoeda: "{símbolo} {FormatarValor}" com a máscara "###,###,###,##0.00".</summary>
    public static string FormatarValorMoeda(decimal valor)
        => string.Format(PtBr, "{0} {1}", SimboloMoeda, valor.ToString("###,###,###,##0.00", PtBr));

    // ---- Troco em dinheiro (VAL-E5-30) ---------------------------------------------------------------------------

    /// <summary>
    /// TrocoDinheiro(TrocoFormaLista) (TrocoDinheiro.cs:39-50): a forma é a primeira do tipo Dinheiro (sem ela,
    /// VAL-E5-30); os dados são os do dinheiro, montados como no getter de IdFormaPagamento (IniciarFormaInfo). O
    /// valor é CALC-E5-09 (FormaPagamentoMovCalculo.CalcularValorTroco).
    /// </summary>
    public async Task<Result<TrocoDinheiro>> CriarTrocoDinheiroAsync(CaixaBancoPadraoForma? caixaBancoDefault = null,
        CancellationToken cancellationToken = default)
    {
        var fp = await cadastro.ObterFormaPagamentoDoTipoAsync(FormaPagtoTipo.Dinheiro, cancellationToken);
        if (fp is null)
            return Result<TrocoDinheiro>.Fail(new ValidationError(nameof(FormaPagamentoMov.IdFormaPagamento), MsgFormaDinheiroNaoCadastrada));

        var troco = new TrocoDinheiro { CaixaBancoDefault = caixaBancoDefault };
        AtribuirForma(troco, fp.IdFormaPagamento, fp);
        await IniciarFormaInfoAsync(troco, fp, cancellationToken);
        return Result<TrocoDinheiro>.Ok(troco);
    }

    // ---- Apoio ---------------------------------------------------------------------------------------------------

    /// <summary>formaPagamento.Id = value, com a forma carregada (Lookup): sem cadastro, descrição vazia e tipo nulo.</summary>
    private static void AtribuirForma(FormaPagamentoMov forma, int idFormaPagamento, FormaPagamentoInfo? fp)
    {
        forma.IdFormaPagamento = idFormaPagamento;
        forma.FormaDescricao = fp?.Descricao ?? string.Empty;
        forma.TipoFormaCadastro = fp?.Tipo;
        forma.FormaAtiva = fp?.Ativo ?? false;
    }

    private async Task<int> ParametroIntAsync(string nome, CancellationToken cancellationToken)
    {
        var valor = await parametroRepository.GetParametroValorAsync(nome, contexto.IdEmpresa, contexto.IdFilial, cancellationToken);
        return int.TryParse(valor, out var numero) ? numero : 0;
    }

    private async Task<bool> ParametroLigadoAsync(string nome, CancellationToken cancellationToken)
    {
        var valor = await parametroRepository.GetParametroValorAsync(nome, contexto.IdEmpresa, contexto.IdFilial, cancellationToken);
        return bool.TryParse(valor, out var ligado) && ligado;
    }

    private static ValidationResult Falha(string mensagem) => ValidationResult.Fail(new ValidationError(nameof(FormaPagamentoMov.IdFormaPagamento), mensagem));
}
