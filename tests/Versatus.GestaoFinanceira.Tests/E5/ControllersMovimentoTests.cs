using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore.Storage;
using Moq;
using Versatus.Framework.Pagination;
using Versatus.Framework.Validation;
using Versatus.GestaoFinanceira.Api.Controllers;
using Versatus.GestaoFinanceira.Application.Handlers.Movimentos;
using Versatus.GestaoFinanceira.Application.Services;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E5;

/// <summary>
/// E5-T07a — controller do movimento (contracts/movimento.md): mapeamento HTTP (200/201/204/400/404) com as consultas
/// mockadas e, no lançamento manual, nos valores padrão e no recálculo, DTO → comando → handler/serviço real (InMemory)
/// → DTO de resposta. As regras (VAL/OP) já têm teste nas E5-T04..T06; aqui só se prova que o contrato chega a elas.
/// </summary>
public sealed partial class MovimentoHandlersTests
{
    private MovimentoController Controller(IMovimentoFinanceiroConsultaService? consultas = null)
        => new(consultas ?? new MovimentoFinanceiroConsultaService(Mock.Of<IMovimentoFinanceiroListaConsulta>(), _repositorio,
            _contexto.Object), _contexto.Object);

    private static MovimentoEdicaoDto Edicao(int id = 0, int caixa = Caixa, int operacao = OpCaixa, decimal valor = 10m,
        NaturezaTipo natureza = NaturezaTipo.Credora, string? historico = "LANCAMENTO", string? documento = null)
        => new(id, caixa, operacao, Data, historico, natureza, valor, documento);

    private static T Corpo<T>(IActionResult r)
        => r.Should().BeAssignableTo<ObjectResult>().Which.Value.Should().BeAssignableTo<T>().Subject;

    private static IReadOnlyList<ValidationError> Erros(IActionResult r)
    {
        var corpo = r.Should().BeOfType<BadRequestObjectResult>().Subject.Value!;
        return (IReadOnlyList<ValidationError>)corpo.GetType().GetProperty("errors")!.GetValue(corpo)!;
    }

    // ---- Consultas --------------------------------------------------------------------------------

