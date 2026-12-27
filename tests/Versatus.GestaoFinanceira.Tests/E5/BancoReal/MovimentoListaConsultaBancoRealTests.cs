using FluentAssertions;
using Versatus.GestaoFinanceira.Domain.DTOs;
using Versatus.GestaoFinanceira.Infrastructure.Repositories;
using Versatus.SharedKernel.Enums;

namespace Versatus.GestaoFinanceira.Tests.E5.BancoReal;

// Cobre (E5-T07a): a listagem do lançamento manual sobre a view VWLMOVIMENTOFINANCEIRO no SQL Server de dev — colunas,
// filtros e a Q28 (sem processo de origem, o INNER JOIN da view tira o movimento da lista). Os movimentos são gravados pelo
// handler da inclusão dentro da transação externa da classe, sempre desfeita no fim.
public sealed partial class MovimentoHandlersBancoRealTests
{
    private MovimentoFinanceiroListaConsulta Lista() => new(_leitura);

    private async Task<int> IncluirParaLista(DateTime data, decimal valor, string documento)
    {
        var movimento = Lancamento(data, valor);
        movimento.Documento = documento;
        var r = await Incluir(movimento);
        r.IsSuccess.Should().BeTrue(string.Join("; ", r.Errors.Select(e => e.Mensagem)));
        return r.Value!.IdMovimentoFinanceiro;
    }

    [Fact]
    public async Task Lista_traz_as_colunas_da_view_com_os_filtros()
    {
        var primeiro = await IncluirParaLista(D05, 25m, "T07A-LISTA-1");
        var segundo = await IncluirParaLista(D06, 40m, "T07A-LISTA-2");

        var todos = await Lista().ListarAsync(Filial, new FiltroMovimentoDto(IdCaixaBanco: Caixa, Texto: "T07A-LISTA"));

        todos.Select(x => x.IdMovimentoFinanceiro).Should().Equal(primeiro, segundo);   // por data e id
        var linha = todos[0];
        linha.IdFilial.Should().Be(Filial);
        linha.IdCaixaBanco.Should().Be(Caixa);
        linha.DescricaoCaixaBanco.Should().NotBeNullOrEmpty();
        linha.IdOperacao.Should().Be(_operacao.IdOperacao);
        linha.DataMovimento.Should().Be(D05);
        linha.Valor.Should().Be(25m);
        linha.Historico.Should().Be("T06B BANCO REAL");
        linha.IdNatureza.Should().Be(Natureza);
        linha.IdSituacao.Should().Be(SituacaoMovimento.Normal);
        linha.DescricaoSituacao.Should().NotBeNullOrEmpty();
        linha.IdProcessoOrigem.Should().Be(ProcessoOrigem.CaixaBanco);
        linha.DescricaoProcessoOrigem.Should().NotBeNullOrEmpty();

        (await Lista().ListarAsync(Filial, new FiltroMovimentoDto(Caixa, D06, D06, SituacaoMovimento.Normal, Natureza, "T07A-LISTA")))
            .Select(x => x.IdMovimentoFinanceiro).Should().Equal(segundo);
        (await Lista().ListarAsync(Filial, new FiltroMovimentoDto(Caixa, Texto: "T06B BANCO")))
            .Select(x => x.IdMovimentoFinanceiro).Should().Contain([primeiro, segundo]);   // o texto procura também no histórico
        (await Lista().ListarAsync(Filial, new FiltroMovimentoDto(Caixa, Situacao: SituacaoMovimento.Cancelado, Texto: "T07A-LISTA")))
            .Should().BeEmpty();
        (await Lista().ListarAsync(Filial + 1, new FiltroMovimentoDto(Texto: "T07A-LISTA"))).Should().BeEmpty();
    }

    [Fact]
    public async Task Q28_movimento_sem_processo_de_origem_nao_aparece_na_lista()
    {
        var id = await IncluirParaLista(D05, 25m, "T07A-Q28");
        await Sql($"UPDATE FINMOVIMENTO SET IDPROCESSOORIGEM = NULL WHERE IDGLOFILIAL = {Filial} AND IDFINMOVIMENTO = {id}");

        (await Lista().ListarAsync(Filial, new FiltroMovimentoDto(Texto: "T07A-Q28"))).Should().BeEmpty();
    }
}
