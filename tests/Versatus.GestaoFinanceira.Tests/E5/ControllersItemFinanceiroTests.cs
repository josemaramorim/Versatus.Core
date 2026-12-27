using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Versatus.Framework.Pagination;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Api.Controllers;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E5;

/// <summary>
/// E5-T07a — controller do item financeiro (contracts/movimento.md §Item financeiro): mapeamento HTTP com o serviço da
/// E5-T04a mockado. As regras (VAL-E5-51..57, OP-E5-25..27) têm teste em ItemFinanceiroServiceTests.
/// </summary>
public sealed class ControllersItemFinanceiroTests
{
    private readonly Mock<IItemFinanceiroService> _service = new();

    private ItemFinanceiroController Controller() => new(_service.Object);

    private static readonly SalvarItemFinanceiroDto Salvar = new("JUROS", NaturezaTipo.Credora, CalculoItemFinanceiro.Somar,
        ItemFinanceiroAplicar.DepoisVencimento, ItemFinanceiroAplicacao.ValorCalculado, 0, 1m, null, null, null, false, true, false, false);

    private static ItemFinanceiroDto Item(int id) => new(id, "JUROS", NaturezaTipo.Credora, CalculoItemFinanceiro.Somar,
        ItemFinanceiroAplicar.DepoisVencimento, ItemFinanceiroAplicacao.ValorCalculado, 0, 1m, null, null, null, false, true, false, false, []);

    private static ValidationError Erro(string mensagem) => new("IdItemFinanceiro", mensagem);

    [Fact]
    public async Task Paginado_repassa_o_filtro()
    {
        var filtro = new FiltroItemFinanceiroDto("JU", true);
        _service.Setup(s => s.ListarPaginadoAsync(filtro, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PagedResult<ItemFinanceiroListaDto>([], 0));

        (await Controller().ListarPaginado(filtro, default)).Should().BeOfType<OkObjectResult>();
        _service.VerifyAll();
    }

    [Fact]
    public async Task Get_200_e_inexistente_404()
    {
        _service.Setup(s => s.ObterPorIdAsync(3, It.IsAny<CancellationToken>())).ReturnsAsync(Item(3));

        (await Controller().ObterPorId(3, default)).Should().BeOfType<OkObjectResult>();
        (await Controller().ObterPorId(9, default)).Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task Criar_201_e_validacao_400()
    {
        _service.SetupSequence(s => s.CriarAsync(Salvar, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ItemFinanceiroDto>.Ok(Item(7)))
            .ReturnsAsync(Result<ItemFinanceiroDto>.Fail(Erro("Descrição obrigatória.")));

        (await Controller().Criar(Salvar, default)).Should().BeOfType<CreatedAtActionResult>()
            .Which.RouteValues!["id"].Should().Be(7);
        (await Controller().Criar(Salvar, default)).Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task Atualizar_200_e_inexistente_404()
    {
        _service.Setup(s => s.AtualizarAsync(3, Salvar, It.IsAny<CancellationToken>())).ReturnsAsync(Result<ItemFinanceiroDto>.Ok(Item(3)));
        _service.Setup(s => s.AtualizarAsync(9, Salvar, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ItemFinanceiroDto>.Fail(Erro(ItemFinanceiroService.MsgNaoEncontrado)));

        (await Controller().Atualizar(3, Salvar, default)).Should().BeOfType<OkObjectResult>();
        (await Controller().Atualizar(9, Salvar, default)).Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task Excluir_204_em_uso_400_e_inexistente_404()
    {
        _service.Setup(s => s.ExcluirAsync(3, It.IsAny<CancellationToken>())).ReturnsAsync(ValidationResult.Ok());
        _service.Setup(s => s.ExcluirAsync(4, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ValidationResult.Fail(Erro(ItemFinanceiroService.MsgItemEmUso)));
        _service.Setup(s => s.ExcluirAsync(9, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ValidationResult.Fail(Erro(ItemFinanceiroService.MsgNaoEncontrado)));

        (await Controller().Excluir(3, default)).Should().BeOfType<NoContentResult>();
        (await Controller().Excluir(4, default)).Should().BeOfType<BadRequestObjectResult>();
        (await Controller().Excluir(9, default)).Should().BeOfType<NotFoundResult>();
    }
}
