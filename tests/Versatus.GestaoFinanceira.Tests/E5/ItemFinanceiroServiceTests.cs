using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Moq;
using Versatus.AcessoGlobal.Domain.Repositories;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Domain.ItensFinanceiros;
using Versatus.GestaoFinanceira.Domain.Repositories;
using Versatus.GestaoFinanceira.Domain.Services;
using Versatus.GestaoFinanceira.Infrastructure;
using Versatus.GestaoFinanceira.Infrastructure.Repositories;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E5;

/// <summary>
/// E5-T04a — cadastro do item financeiro: 1 teste por VAL-E5-51..57 e VAL-E1-11 (matriz-rtv.md#E5) e os fluxos
/// OP-E5-25..27 (matriz-rot.md#E5), num banco InMemory compartilhado pelos contextos de escrita e leitura.
/// </summary>
public sealed class ItemFinanceiroServiceTests : IDisposable
{
    private const int Empresa = 1;
    private const int Filial = 10;
    private const int OutraFilial = 20;
    private const int Usuario = 5;
    private const int ProximoId = 900;

    private readonly string _banco = Guid.NewGuid().ToString();
    private readonly InMemoryDatabaseRoot _raiz = new();
    private readonly DbContextOptions<GestaoFinanceiraDbContext> _opcoes;
    private readonly GestaoFinanceiraDbContext _context;
    private readonly GestaoFinanceiraReadDbContext _readContext;
    private readonly Mock<IItemFinanceiroConsulta> _consulta = new();
    private readonly Mock<IParametroRepository> _parametros = new();
    private readonly Mock<IGeradorSequencial> _sequencial = new();
    private readonly Mock<IContextoExecucao> _contexto = new();
    private int _gerados;

