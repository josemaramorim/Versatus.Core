using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Versatus.GestaoFinanceira.Api.Controllers;
using Versatus.GestaoFinanceira.Application.Handlers.Movimentos;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Movimentos;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E5;

/// <summary>
/// E5-T07b — controllers da conciliação e da execução da transferência (contracts/movimento.md): DTO → serviço/handler real
/// (InMemory) → DTO. As consultas (OP-E5-42), os totais (CALC-E5-24, com o saldo anterior simulado), a gravação em lote e de
/// um movimento (OP-E5-41/04) e a transferência (OP-E5-39) já têm teste próprio; aqui só se prova que o contrato chega a eles.
/// </summary>
public sealed partial class MovimentoHandlersTests
{
    private readonly Mock<ISaldoCalculadora> _saldoCalculadora = new();

    private ConciliacaoBancariaService ConciliacaoServico() => new(_repositorio, _bloqueio.Object, _contexto.Object);

    private ConciliacaoController ConciliacaoController() => new(ConciliacaoServico());

    private ConciliacaoTotaisService Totais() => new(ConciliacaoServico(), _repositorio, _saldoCalculadora.Object, _contexto.Object);

    private static List<int> Ids(IActionResult r)
        => [.. Corpo<IEnumerable<MovimentoDto>>(r).Select(m => m.IdMovimentoFinanceiro)];

    // ---- Consultas (OP-E5-42) ---------------------------------------------------------------------

    [Fact]
    public async Task Conciliacao_conciliados_na_data_e_a_conciliar()
    {
        await GravadoNoBanco(60, conciliado: true, dataConciliacao: DataConciliacao);
        await GravadoNoBanco(61);
        var c = ConciliacaoController();

        Ids(await c.ListarConciliados(Banco, DataConciliacao, default)).Should().Equal(60);
        Ids(await c.ListarAConciliar(new FiltroMovimentoAConciliarDto(Banco), default)).Should().Equal(61);
    }

    [Fact]
    public async Task Conciliacao_consultas_com_filtro_invalido_devolvem_400()
    {
        var c = ConciliacaoController();

        Erros(await c.ListarConciliados(null, DataConciliacao, default))
            .Should().ContainSingle(e => e.Mensagem == ConciliacaoBancariaService.MsgContaObrigatoria);
        Erros(await c.ListarAConciliar(new FiltroMovimentoAConciliarDto(Banco, ValorInicial: -1m), default))
            .Should().ContainSingle(e => e.Mensagem == ConciliacaoBancariaService.MsgValorInicialNegativo);
    }

    // ---- Totais (CALC-E5-24) ----------------------------------------------------------------------

    [Fact]
    public async Task Conciliacao_totais_somam_os_marcados_pelo_valor_de_conciliacao()
    {
        await GravadoNoBanco(62, valor: 40m);                                                     // credora: +40
        await Gravado(63, Banco, 15m, NaturezaTipo.Devedora, operacao: OpBanco);                  // devedora: −15
        await GravadoNoBanco(64, valor: 99m);                                                     // desmarcado
        _saldoCalculadora.Setup(s => s.RetornarSaldoConciliadoAnteriorAsync(Banco, DataConciliacao, It.IsAny<CancellationToken>()))
            .ReturnsAsync(100m);

        var r = await ConciliacaoController().Totais(new ConciliarMovimentosDto(Banco, DataConciliacao,
            [new(62, true), new(63, true), new(64, false)]), Totais(), default);

        Corpo<TotalConciliacaoDto>(r).Should().Be(new TotalConciliacaoDto(100m, 2, 25m, 125m));
    }

    [Fact]
    public async Task Conciliacao_totais_com_movimento_de_outra_conta_devolve_400()
    {
        await Gravado(65, Caixa);

        var r = await ConciliacaoController().Totais(new ConciliarMovimentosDto(Banco, DataConciliacao, [new(65, true)]), Totais(), default);

        Erros(r).Should().ContainSingle(e => e.Mensagem == MovimentoFinanceiroService.MsgNaoEncontrado);
    }

    // ---- Gravação (OP-E5-41, OP-E5-04) ------------------------------------------------------------

    [Fact]
    public async Task Conciliacao_post_grava_a_grade_e_devolve_os_movimentos()
    {
        await GravadoNoBanco(70);
        await GravadoNoBanco(71);

        var r = await ConciliacaoController().Conciliar(new ConciliarMovimentosDto(Banco, DataConciliacao, [new(70, true), new(71, true)]),
            Conciliar(), default);

        Corpo<IEnumerable<MovimentoDto>>(r).Should().OnlyContain(m => m.Conciliado && m.DataConciliacao == DataConciliacao);
        (await Ler(70))!.Conciliado.Should().BeTrue();
        (await Ler(71))!.Conciliado.Should().BeTrue();
    }

    [Fact]
    public async Task Conciliacao_post_lista_vazia_devolve_400()
        => Erros(await ConciliacaoController().Conciliar(new ConciliarMovimentosDto(Banco, DataConciliacao, []), Conciliar(), default))
            .Should().ContainSingle(e => e.Mensagem == ConciliacaoBancariaService.MsgListaVazia);

    [Fact]
    public async Task Conciliacao_um_movimento_200_e_inexistente_404()
    {
        await GravadoNoBanco(72);
        var c = ConciliacaoController();

        Ids(await c.ConciliarMovimento(72, new ConciliarMovimentoDto(true, DataConciliacao), Conciliar(), default)).Should().Equal(72);
        (await c.ConciliarMovimento(999, new ConciliarMovimentoDto(true, DataConciliacao), Conciliar(), default))
            .Should().BeOfType<NotFoundResult>();
    }

    // ---- Transferência (OP-E5-39) -----------------------------------------------------------------

    private static TransferirDto PedidoDto(decimal valor = 50m) => new(AcaoTransferencia.Caixas, Data, valor, Caixa, OpCaixa, Caixa2, OpCaixa,
        "TRANSFERENCIA", "DOC-T");

    private TransferenciaController TransferenciaController() => new(null!);   // a execução não usa o serviço de valores padrão

    [Fact]
    public async Task Transferencia_post_grava_origem_e_destino()
    {
        await Caixas();

        var r = await TransferenciaController().Transferir(PedidoDto(), Transferir(), default);

        var t = Corpo<TransferenciaRealizadaDto>(r);
        t.Origem.IdCaixaBanco.Should().Be(Caixa);
        t.Origem.IdNatureza.Should().Be(NaturezaTipo.Devedora);
        t.Destino.IdCaixaBanco.Should().Be(Caixa2);
        t.Destino.IdNatureza.Should().Be(NaturezaTipo.Credora);
        t.Destino.Documento.Should().Be("DOC-T");
        (await Ler(t.Destino.IdMovimentoFinanceiro)).Should().NotBeNull();
    }

    [Fact]
    public async Task Transferencia_post_invalida_devolve_400_e_nao_grava()
    {
        await Caixas();

        var r = await TransferenciaController().Transferir(PedidoDto(valor: 0m), Transferir(), default);

        Erros(r).Should().ContainSingle();
        (await Ler(PrimeiroSequencial)).Should().BeNull();
    }
}
