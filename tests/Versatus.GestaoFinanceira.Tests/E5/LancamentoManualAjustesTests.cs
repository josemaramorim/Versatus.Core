using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Application.Ports;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Bancos;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E5;

/// <summary>
/// E5-T09a — ajustes de backend da tela do lançamento manual (docs/spec_fmovimentocaixabanco.md §8):
/// FM-B1 (SetMovimentoPeriodo no movimento novo), FM-B3 (conferência do caixa escolhido, VAL-E5-94 / VAL-E3-10) e a aba
/// Cheque (DÚVIDA-FM2). O FM-B2 (operações por tipo) fica em LookupDocumentoTests.
/// </summary>
public sealed partial class MovimentoHandlersTests
{
    private const int CaixaDoPeriodo = 3;

    private void CaixaDoUsuario(int idCaixa)
        => _periodos.Setup(x => x.RetornarIdCaixaBancoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(idCaixa);

    private void Vinculo(bool parametro, bool liberado = false, bool vinculado = false)
    {
        _parametros.Setup(p => p.GetParametroValorAsync(MovimentoFinanceiroService.ParametroVinculaCaixaBancoUsuario, Empresa, Filial,
            It.IsAny<CancellationToken>())).ReturnsAsync(parametro ? "True" : "False");
        _cadastro.Setup(c => c.UsuarioLiberadoAsync(Usuario, It.IsAny<CancellationToken>())).ReturnsAsync(liberado);
        _cadastro.Setup(c => c.CaixaBancoVinculadoUsuarioAsync(Caixa, Usuario, It.IsAny<CancellationToken>())).ReturnsAsync(vinculado);
    }

    // ---- FM-B1 — Factory.SetMovimentoPeriodo (176-197) --------------------------------------------

    [Fact]
    public async Task Edicao_novo_sem_dominio_aplica_o_caixa_do_usuario()
    {
        CaixaDoUsuario(CaixaDoPeriodo);

        var dto = Corpo<MovimentoEdicaoDto>(await Controller().Novo(Servico(), Persistencia(Servico()), default));

        dto.IdCaixaBanco.Should().Be(CaixaDoPeriodo);
    }

    [Fact]
    public async Task Movimento_novo_com_periodo_aberto_recebe_o_periodo_e_o_caixa_do_periodo()
    {
        Status(PeriodoStatus.Aberto);
        CaixaDoUsuario(CaixaDoPeriodo);
        var m = await Servico().NovoAsync(ProcessoOrigem.CaixaBanco);

        await Persistencia(Servico()).AplicarMovimentoPeriodoAsync(m);

        m.IdDominioPeriodo.Should().Be(Periodo);
        m.IdCaixaBanco.Should().Be(CaixaDoPeriodo);
    }

    [Fact]
    public async Task Movimento_novo_com_periodo_sem_id_nao_recebe_o_caixa()
    {
        Status(PeriodoStatus.Aberto);
        CaixaDoUsuario(CaixaDoPeriodo);
        _periodos.Setup(x => x.RetornarIdPeriodoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Result<int?>.Ok(null));
        var m = await Servico().NovoAsync(ProcessoOrigem.CaixaBanco);

        await Persistencia(Servico()).AplicarMovimentoPeriodoAsync(m);

        m.IdDominioPeriodo.Should().BeNull();
        m.IdCaixaBanco.Should().Be(0);
    }

    [Fact]
    public async Task Inclusao_nao_troca_a_conta_escolhida_pelo_caixa_do_periodo()
    {
        CaixaDoUsuario(CaixaDoPeriodo);

        var r = await Controller().Incluir(new GravarMovimentoDto(Edicao(caixa: Caixa)), Incluir(), default);

        Corpo<MovimentoDto>(r).IdCaixaBanco.Should().Be(Caixa);
    }

    // ---- FM-B3 — lookupCaixaBanco_BizObjectLoaded → ValidarCaixaBanco (1620-1647) ------------------

    [Fact]
    public async Task Edicao_caixa_banco_nao_vinculado_ao_usuario_devolve_400_com_o_texto_da_tela()
    {
        Vinculo(parametro: true);

        var r = await Controller().CaixaBanco(new EdicaoMovimentoIdDto(Edicao(caixa: 0), Caixa), Servico(), default);

        Erros(r).Should().ContainSingle().Which.Mensagem.Should()
            .Be($"O caixa/banco informado ({Caixa}) não está vinculado ao usuário logado ({Usuario}).");
    }

    [Theory]
    [InlineData(false, false, false)] // sem o parâmetro VinculaCaixaBancoUsuario
    [InlineData(true, true, false)]   // usuário master ou SUPORTEVERSATUS
    [InlineData(true, false, true)]   // vinculado na VWLCAIXABANCOUSUARIO
    public async Task Edicao_caixa_banco_aceita_conforme_o_vinculo(bool parametro, bool liberado, bool vinculado)
    {
        Vinculo(parametro, liberado, vinculado);

        var dto = Corpo<MovimentoEdicaoDto>(await Controller().CaixaBanco(new EdicaoMovimentoIdDto(Edicao(caixa: 0), Caixa), Servico(), default));

        dto.IdCaixaBanco.Should().Be(Caixa);
    }

    [Fact]
    public async Task Edicao_caixa_banco_com_periodo_recusado_devolve_400()
    {
        Vinculo(parametro: false);
        _caixaService.Setup(x => x.ValidarCaixaPeriodoAsync(It.IsAny<CaixaBanco>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ValidationResult.Fail(new ValidationError("IdCaixaBanco", "PERIODO")));

        var r = await Controller().CaixaBanco(new EdicaoMovimentoIdDto(Edicao(caixa: 0), Caixa), Servico(), default);

        Erros(r).Should().ContainSingle().Which.Mensagem.Should().Be("PERIODO");
    }

    [Fact]
    public async Task Edicao_caixa_banco_vazio_nao_confere()
    {
        Vinculo(parametro: true);

        var dto = Corpo<MovimentoEdicaoDto>(await Controller().CaixaBanco(new EdicaoMovimentoIdDto(Edicao(), 0), Servico(), default));

        dto.IdCaixaBanco.Should().Be(0);
        _cadastro.Verify(c => c.CaixaBancoVinculadoUsuarioAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ---- DÚVIDA-FM2 — aba Cheque (RetornarChequeEmitido 1928-1938) --------------------------------

    [Fact]
    public async Task Cheque_emitido_do_movimento_de_cheque()
    {
        await Gravado(id: 60, caixa: Banco, operacao: OpBanco, origem: ProcessoOrigem.MovimentoChequeEmitido);
        _cadastro.Setup(c => c.ObterChequeEmitidoAsync(60, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ChequeEmitidoMovimentoInfo(123, Data, "FULANO"));

        var dto = Corpo<ChequeEmitidoMovimentoDto>(await Controller().ObterChequeEmitido(60, Servico(), default));

        dto.Should().Be(new ChequeEmitidoMovimentoDto(123, Data, "FULANO"));
    }

    [Fact]
    public async Task Cheque_emitido_de_outra_origem_ou_inexistente_devolve_404()
    {
        await Gravado(id: 61);

        (await Controller().ObterChequeEmitido(61, Servico(), default)).Should().BeOfType<NotFoundResult>();
        (await Controller().ObterChequeEmitido(99, Servico(), default)).Should().BeOfType<NotFoundResult>();
        _cadastro.Verify(c => c.ObterChequeEmitidoAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