    [Fact]
    public async Task Controller_paginado_repassa_o_filtro()
    {
        var consultas = new Mock<IMovimentoFinanceiroConsultaService>();
        var filtro = new FiltroMovimentoDto(IdCaixaBanco: Caixa, Texto: "NF");
        consultas.Setup(c => c.ListarPaginadoAsync(filtro, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PagedResult<MovimentoListaDto>([], 0));

        (await Controller(consultas.Object).ListarPaginado(filtro, default)).Should().BeOfType<OkObjectResult>();
        consultas.VerifyAll();
    }

    [Fact]
    public async Task Consulta_paginada_usa_a_filial_do_usuario_e_pagina_em_memoria()
    {
        var lista = new Mock<IMovimentoFinanceiroListaConsulta>();
        var filtro = new FiltroMovimentoDto(Page: 2, Limit: 2);
        lista.Setup(l => l.ListarAsync(Filial, filtro, It.IsAny<CancellationToken>()))
            .ReturnsAsync([Linha(1), Linha(2), Linha(3)]);

        var r = await new MovimentoFinanceiroConsultaService(lista.Object, _repositorio, _contexto.Object).ListarPaginadoAsync(filtro);

        r.Total.Should().Be(3);
        r.Items.Select(x => x.IdMovimentoFinanceiro).Should().Equal(3);
    }

    private static MovimentoListaDto Linha(int id) => new(id, Filial, Caixa, "CAIXA LOJA", OpCaixa, null, null, Data, Data, null, null,
        NaturezaTipo.Credora, 10m, SituacaoMovimento.Normal, "Normal", ProcessoOrigem.CaixaBanco, "Caixa/Banco", id);

    [Fact]
    public async Task Controller_get_devolve_o_movimento_da_filial_e_404_quando_nao_existe()
    {
        await Gravado(id: 50);
        var c = Controller();

        Corpo<MovimentoDto>(await c.ObterPorId(50, default)).Documento.Should().Be("DOC");
        (await c.ObterPorId(99, default)).Should().BeOfType<NotFoundResult>();
    }

    // ---- Lançamento manual ------------------------------------------------------------------------

    [Fact]
    public async Task Controller_incluir_grava_e_devolve_201_com_o_movimento()
    {
        var r = await Controller().Incluir(new GravarMovimentoDto(Edicao(valor: 25m)), Incluir(), default);

        var criado = r.Should().BeOfType<CreatedAtActionResult>().Subject;
        ((MovimentoDto)criado.Value!).IdMovimentoFinanceiro.Should().Be(PrimeiroSequencial);
        (await Ler(PrimeiroSequencial))!.Valor.Should().Be(25m);
    }

    [Fact]
    public async Task Controller_incluir_sem_confirmacao_acima_do_saldo_devolve_400_no_campo_ConfirmarSaldo()
    {
        SaidaComSaldo(5m);

        var r = await Controller().Incluir(new GravarMovimentoDto(Edicao(valor: 20m, natureza: NaturezaTipo.Devedora)), Incluir(), default);

        Erros(r).Should().ContainSingle(e => e.Campo == LancamentoManual.CampoConfirmarSaldo);
        (await Ler(PrimeiroSequencial)).Should().BeNull();
    }

    [Fact]
    public async Task Controller_incluir_confirmado_acima_do_saldo_grava()
    {
        SaidaComSaldo(5m);

        var r = await Controller().Incluir(new GravarMovimentoDto(Edicao(valor: 20m, natureza: NaturezaTipo.Devedora), ConfirmarSaldo: true),
            Incluir(), default);

        r.Should().BeOfType<CreatedAtActionResult>();
    }

    [Fact]
    public async Task Controller_alterar_muda_o_historico_e_devolve_200()
    {
        var gravado = await Gravado(id: 50);
        var dto = MovimentoDtoMapper.ParaEdicaoDto(gravado) with { Historico = "NOVO HISTORICO" };

        var r = await Controller().Alterar(50, new GravarMovimentoDto(dto), Alterar(), default);

        Corpo<MovimentoDto>(r).Historico.Should().Be("NOVO HISTORICO");
        (await Ler(50))!.Historico.Should().Be("NOVO HISTORICO");
    }

    [Fact]
    public async Task Controller_alterar_outro_campo_devolve_400_da_trava()
    {
        var gravado = await Gravado(id: 50);
        var dto = MovimentoDtoMapper.ParaEdicaoDto(gravado) with { Valor = 99m };

        var r = await Controller().Alterar(50, new GravarMovimentoDto(dto), Alterar(), default);

        Erros(r).Should().ContainSingle(e => e.Mensagem == MovimentoFinanceiroService.MsgAlteracaoSomenteCampos);
    }

    [Fact]
    public async Task Controller_alterar_id_divergente_400_e_inexistente_404()
    {
        var c = Controller();

        Erros(await c.Alterar(50, new GravarMovimentoDto(Edicao(id: 51)), Alterar(), default)).Should().ContainSingle();
        (await c.Alterar(99, new GravarMovimentoDto(Edicao(id: 99)), Alterar(), default)).Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task Controller_excluir_204_e_inexistente_404()
    {
        await Gravado(id: 50);
        var c = Controller();

        (await c.Excluir(50, Excluir(), default)).Should().BeOfType<NoContentResult>();
        (await Ler(50)).Should().BeNull();
        (await c.Excluir(50, Excluir(), default)).Should().BeOfType<NotFoundResult>();
    }

    // ---- Valores padrão da edição (OP-E5-05, 06) --------------------------------------------------

    [Fact]
    public async Task Edicao_novo_sugere_a_data_do_sistema_com_o_parametro()
    {
        _parametros.Setup(p => p.GetParametroValorAsync(MovimentoFinanceiroService.ParametroSugerirDataAtual, Empresa, Filial,
            It.IsAny<CancellationToken>())).ReturnsAsync("True");

        var dto = Corpo<MovimentoEdicaoDto>(await Controller().Novo(Servico(), Persistencia(Servico()), default));

        dto.DataMovimento.Should().Be(DateTime.Today);
        dto.IdProcessoOrigem.Should().Be(ProcessoOrigem.CaixaBanco);
    }

    [Fact]
    public async Task Edicao_operacao_aplica_historico_padrao_e_natureza_sem_gravar()
    {
        var dto = Corpo<MovimentoEdicaoDto>(await Controller().Operacao(
            new EdicaoMovimentoIdDto(Edicao(operacao: 0, historico: null, natureza: 0), OpCaixa), Servico(), default));

        dto.IdOperacao.Should().Be(OpCaixa);
        dto.Historico.Should().Be("SUPRIMENTO");
        dto.IdNatureza.Should().Be(NaturezaTipo.Credora);
        (await Ler(PrimeiroSequencial)).Should().BeNull();
    }

    [Fact]
    public async Task Edicao_operacao_de_outro_tipo_devolve_400()
    {
        var r = await Controller().Operacao(new EdicaoMovimentoIdDto(Edicao(operacao: 0), OpBanco), Servico(), default);

        Erros(r).Should().ContainSingle();
    }

    [Fact]
    public async Task Edicao_caixa_banco_de_outro_tipo_zera_a_operacao()
    {
        var dto = Corpo<MovimentoEdicaoDto>(await Controller().CaixaBanco(new EdicaoMovimentoIdDto(Edicao(), Banco), Servico(), default));

        dto.IdCaixaBanco.Should().Be(Banco);
        dto.IdOperacao.Should().Be(0);
    }

    [Fact]
    public async Task Edicao_natureza_e_natureza_da_entidade()
    {
        var c = Controller();

        Corpo<MovimentoEdicaoDto>(await c.Natureza(new EdicaoMovimentoNaturezaDto(Edicao(), NaturezaTipo.Devedora), Servico(), default))
            .IdNatureza.Should().Be(NaturezaTipo.Devedora);
        Corpo<MovimentoEdicaoDto>(await c.NaturezaEntidade(new EdicaoMovimentoNaturezaDto(Edicao(), NaturezaTipo.Credora), Servico(), default))
            .IdNaturezaEntidade.Should().Be(NaturezaTipo.Credora);
    }

    [Fact]
    public async Task Edicao_ligar_movimento_de_entidade_limpa_a_entidade()
    {
        var dto = Corpo<MovimentoEdicaoDto>(await Controller().LancaMovtoEntidade(
            new EdicaoMovimentoLancaEntidadeDto(Edicao() with { IdEntidade = 33 }, true)));

        dto.LancaMovtoEntidade.Should().BeTrue();
        dto.IdEntidade.Should().BeNull();
    }

    // ---- Recálculo do saldo (OP-E5-44) ------------------------------------------------------------

    private RecalcularSaldoCaixaBancoHandler Recalculo()
    {
        _gravacaoSaldo.Setup(g => g.IniciarTransacaoAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Mock.Of<IDbContextTransaction>());
        _gravacaoSaldo.Setup(g => g.ListarSaldosPersistidosAsync(Filial, It.IsAny<FiltroRecalculoSaldo>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _gravacaoSaldo.Setup(g => g.ListarMovimentosRecalculoAsync(Filial, It.IsAny<FiltroRecalculoSaldo>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        return new RecalcularSaldoCaixaBancoHandler(Saldo(), _gravacaoSaldo.Object, _contexto.Object);
    }

    [Fact]
    public async Task Controller_recalculo_sem_conta_devolve_400()
    {
        var r = await Controller().RecalcularSaldo(new RecalcularSaldoDto(null, null, false, false), Recalculo(), default);

        Erros(r).Should().ContainSingle(e => e.Mensagem == RecalculoSaldoFinanceiroValidador.MsgNenhumaConta);
    }

    [Fact]
    public async Task Controller_recalculo_valido_devolve_a_mensagem_de_conclusao()
    {
        var r = await Controller().RecalcularSaldo(new RecalcularSaldoDto(null, null, true, true), Recalculo(), default);

        var corpo = r.Should().BeOfType<OkObjectResult>().Subject.Value!;
        corpo.GetType().GetProperty("message")!.GetValue(corpo).Should().Be(RecalcularSaldoCaixaBancoHandler.MsgConcluido);
    }
}
