using FluentAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Versatus.Framework.Repositories;
using Versatus.Framework.Sequences;
using Versatus.GestaoFinanceira.Infrastructure;
using Versatus.Infra.Data.Context;
using Versatus.Infra.Data.Repositories;

namespace Versatus.GestaoFinanceira.Tests.Sequencial;

// Cobre (fix/sequencial-transacao): o SetSequencial do legado (GeradorSequencial.cs 293-469) contra GLOSEQUENCIAL /
// GLOSEQUENCIALITEM no SQL Server de dev — o número na transação aberta no contexto de escrita do módulo (e desfeito
// com ela), o incremento atômico, o filtro de empresa/filial, e a criação do sequencial e do item (MAX + 1, IDTIPO
// 230/231/232, o "Sequencial" acompanhando o id do pai).
//
// Tudo numa transação externa sempre desfeita no fim: nada fica gravado. O CI pula esta classe (Categoria=BancoReal).
[Trait("Categoria", "BancoReal")]
public sealed class SequenciaRepositoryBancoRealTests : IAsyncLifetime
{
    private const int Filial = 1;
    private const int Empresa = 1;
    private const string Existente = "Dominio";                    // GLOSEQUENCIAL real, com item na filial 1
    private const string Novo = "TesteSequencialFixTransacao";    // não existe no banco

    private SqlConnection _conexao = null!;
    private GestaoFinanceiraDbContext _modulo = null!;
    private VersatusDbContext _framework = null!;
    private IDbContextTransaction _externa = null!;

    public async Task InitializeAsync()
    {
        var conexao = Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION");
        if (string.IsNullOrWhiteSpace(conexao))
            throw new InvalidOperationException("Defina VERSATUS_SQL_CONNECTION para rodar os testes BancoReal.");

        _conexao = new SqlConnection(conexao);
        await _conexao.OpenAsync();
        _modulo = new GestaoFinanceiraDbContext(new DbContextOptionsBuilder<GestaoFinanceiraDbContext>().UseSqlServer(_conexao).Options);
        // O contexto do framework numa conexão própria (como na WebAPI): ele não pode ser usado enquanto o módulo tem transação
        _framework = new VersatusDbContext(new DbContextOptionsBuilder<VersatusDbContext>().UseSqlServer(conexao).Options);
        _externa = await _modulo.Database.BeginTransactionAsync();
    }

    public async Task DisposeAsync()
    {
        await _externa.RollbackAsync();
        await _externa.DisposeAsync();
        await _framework.DisposeAsync();
        await _modulo.DisposeAsync();
        await _conexao.DisposeAsync();
    }

    private SequenciaRepository Repositorio() => new(_framework, [new ParticipanteTransacaoEf<GestaoFinanceiraDbContext>(_modulo)]);

    [Fact]
    public async Task Existente_incrementa_na_transacao_do_modulo()
    {
        var antes = await Numero(Existente, null, Filial);

        var numero = await Repositorio().ProximoAsync(Existente, SequencialTipo.Filial, null, Filial);

        numero.Should().Be(antes + 1);
        (await Numero(Existente, null, Filial)).Should().Be(antes + 1);
    }

    [Fact]
    public async Task Rollback_da_transacao_do_modulo_devolve_o_numero()
    {
        var antes = await Numero(Existente, null, Filial);
        await _externa.CreateSavepointAsync("SEQ");

        await Repositorio().ProximoAsync(Existente, SequencialTipo.Filial, null, Filial);
        await Repositorio().ProximoAsync(Existente, SequencialTipo.Filial, null, Filial);
        await _externa.RollbackToSavepointAsync("SEQ");

        (await Numero(Existente, null, Filial)).Should().Be(antes);
    }