    public ItemFinanceiroServiceTests()
    {
        _opcoes = new DbContextOptionsBuilder<GestaoFinanceiraDbContext>()
            .UseInMemoryDatabase(_banco, _raiz)
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        _context = new GestaoFinanceiraDbContext(_opcoes);
        _readContext = new GestaoFinanceiraReadDbContext(new DbContextOptionsBuilder<GestaoFinanceiraReadDbContext>()
            .UseInMemoryDatabase(_banco, _raiz)
            .Options);

        _contexto.SetupGet(x => x.IdEmpresa).Returns(Empresa);
        _contexto.SetupGet(x => x.IdFilial).Returns(Filial);
        _contexto.SetupGet(x => x.IdUsuario).Returns(Usuario);
        _sequencial.Setup(x => x.ProximoAsync(ItemFinanceiroService.NomeSequencial, SequencialTipo.Geral, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => ProximoId + _gerados++);
        _consulta.Setup(x => x.ObterTipoClasseAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(34);
        UsaClasse(false);
    }

    public void Dispose()
    {
        _context.Dispose();
        _readContext.Dispose();
    }

    private ItemFinanceiroService Servico()
        => new(new ItemFinanceiroRepository(_context, _readContext), _consulta.Object, _parametros.Object, _sequencial.Object, _contexto.Object);

    private void UsaClasse(bool ligado)
        => _parametros.Setup(x => x.GetParametroValorAsync(ItemFinanceiroService.ParametroUsaClasse, Empresa, Filial, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ligado ? "True" : "False");

    private void Rotulo(Enum valor, string rotulo)
        => _consulta.Setup(x => x.ObterRotuloEnumeradoAsync(Convert.ToInt32(valor), It.IsAny<CancellationToken>())).ReturnsAsync(rotulo);

    private static SalvarItemFinanceiroDto Dto(
        CalculoItemFinanceiro calculo = CalculoItemFinanceiro.Somar,
        ItemFinanceiroAplicacao aplicacao = ItemFinanceiroAplicacao.ValorParcelado,
        decimal valor = 10m,
        bool padrao = false,
        int? dias = 0,
        ItemFinanceiroAplicar aplicar = ItemFinanceiroAplicar.DepoisVencimento,
        params SalvarItemFinanceiroOperacaoDto[] operacoes)
        => new("Juros", NaturezaTipo.Credora, calculo, aplicar, aplicacao, dias, valor, false, null, null, padrao, true, false, false, operacoes);

    private async Task SemearAsync(params object[] entidades)
    {
        await using var ctx = new GestaoFinanceiraDbContext(_opcoes);
        ctx.AddRange(entidades);
        await ctx.SaveChangesAsync();
    }

    private static ItemFinanceiro Item(int id, string descricao = "Item", bool ativo = true, params (int operacao, int filial)[] operacoes)
    {
        var item = new ItemFinanceiro
        {
            IdItemFinanceiro = id, Descricao = descricao, Ativo = ativo, IdCalculo = CalculoItemFinanceiro.Somar,
            IdAplicacao = ItemFinanceiroAplicacao.ValorParcelado, IdAplicar = ItemFinanceiroAplicar.DepoisVencimento, Valor = 5m,
        };
        foreach (var (operacao, filial) in operacoes)
            item.AdicionarOperacao(new ItemFinanceiroOperacao { IdItemFinanceiro = id, IdFilial = filial, IdOperacao = operacao });
        return item;
    }

    private async Task<ItemFinanceiro?> LerAsync(int id)
    {
        await using var ctx = new GestaoFinanceiraDbContext(_opcoes);
        return await ctx.ItensFinanceiros.Include(x => x.Operacoes).AsNoTracking().FirstOrDefaultAsync(x => x.IdItemFinanceiro == id);
    }

    // ---- VAL-E5-51..54 (ItemFinanceiro.Validate e setters) ----------------------------------------------

    [Fact]
    public async Task VAL_E5_51_padrao_sem_valor_e_recusado()
    {
        var resultado = await Servico().CriarAsync(Dto(valor: 0m, padrao: true));

        resultado.IsSuccess.Should().BeFalse();
        resultado.Errors.Single().Mensagem.Should().Be("Ao MARCAR a opção 'Padrão', deve ser informado valor.");
    }

    [Fact]
    public async Task VAL_E5_52_calculo_diferente_de_somar_subtrair_sem_valor_e_recusado_com_o_rotulo()
    {
        Rotulo(CalculoItemFinanceiro.MultiplicarSomar, "Multiplicar e somar");

        var resultado = await Servico().CriarAsync(Dto(calculo: CalculoItemFinanceiro.MultiplicarSomar, valor: 0m));

        resultado.Errors.Single().Mensagem.Should().Be("Para o tipo de cálculo 'Multiplicar e somar', deve ser informado valor.");
    }

    [Fact]
    public async Task VAL_E5_52_somar_sem_valor_e_nao_padrao_e_aceito()
    {
        var resultado = await Servico().CriarAsync(Dto(calculo: CalculoItemFinanceiro.Somar, valor: 0m));

        resultado.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task VAL_E5_53_somar_subtrair_com_aplicacao_valor_calculado_e_recusado()
    {
        Rotulo(CalculoItemFinanceiro.Subtrair, "Subtrair");
        Rotulo(ItemFinanceiroAplicacao.ValorCalculado, "Valor calculado");

        var resultado = await Servico().CriarAsync(Dto(calculo: CalculoItemFinanceiro.Subtrair, aplicacao: ItemFinanceiroAplicacao.ValorCalculado));

        resultado.Errors.Single().Mensagem.Should()
            .Be("Para o tipo de cálculo 'Subtrair', deve ser informado o tipo aplicação DIFERENTE de (Valor calculado).");
    }

    [Theory]
    [InlineData(CalculoItemFinanceiro.PercentualSomar, 100.01)]
    [InlineData(CalculoItemFinanceiro.PercentualSubtrair, 150)]
    [InlineData(CalculoItemFinanceiro.Somar, -1)]
    public async Task VAL_E5_54_valor_fora_da_faixa_e_recusado(CalculoItemFinanceiro calculo, double valor)
    {
        var resultado = await Servico().CriarAsync(Dto(calculo: calculo, valor: (decimal)valor));

        resultado.Errors.Single().Mensagem.Should().Be(DocumentoValidador.MsgValorForaFaixa);
    }

    [Fact]
    public async Task VAL_E5_54_percentual_ate_100_e_somar_acima_de_100_sao_aceitos()
    {
        (await Servico().CriarAsync(Dto(calculo: CalculoItemFinanceiro.PercentualSomar, valor: 100m))).IsSuccess.Should().BeTrue();
        (await Servico().CriarAsync(Dto(calculo: CalculoItemFinanceiro.Somar, valor: 250m))).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task VAL_E5_54_dias_negativos_sao_recusados_pela_faixa_da_base()
    {
        var resultado = await Servico().CriarAsync(Dto(dias: -1));

        resultado.Errors.Single().Mensagem.Should().Be(DocumentoValidador.MsgValorForaFaixa);
    }

    [Fact]
    public async Task Q15_nao_aplicar_zera_os_dias()
    {
        var resultado = await Servico().CriarAsync(Dto(dias: 30, aplicar: ItemFinanceiroAplicar.NaoAplicar));

        resultado.Value!.Dias.Should().Be(0);
        (await LerAsync(ProximoId))!.Dias.Should().Be(0);
    }

    // ---- VAL-E5-55..57 (ItemFinanceiroOperacao) --------------------------------------------------------

    [Fact]
    public async Task VAL_E5_55_usa_classe_exige_classe_na_operacao()
    {
        UsaClasse(true);

        var resultado = await Servico().CriarAsync(Dto(operacoes: new SalvarItemFinanceiroOperacaoDto(7)));

        resultado.Errors.Single().Mensagem.Should().Be("Deve ser informada a classe para a disponibilidade do item financeiro.");
    }

    [Fact]
    public async Task VAL_E5_55_sem_usa_classe_a_operacao_sem_classe_e_aceita()
    {
        var resultado = await Servico().CriarAsync(Dto(operacoes: new SalvarItemFinanceiroOperacaoDto(7)));

        resultado.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task VAL_E5_56_operacao_repetida_na_lista_e_recusada_mesmo_em_filiais_diferentes()
    {
        var resultado = await Servico().CriarAsync(Dto(operacoes:
            [new SalvarItemFinanceiroOperacaoDto(7), new SalvarItemFinanceiroOperacaoDto(7, OutraFilial)]));

        resultado.Errors.Single().Mensagem.Should().Be("Esta operação já foi informada.");
    }

    [Fact]
    public async Task VAL_E5_57_operacao_de_linha_gravada_nao_muda()
    {
        await SemearAsync(Item(1, operacoes: (7, Filial)));

        var resultado = await Servico().AtualizarAsync(1, Dto(operacoes: new SalvarItemFinanceiroOperacaoDto(8, Filial, IdOperacaoGravada: 7)));

        resultado.Errors.Single().Mensagem.Should().Be("Valor inválido.\r\nNÃO é permitido alterar operação após ter sido salvo.");
        (await LerAsync(1))!.Operacoes.Single().IdOperacao.Should().Be(7);
    }

    [Fact]
    public async Task Classe_sintetica_e_recusada()
    {
        _consulta.Setup(x => x.ObterTipoClasseAsync(3, Filial, It.IsAny<CancellationToken>())).ReturnsAsync(ItemFinanceiroService.IdSintetico);

        var resultado = await Servico().CriarAsync(Dto(operacoes: new SalvarItemFinanceiroOperacaoDto(7, IdClasse: 3)));

        resultado.Errors.Single().Mensagem.Should().Be("Classe deve ser do tipo 'analítico'.");
    }

    [Fact]
    public async Task Classe_inexistente_na_filial_da_linha_e_recusada()
    {
        _consulta.Setup(x => x.ObterTipoClasseAsync(3, OutraFilial, It.IsAny<CancellationToken>())).ReturnsAsync((int?)null);

        var resultado = await Servico().CriarAsync(Dto(operacoes: new SalvarItemFinanceiroOperacaoDto(7, OutraFilial, IdClasse: 3)));

        resultado.Errors.Single().Mensagem.Should().Be(ItemFinanceiroService.MsgClasseNaoEncontrada);
    }

    [Fact]
    public async Task Classe_zero_vira_nula_e_conta_como_nao_informada()
    {
        UsaClasse(true);

        var resultado = await Servico().CriarAsync(Dto(operacoes: new SalvarItemFinanceiroOperacaoDto(7, IdClasse: 0)));

        resultado.Errors.Single().Mensagem.Should().Be(ItemFinanceiroValidador.MsgClasseObrigatoria);
    }

    // ---- VAL-E1-11 (ItemFinanceiroBase.ValidarItemFinanceiro) -------------------------------------------

    [Fact]
    public void VAL_E1_11_item_sem_operacoes_aceita_qualquer_operacao()
        => ItemFinanceiroValidador.AceitaOperacao([], 99).Should().BeTrue();

    [Fact]
    public void VAL_E1_11_item_com_operacoes_so_aceita_as_vinculadas()
    {
        ItemFinanceiroValidador.AceitaOperacao([7, 8], 8).Should().BeTrue();
        ItemFinanceiroValidador.AceitaOperacao([7, 8], 9).Should().BeFalse();
        ItemFinanceiroValidador.MsgItemOperacao.Should().Be("O Item Financeiro {0} não é válido para a Operação {1}");
    }

    // ---- OP-E5-25 / 27 (inclusão e alteração) ----------------------------------------------------------

    [Fact]
    public async Task OP_E5_25_inclusao_usa_sequencial_geral_auditoria_e_filial_do_usuario_nas_operacoes()
    {
        var resultado = await Servico().CriarAsync(Dto(operacoes:
            [new SalvarItemFinanceiroOperacaoDto(7, IdHistoricoPadrao: 2), new SalvarItemFinanceiroOperacaoDto(8, OutraFilial)]));

        resultado.IsSuccess.Should().BeTrue();
        var gravado = (await LerAsync(ProximoId))!;
        gravado.IdUsuarioInclusao.Should().Be(Usuario);
        gravado.DataInclusao.Should().Be(DateTime.Today);
        gravado.IdUsuarioAlteracao.Should().BeNull();
        gravado.Operacoes.Should().HaveCount(2);
        gravado.Operacoes.Single(o => o.IdOperacao == 7).IdFilial.Should().Be(Filial);
        gravado.Operacoes.Single(o => o.IdOperacao == 7).IdHistoricoPadrao.Should().Be(2);
        gravado.Operacoes.Single(o => o.IdOperacao == 8).IdFilial.Should().Be(OutraFilial);
        gravado.Operacoes.Should().OnlyContain(o => o.IdUsuarioInclusao == Usuario);
        _sequencial.Verify(x => x.ProximoAsync("ItemFinanceiro", SequencialTipo.Geral, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task OP_E5_27_alteracao_remove_atualiza_e_inclui_operacoes_com_auditoria()
    {
        await SemearAsync(Item(1, operacoes: [(7, Filial), (8, Filial), (9, OutraFilial)]));

        var resultado = await Servico().AtualizarAsync(1, Dto(valor: 12m, operacoes:
            [new SalvarItemFinanceiroOperacaoDto(7, Filial, IdHistoricoPadrao: 4, IdOperacaoGravada: 7),
             new SalvarItemFinanceiroOperacaoDto(9, OutraFilial, IdOperacaoGravada: 9),
             new SalvarItemFinanceiroOperacaoDto(10)]));

        resultado.IsSuccess.Should().BeTrue();
        var gravado = (await LerAsync(1))!;
        gravado.Valor.Should().Be(12m);
        gravado.IdUsuarioAlteracao.Should().Be(Usuario);
        gravado.Operacoes.Select(o => (o.IdOperacao, o.IdFilial)).Should().BeEquivalentTo([(7, Filial), (9, OutraFilial), (10, Filial)]);
        var alterada = gravado.Operacoes.Single(o => o.IdOperacao == 7);
        alterada.IdHistoricoPadrao.Should().Be(4);
        alterada.IdUsuarioAlteracao.Should().Be(Usuario);
        gravado.Operacoes.Single(o => o.IdOperacao == 10).IdUsuarioInclusao.Should().Be(Usuario);
    }

    [Fact]
    public async Task OP_E5_25_alteracao_recusada_nao_muda_o_item()
    {
        await SemearAsync(Item(1, "Original"));

        var resultado = await Servico().AtualizarAsync(1, Dto(valor: 0m, padrao: true));

        resultado.IsSuccess.Should().BeFalse();
        var gravado = (await LerAsync(1))!;
        gravado.Valor.Should().Be(5m);
        gravado.Descricao.Should().Be("Original");
    }

    [Fact]
    public async Task OP_E5_25_alteracao_de_item_inexistente_e_recusada()
    {
        var resultado = await Servico().AtualizarAsync(404, Dto());

        resultado.Errors.Single().Mensagem.Should().Be(ItemFinanceiroService.MsgNaoEncontrado);
    }

    // ---- OP-E5-26 (exclusão) ---------------------------------------------------------------------------

    [Fact]
    public async Task OP_E5_26_exclusao_apaga_as_operacoes_e_o_item()
    {
        await SemearAsync(Item(1, operacoes: [(7, Filial), (8, OutraFilial)]));

        var resultado = await Servico().ExcluirAsync(1);

        resultado.IsValid.Should().BeTrue();
        (await LerAsync(1)).Should().BeNull();
        await using var ctx = new GestaoFinanceiraDbContext(_opcoes);
        (await ctx.ItemFinanceiroOperacoes.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task OP_E5_26_item_ja_utilizado_nao_e_excluido()
    {
        await SemearAsync(Item(1, operacoes: (7, Filial)));
        _consulta.Setup(x => x.ItemEmUsoAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var resultado = await Servico().ExcluirAsync(1);

        resultado.Errors.Single().Mensagem.Should().Be("Este item financeiro já foi utilizado e não pode ser excluído.");
        (await LerAsync(1))!.Operacoes.Should().HaveCount(1);
    }

    [Fact]
    public async Task OP_E5_26_exclusao_de_item_inexistente_e_recusada()
        => (await Servico().ExcluirAsync(404)).Errors.Single().Mensagem.Should().Be(ItemFinanceiroService.MsgNaoEncontrado);

    // ---- Consultas -------------------------------------------------------------------------------------

    [Fact]
    public async Task Consulta_pagina_em_memoria_filtra_por_texto_e_ativo()
    {
        await SemearAsync(Item(1, "Juros"), Item(2, "Multa"), Item(3, "Juros de mora", ativo: false), Item(4, "Desconto"));

        var pagina = await Servico().ListarPaginadoAsync(new FiltroItemFinanceiroDto(Texto: "Juros", Ativo: true));
        var todos = await Servico().ListarPaginadoAsync(new FiltroItemFinanceiroDto(Page: 2, Limit: 3));

        pagina.Items.Select(x => x.IdItemFinanceiro).Should().Equal(1);
        todos.Total.Should().Be(4);
        todos.Items.Select(x => x.IdItemFinanceiro).Should().Equal(4);
    }

    [Fact]
    public async Task Consulta_por_id_traz_as_operacoes_de_todas_as_filiais()
    {
        await SemearAsync(Item(1, operacoes: [(8, OutraFilial), (7, Filial)]));

        var dto = await Servico().ObterPorIdAsync(1);

        dto!.Operacoes.Select(o => (o.IdOperacao, o.IdFilial)).Should().Equal((7, Filial), (8, OutraFilial));
        (await Servico().ObterPorIdAsync(404)).Should().BeNull();
    }
}
