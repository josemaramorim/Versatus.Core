using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Api.Controllers;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Movimentos;

namespace Versatus.GestaoFinanceira.Tests.E5;

/// <summary>
/// E5-T07b — valores padrão da transferência pelo controller (contracts/movimento.md §Transferência): DTO → serviço real da
/// E5-T04d2 → DTO, e o lookup da operação do destino (AlterarOperacaoDestinoAsync, VAL-E5-81..83). As regras de cada ação
/// têm teste no restante desta classe.
/// </summary>
public sealed partial class TransferenciaContasPadraoTests
{
    private TransferenciaController Controller() => new(Servico());

    private static EstadoTransferenciaDto Estado(AcaoTransferencia acao, int? origem = null, int? opOrigem = null, int? destino = null,
        int? opDestino = null) => new(acao, origem, opOrigem, destino, opDestino);

    private static EstadoTransferenciaDto Corpo(IActionResult r)
        => r.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeOfType<EstadoTransferenciaDto>().Subject;

    private static IReadOnlyList<ValidationError> Erros(IActionResult r)
    {
        var corpo = r.Should().BeOfType<BadRequestObjectResult>().Subject.Value!;
        return (IReadOnlyList<ValidationError>)corpo.GetType().GetProperty("errors")!.GetValue(corpo)!;
    }

    [Fact]
    public async Task Controller_executar_devolve_as_contas_e_operacoes_padrao()
    {
        var e = Corpo(await Controller().Executar(new ExecutarTransferenciaDto(AcaoTransferencia.Deposito, Hoje, 100m), default));

        e.Should().BeEquivalentTo(new EstadoTransferenciaDto(AcaoTransferencia.Deposito, Caixa1, OpCaixa, Banco4, OpBanco, Avisos: []));
    }

    [Fact]
    public async Task Controller_executar_sem_acao_devolve_400()
        => Erros(await Controller().Executar(new ExecutarTransferenciaDto(null, Hoje, 10m), default))
            .Should().ContainSingle(x => x.Mensagem == "Deve ser selecionado a ação da transferência.");

    [Fact]
    public async Task Controller_conta_origem_no_resgate_sugere_o_destino()
    {
        var e = Corpo(await Controller().ContaOrigem(new EdicaoTransferenciaDto(Estado(AcaoTransferencia.ResgateContaInvestimento), Invest7),
            default));

        e.IdCaixaBancoOrigem.Should().Be(Invest7);
        e.IdCaixaBancoDestino.Should().Be(Banco4);
    }

    [Fact]
    public async Task Controller_conta_destino_e_operacao_origem()
    {
        var c = Controller();

        Corpo(await c.ContaDestino(new EdicaoTransferenciaDto(Estado(AcaoTransferencia.Deposito, Caixa1, OpCaixa), Banco4), default))
            .IdOperacaoDestino.Should().Be(OpBanco);
        Corpo(await c.OperacaoOrigem(new EdicaoTransferenciaDto(Estado(AcaoTransferencia.Saque, Banco4, null, Caixa1), OpBanco), default))
            .IdOperacaoDestino.Should().Be(OpCaixa);
    }

    [Fact]
    public async Task Operacao_destino_aceita_muda_so_a_operacao_e_recusada_nao_troca()
    {
        var c = Controller();
        var deposito = Estado(AcaoTransferencia.Deposito, Caixa1, OpCaixa, Banco4);

        var aceita = Corpo(await c.OperacaoDestino(new EdicaoTransferenciaDto(deposito, OpBanco), default));
        aceita.Should().BeEquivalentTo(deposito with { IdOperacaoDestino = OpBanco, Avisos = [] });

        Erros(await c.OperacaoDestino(new EdicaoTransferenciaDto(deposito, OpCaixa), default)).Should().ContainSingle();
        Corpo(await c.OperacaoDestino(new EdicaoTransferenciaDto(deposito with { IdOperacaoDestino = OpBanco }, null), default))
            .IdOperacaoDestino.Should().BeNull();
    }
}