    [Fact]
    public async Task Novo_cria_o_pai_com_max_mais_um_e_o_tipo_filial_e_o_item_comecando_em_1()
    {
        var maxPai = await Escalar("SELECT MAX(IDGLOSEQUENCIAL) AS Value FROM GLOSEQUENCIAL");
        var maxItem = await Escalar("SELECT MAX(IDGLOSEQUENCIALITEM) AS Value FROM GLOSEQUENCIALITEM");

        (await Repositorio().ProximoAsync(Novo, SequencialTipo.Filial, null, Filial)).Should().Be(1);
        (await Repositorio().ProximoAsync(Novo, SequencialTipo.Filial, null, Filial)).Should().Be(2);

        var pai = (await _modulo.Database.SqlQuery<PaiLinha>(
            $"SELECT IDGLOSEQUENCIAL AS Id, IDTIPO AS Tipo, ALTERA AS Altera FROM GLOSEQUENCIAL WHERE NOMEOBJETO = {Novo}").ToListAsync()).Single();
        pai.Should().Be(new PaiLinha(maxPai + 1, 232, 0));
        var item = (await _modulo.Database.SqlQuery<ItemLinha>(
            $"SELECT IDGLOSEQUENCIALITEM AS Id, IDGLOEMPRESA AS Empresa, IDGLOFILIAL AS Filial, NUMERO AS Numero FROM GLOSEQUENCIALITEM WHERE IDGLOSEQUENCIAL = {pai.Id}")
            .ToListAsync()).Single();
        item.Should().Be(new ItemLinha(maxItem + 1, null, Filial, 2));
        // GetSequencialPai: o item do próprio "Sequencial" passa a ser o id do pai criado
        (await Escalar("SELECT NUMERO AS Value FROM GLOSEQUENCIALITEM WHERE IDGLOSEQUENCIAL = (SELECT IDGLOSEQUENCIAL FROM GLOSEQUENCIAL WHERE NOMEOBJETO = 'Sequencial')"))
            .Should().Be(maxPai + 1);
    }

    [Fact]
    public async Task Empresa_e_filial_tem_numeros_separados()
    {
        (await Repositorio().ProximoAsync(Novo, SequencialTipo.Filial, null, Filial)).Should().Be(1);
        (await Repositorio().ProximoAsync(Novo, SequencialTipo.Empresa, Empresa, null)).Should().Be(1);
        (await Repositorio().ProximoAsync(Novo, SequencialTipo.Empresa, Empresa, null)).Should().Be(2);
        (await Repositorio().ProximoAsync(Novo, SequencialTipo.Filial, null, Filial)).Should().Be(2);

        (await Numero(Novo, Empresa, null)).Should().Be(2);
        (await Numero(Novo, null, Filial)).Should().Be(2);
    }

    [Fact]
    public async Task DefinirValor_grava_o_numero_informado()
    {
        (await Repositorio().DefinirValorAsync(Existente, SequencialTipo.Filial, null, Filial, 500)).Should().Be(500);

        (await Numero(Existente, null, Filial)).Should().Be(500);
        (await Repositorio().ProximoAsync(Existente, SequencialTipo.Filial, null, Filial)).Should().Be(501);
    }

    private sealed record PaiLinha(int Id, int? Tipo, short Altera);

    private sealed record ItemLinha(int Id, int? Empresa, int? Filial, int Numero);

    private async Task<int> Escalar(string sql)
        => (await _modulo.Database.SqlQueryRaw<int>(sql).ToListAsync()).Single();

    private async Task<int> Numero(string nome, int? empresa, int? filial)
        => (await _modulo.Database.SqlQuery<int>($"""
            SELECT i.NUMERO AS Value FROM GLOSEQUENCIALITEM i JOIN GLOSEQUENCIAL s ON s.IDGLOSEQUENCIAL = i.IDGLOSEQUENCIAL
            WHERE s.NOMEOBJETO = {nome} AND (i.IDGLOEMPRESA = {empresa} OR ({empresa} IS NULL AND i.IDGLOEMPRESA IS NULL))
              AND (i.IDGLOFILIAL = {filial} OR ({filial} IS NULL AND i.IDGLOFILIAL IS NULL))
            """).ToListAsync()).Single();
}
