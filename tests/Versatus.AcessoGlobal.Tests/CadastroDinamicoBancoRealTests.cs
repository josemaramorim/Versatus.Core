using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Location;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Versatus.Infra.Data.Context;
using Versatus.Infra.Data.Repositories;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// spec_cadastro_dinamico no banco de dev: tamanhos e chaves dos mappings contra o INFORMATION_SCHEMA, sequenciais do
/// legado, UF repetida e exclusão em uso (erro 547) — gravações sempre com rollback. O CI pula (Categoria=BancoReal).
/// </summary>
[Collection(BancoRealColecao.Nome)]
[Trait("Categoria", "BancoReal")]
public class CadastroDinamicoBancoRealTests
{
    private static string ConnectionString => Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION")
        ?? throw new InvalidOperationException("Defina a variável de ambiente VERSATUS_SQL_CONNECTION para rodar os testes de banco real.");

    private static AcessoGlobalDbContext Escrita() =>
        new(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlServer(ConnectionString).Options);

    private static AcessoGlobalReadDbContext Leitura() =>
        new(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>().UseSqlServer(ConnectionString).Options);

    private sealed record Coluna(string Nome, int? Tamanho, string Nulo);

    [Theory]
    [InlineData(typeof(Pais))]
    [InlineData(typeof(Estado))]
    [InlineData(typeof(TipoLogradouro))]
    [InlineData(typeof(Cidade))]   // spec_cadastro_cidade_bairro §3.1
    [InlineData(typeof(Bairro))]
    [InlineData(typeof(TipoContato))] // spec_cadastro_tipo_contato §4
    [InlineData(typeof(Cnae))]        // spec_cadastro_cnae §4
    [InlineData(typeof(TipoEspecificoEntidade))] // spec_cadastro_tipo_especifico §4
    [InlineData(typeof(NaturezaJuridica))] // spec_cadastro_natureza_grau §4
    [InlineData(typeof(GrauInstrucao))]
    public async Task Mapping_TamanhoENulidade_BatemComOBanco(Type tipo)
    {
        await using var context = Escrita();
        var entidade = context.Model.FindEntityType(tipo)!;
        var tabela = entidade.GetTableName()!;
        var colunas = await context.Database.SqlQueryRaw<Coluna>(
            "SELECT COLUMN_NAME AS Nome, CHARACTER_MAXIMUM_LENGTH AS Tamanho, IS_NULLABLE AS Nulo FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = {0}",
            tabela.ToUpper()).ToListAsync();
        var banco = colunas.ToDictionary(c => c.Nome.ToUpper());

        var erros = new List<string>();
        foreach (var p in entidade.GetProperties())
        {
            var nome = p.GetColumnName().ToUpper();
            if (!banco.TryGetValue(nome, out var c)) { erros.Add($"{nome}: não existe"); continue; }
            if (p.GetMaxLength() is { } t && t != c.Tamanho) erros.Add($"{nome}: {t} x {c.Tamanho}");
            if (p.ClrType == typeof(string) && p.IsNullable != (c.Nulo == "YES")) erros.Add($"{nome}: nulidade");
        }
        Assert.Empty(erros);
        Assert.Equal(entidade.FindPrimaryKey()!.Properties.Single().GetColumnName().ToUpper(),
            tipo == typeof(Estado) ? "UF" : tipo == typeof(Pais) ? "IDGLOPAIS" : tipo == typeof(Cidade) ? "IDGLOCIDADE"
            : tipo == typeof(Bairro) ? "IDGLOBAIRRO" : tipo == typeof(TipoContato) ? "IDGLOTIPOCONTATO"
            : tipo == typeof(Cnae) ? "IDGLOCNAE" : tipo == typeof(TipoEspecificoEntidade) ? "IDGLOTIPOESPECIFICOENTIDADE"
            : tipo == typeof(NaturezaJuridica) ? "IDGLONATUREZAJURIDICA" : tipo == typeof(GrauInstrucao) ? "IDRHGRAUINSTRUCAO"
            : "IDGLOTIPOLOGRADOURO");
    }

    [Theory]
    [InlineData("Pais", "SELECT MAX(IDGLOPAIS) AS Value FROM GLOPAIS")]
    [InlineData("SequencialEstado", "SELECT MAX(IDSEQUENCIALESTADO) AS Value FROM GLOESTADO")]
    [InlineData("TipoLogradouro", "SELECT MAX(IDGLOTIPOLOGRADOURO) AS Value FROM GLOTIPOLOGRADOURO")]
    [InlineData("Cidade", "SELECT MAX(IDGLOCIDADE) AS Value FROM GLOCIDADE")]
    [InlineData("Bairro", "SELECT MAX(IDGLOBAIRRO) AS Value FROM GLOBAIRRO")]
    [InlineData("TipoContato", "SELECT ISNULL(MAX(IDGLOTIPOCONTATO), 0) AS Value FROM GLOTIPOCONTATO")]
    [InlineData("Cnae", "SELECT MAX(IDGLOCNAE) AS Value FROM GLOCNAE")]
    [InlineData("NaturezaJuridica", "SELECT MAX(IDGLONATUREZAJURIDICA) AS Value FROM GLONATUREZAJURIDICA")]
    public async Task Sequencial_DoLegado_AcompanhaOMaiorId(string nome, string sqlMaximo)
    {
        await using var read = Leitura();
        var numero = await read.Database.SqlQueryRaw<int>(
            "SELECT i.NUMERO AS Value FROM GLOSEQUENCIAL s JOIN GLOSEQUENCIALITEM i ON i.IDGLOSEQUENCIAL = s.IDGLOSEQUENCIAL WHERE s.NOMEOBJETO = {0}",
            nome).SingleAsync();
        var maximo = await read.Database.SqlQueryRaw<int>(sqlMaximo).SingleAsync();
        Assert.True(numero >= maximo, $"{nome}: {numero} < {maximo}");
    }

    [Fact]
    public async Task Estado_UfRepetida_VAL_ES_05_NoBancoReal()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var r = await NovoEstado(context, read).CriarAsync(new SalvarEstadoDto("sp", "Teste", "35", false, false, true));
        Assert.Equal("A UF (SP) informada já está cadastrada. Verifique.", r.Errors[0].Mensagem);
    }

    [Fact]
    public async Task Estado_ExclusaoEmUso_Erro547_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        await using var transacao = await context.Database.BeginTransactionAsync();
        var r = await NovoEstado(context, read).ExcluirAsync("SP");
        await transacao.RollbackAsync();

        Assert.False(r.IsSuccess);
        Assert.Equal(CadastroRegras.MsgEmUso, r.Errors[0].Mensagem);
        Assert.True(await read.Estados.AnyAsync(e => e.Uf == "SP"));
    }

    [Fact]
    public async Task TipoLogradouro_InclusaoEExclusao_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var proximo = await read.TiposLogradouro.MaxAsync(t => t.IdTipoLogradouro) + 1000;
        var sequencial = new Mock<IGeradorSequencial>();
        sequencial.Setup(s => s.ProximoAsync("TipoLogradouro", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(proximo);
        var service = new TipoLogradouroService(context, read, sequencial.Object, Contexto(await IdUsuarioAsync(read)),
            new ViolacaoChaveEstrangeiraSqlServer());

        await using var transacao = await context.Database.BeginTransactionAsync();
        var criado = await service.CriarAsync(new SalvarTipoLogradouroDto("Teste rollback", "TR", true));
        var excluido = await service.ExcluirAsync(proximo);
        await transacao.RollbackAsync();

        Assert.True(criado.IsSuccess);
        Assert.True(excluido.IsSuccess);
        Assert.False(await read.TiposLogradouro.AnyAsync(t => t.IdTipoLogradouro == proximo));
    }

    [Fact]
    public async Task TipoContato_InclusaoAlteracaoExclusao_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var proximo = (await read.TiposContato.MaxAsync(t => (int?)t.IdTipoContato) ?? 0) + 1000;
        var service = NovoTipoContato(context, read, proximo, await IdUsuarioAsync(read));

        await using var transacao = await context.Database.BeginTransactionAsync();
        var criado = await service.CriarAsync(new SalvarTipoContatoDto("Teste rollback", true));
        context.ChangeTracker.Clear();
        var alterado = await service.AtualizarAsync(proximo, new SalvarTipoContatoDto("Teste rollback 2", false));
        context.ChangeTracker.Clear();
        var excluido = await service.ExcluirAsync(proximo);
        await transacao.RollbackAsync();

        Assert.True(criado.IsSuccess);
        Assert.True(alterado.IsSuccess);
        Assert.True(excluido.IsSuccess);
        Assert.False(await read.TiposContato.AnyAsync(t => t.IdTipoContato == proximo));
    }

    [Fact]
    public async Task TipoContato_ExclusaoEmUso_Erro547_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var proximo = (await read.TiposContato.MaxAsync(t => (int?)t.IdTipoContato) ?? 0) + 1000;
        var idEntidade = await read.Database.SqlQueryRaw<int>("SELECT MIN(IDGLOENTIDADE) AS Value FROM GLOENTIDADE").SingleAsync();
        var service = NovoTipoContato(context, read, proximo, await IdUsuarioAsync(read));

        await using var transacao = await context.Database.BeginTransactionAsync();
        Assert.True((await service.CriarAsync(new SalvarTipoContatoDto("Teste em uso", true))).IsSuccess);
        context.ChangeTracker.Clear();
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO GLOENTIDADECONTATO (IDGLOENTIDADECONTATO, IDGLOENTIDADE, IDGLOTIPOCONTATO, NOME) " +
            "VALUES ((SELECT ISNULL(MAX(IDGLOENTIDADECONTATO), 0) + 1000 FROM GLOENTIDADECONTATO), {0}, {1}, 'Teste rollback')",
            idEntidade, proximo);
        var r = await service.ExcluirAsync(proximo);
        await transacao.RollbackAsync();

        Assert.False(r.IsSuccess);
        Assert.Equal(CadastroRegras.MsgEmUso, r.Errors[0].Mensagem);
        Assert.False(await read.TiposContato.AnyAsync(t => t.IdTipoContato == proximo));
    }

    [Fact]
    public async Task TodosOsCnaesDoBanco_RegravamPeloServico_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var service = NovoCnae(context, read, 0, await IdUsuarioAsync(read));
        var cnaes = await read.Cnaes.AsNoTracking().ToListAsync();

        await using var transacao = await context.Database.BeginTransactionAsync();
        var falhas = new List<string>();
        foreach (var c in cnaes)
        {
            var r = await service.AtualizarAsync(c.IdCnae, new SalvarCnaeDto(c.Descricao, c.Classificacao, c.Ativo));
            if (!r.IsSuccess) falhas.Add($"{c.IdCnae}: {r.Errors[0].Mensagem}");
        }
        var anterior = await context.Cnaes.AsNoTracking().Where(c => c.ClassificacaoAnterior != null).CountAsync();
        await transacao.RollbackAsync();

        Assert.True(cnaes.Count > 1000);
        Assert.Empty(falhas);
        Assert.Equal(cnaes.Count(c => c.ClassificacaoAnterior != null), anterior); // OP-CN-03
    }

    [Fact]
    public async Task Cnae_InclusaoEExclusaoEmUso_Erro547_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var proximo = await read.Cnaes.MaxAsync(c => c.IdCnae) + 1000;
        var idJuridica = await read.Database.SqlQueryRaw<int>("SELECT MIN(IDGLOENTIDADE) AS Value FROM GLOENTIDADEJURIDICA").SingleAsync();
        var service = NovoCnae(context, read, proximo, await IdUsuarioAsync(read));

        await using var transacao = await context.Database.BeginTransactionAsync();
        Assert.True((await service.CriarAsync(new SalvarCnaeDto("Teste rollback", "9999999", true))).IsSuccess);
        context.ChangeTracker.Clear();
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO GLOENTIDADEJURIDICACNAE (IDGLOENTIDADEJURIDICACNAE, IDGLOENTIDADE, IDGLOCNAE, CNAEPRINCIPAL) " +
            "VALUES ((SELECT ISNULL(MAX(IDGLOENTIDADEJURIDICACNAE), 0) + 1000 FROM GLOENTIDADEJURIDICACNAE), {0}, {1}, 0)",
            idJuridica, proximo);
        var r = await service.ExcluirAsync(proximo);
        await transacao.RollbackAsync();

        Assert.False(r.IsSuccess);
        Assert.Equal(CadastroRegras.MsgEmUso, r.Errors[0].Mensagem);
        Assert.False(await read.Cnaes.AnyAsync(c => c.IdCnae == proximo));
    }

    private static CnaeService NovoCnae(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read, int id, int idUsuario)
    {
        var sequencial = new Mock<IGeradorSequencial>();
        sequencial.Setup(s => s.ProximoAsync("Cnae", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(id);
        return new CnaeService(context, read, sequencial.Object, Contexto(idUsuario), new ViolacaoChaveEstrangeiraSqlServer());
    }

    private static TipoContatoService NovoTipoContato(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read, int id, int idUsuario)
    {
        var sequencial = new Mock<IGeradorSequencial>();
        sequencial.Setup(s => s.ProximoAsync("TipoContato", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(id);
        return new TipoContatoService(context, read, sequencial.Object, Contexto(idUsuario), new ViolacaoChaveEstrangeiraSqlServer());
    }

    [Fact]
    public async Task TodosOsEstadosDoBanco_RegravamPeloServico_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var service = NovoEstado(context, read, await IdUsuarioAsync(read));
        var estados = await read.Estados.AsNoTracking().ToListAsync();

        await using var transacao = await context.Database.BeginTransactionAsync();
        var falhas = new List<string>();
        foreach (var e in estados)
        {
            var r = await service.AtualizarAsync(e.Uf, new SalvarEstadoDto(e.Uf, e.Descricao, e.CodigoIBGE,
                e.ExigeIdentificacaoTecnico, e.ExigeRegistroSistema, e.Ativo));
            if (!r.IsSuccess) falhas.Add($"{e.Uf}: {r.Errors[0].Mensagem}");
        }
        await transacao.RollbackAsync();
        Assert.Empty(falhas);
    }

    private static EstadoService NovoEstado(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read, int idUsuario = 1) =>
        new(context, read, new Mock<IGeradorSequencial>().Object, Contexto(idUsuario), new ViolacaoChaveEstrangeiraSqlServer());

    private static IContextoExecucao Contexto(int idUsuario)
    {
        var c = new Mock<IContextoExecucao>();
        c.Setup(x => x.IdUsuario).Returns(idUsuario);
        return c.Object;
    }

    [Fact]
    public async Task TipoEspecifico_SequencialNaPrimeiraInclusao_CrudEExclusaoEmUso_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        await using var framework = new VersatusDbContext(new DbContextOptionsBuilder<VersatusDbContext>().UseSqlServer(ConnectionString).Options);
        var gerador = new GeradorSequencialService(
            new SequenciaRepository(framework, [new ParticipanteTransacaoEf<AcessoGlobalDbContext>(context)]), Contexto(0));
        var service = new TipoEspecificoEntidadeService(context, read, gerador, Contexto(await IdUsuarioAsync(read)),
            new ViolacaoChaveEstrangeiraSqlServer());
        var maximo = await read.Database.SqlQueryRaw<int>(
            "SELECT ISNULL(MAX(IDGLOTIPOESPECIFICOENTIDADE), 0) AS Value FROM GLOTIPOESPECIFICOENTIDADE").SingleAsync();
        var idEntidade = await read.Database.SqlQueryRaw<int>("SELECT MIN(IDGLOENTIDADE) AS Value FROM GLOENTIDADE").SingleAsync();

        await using var transacao = await context.Database.BeginTransactionAsync();
        var criado = await service.CriarAsync(new SalvarTipoEspecificoEntidadeDto("Teste rollback", true, 3, true));
        var id = criado.Value!.IdTipoEspecificoEntidade;
        var alterado = await service.AtualizarAsync(id, new SalvarTipoEspecificoEntidadeDto("Teste rollback 2", true, 2, true));
        context.ChangeTracker.Clear();
        var gravado = await context.TiposEspecificoEntidade.AsNoTracking().SingleAsync(t => t.IdTipoEspecificoEntidade == id);
        var outro = await service.CriarAsync(new SalvarTipoEspecificoEntidadeDto("Teste rollback 3", true, 2, false));
        var numero = await context.Database.SqlQueryRaw<int>(
            "SELECT i.NUMERO AS Value FROM GLOSEQUENCIAL s JOIN GLOSEQUENCIALITEM i ON i.IDGLOSEQUENCIAL = s.IDGLOSEQUENCIAL WHERE s.NOMEOBJETO = 'TipoEspecificoEntidade'")
            .ToListAsync();
        var excluido = await service.ExcluirAsync(outro.Value!.IdTipoEspecificoEntidade);
        var outroExiste = await context.TiposEspecificoEntidade.AnyAsync(t => t.IdTipoEspecificoEntidade == outro.Value.IdTipoEspecificoEntidade);
        // Por último: o erro 547 desfaz a transação do teste.
        await context.Database.ExecuteSqlRawAsync(
            "UPDATE GLOENTIDADE SET IDGLOTIPOESPECIFICOENTIDADE = {0} WHERE IDGLOENTIDADE = {1}", id, idEntidade);
        var emUso = await service.ExcluirAsync(id);
        await transacao.RollbackAsync();

        Assert.True(criado.IsSuccess);
        Assert.False(criado.Value.AutoMarcarEntidadeFisicaJuridica); // OP-TE-03: Jurídica
        Assert.True(id > maximo);
        Assert.True(alterado.IsSuccess);
        Assert.Equal("Teste rollback 2", gravado.Descricao);
        Assert.True(gravado.AutoMarcarEntidadeFisicaJuridica);
        Assert.Equal(id + 1, outro.Value.IdTipoEspecificoEntidade);
        Assert.Equal(id + 1, Assert.Single(numero)); // a linha do sequencial existe e acompanha o id
        Assert.True(excluido.IsSuccess);
        Assert.False(outroExiste);
        Assert.False(emUso.IsSuccess);
        Assert.Equal(CadastroRegras.MsgEmUso, emUso.Errors[0].Mensagem);
        Assert.False(await read.TiposEspecificoEntidade.AnyAsync(t => t.IdTipoEspecificoEntidade == id));
        Assert.Equal(0, await read.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS Value FROM GLOENTIDADE WHERE IDGLOTIPOESPECIFICOENTIDADE IS NOT NULL").SingleAsync());
    }

    [Fact]
    public async Task TodasAsNaturezasDoBanco_RegravamPeloServico_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var sequencial = new Mock<IGeradorSequencial>();
        var service = new NaturezaJuridicaService(context, read, sequencial.Object, Contexto(await IdUsuarioAsync(read)), new ViolacaoChaveEstrangeiraSqlServer());
        var naturezas = await read.NaturezasJuridicas.AsNoTracking().ToListAsync();

        await using var transacao = await context.Database.BeginTransactionAsync();
        var falhas = new List<string>();
        foreach (var n in naturezas)
        {
            var r = await service.AtualizarAsync(n.IdNaturezaJuridica,
                new SalvarNaturezaJuridicaDto(n.Descricao, n.Classificacao, n.Ativo, n.TipoNaturezaJuridica, n.IdTipoEnteGovernamental));
            if (!r.IsSuccess) falhas.Add($"{n.IdNaturezaJuridica}: {r.Errors[0].Mensagem}");
        }
        var entes = await context.NaturezasJuridicas.AsNoTracking().CountAsync(n => n.IdTipoEnteGovernamental != null);
        await transacao.RollbackAsync();

        Assert.True(naturezas.Count > 100);
        Assert.Empty(falhas); // NJ-D1 confere com todos os registros do banco
        Assert.Equal(naturezas.Count(n => n.IdTipoEnteGovernamental != null), entes);
    }

    [Fact]
    public async Task Natureza_InclusaoEExclusaoEmUso_Erro547_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var proximo = await read.NaturezasJuridicas.MaxAsync(n => n.IdNaturezaJuridica) + 1000;
        var sequencial = new Mock<IGeradorSequencial>();
        sequencial.Setup(s => s.ProximoAsync("NaturezaJuridica", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(proximo);
        var service = new NaturezaJuridicaService(context, read, sequencial.Object, Contexto(await IdUsuarioAsync(read)), new ViolacaoChaveEstrangeiraSqlServer());
        var idEntidade = await read.Database.SqlQueryRaw<int>("SELECT MIN(IDGLOENTIDADE) AS Value FROM GLOENTIDADE").SingleAsync();

        await using var transacao = await context.Database.BeginTransactionAsync();
        var criado = await service.CriarAsync(new SalvarNaturezaJuridicaDto("Teste rollback", "999-9", true, 2046, 2045));
        context.ChangeTracker.Clear();
        await context.Database.ExecuteSqlRawAsync(
            "UPDATE GLOENTIDADE SET IDGLONATUREZAJURIDICA = {0} WHERE IDGLOENTIDADE = {1}", proximo, idEntidade);
        var r = await service.ExcluirAsync(proximo); // por último: o erro 547 desfaz a transação do teste
        await transacao.RollbackAsync();

        Assert.True(criado.IsSuccess);
        Assert.False(r.IsSuccess);
        Assert.Equal(CadastroRegras.MsgEmUso, r.Errors[0].Mensagem);
        Assert.False(await read.NaturezasJuridicas.AnyAsync(n => n.IdNaturezaJuridica == proximo));
    }

    [Fact]
    public async Task Grau_SequencialNaPrimeiraInclusao_CrudEExclusaoEmUso_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        await using var framework = new VersatusDbContext(new DbContextOptionsBuilder<VersatusDbContext>().UseSqlServer(ConnectionString).Options);
        var gerador = new GeradorSequencialService(
            new SequenciaRepository(framework, [new ParticipanteTransacaoEf<AcessoGlobalDbContext>(context)]), Contexto(0));
        var service = new GrauInstrucaoService(context, read, gerador, Contexto(await IdUsuarioAsync(read)), new ViolacaoChaveEstrangeiraSqlServer());
        var idFisica = await read.Database.SqlQueryRaw<int>("SELECT MIN(IDGLOENTIDADE) AS Value FROM GLOENTIDADEFISICA").SingleAsync();

        await using var transacao = await context.Database.BeginTransactionAsync();
        var criado = await service.CriarAsync(new SalvarGrauInstrucaoDto("Teste rollback", 1, true));
        var id = criado.Value!.IdGrauInstrucao;
        var alterado = await service.AtualizarAsync(id, new SalvarGrauInstrucaoDto("Teste rollback 2", 2, false));
        var outro = await service.CriarAsync(new SalvarGrauInstrucaoDto("Teste rollback 3", 3, true));
        var numero = await context.Database.SqlQueryRaw<int>(
            "SELECT i.NUMERO AS Value FROM GLOSEQUENCIAL s JOIN GLOSEQUENCIALITEM i ON i.IDGLOSEQUENCIAL = s.IDGLOSEQUENCIAL WHERE s.NOMEOBJETO = 'GrauInstrucao'")
            .ToListAsync();
        var excluido = await service.ExcluirAsync(outro.Value!.IdGrauInstrucao);
        context.ChangeTracker.Clear();
        var gravado = await context.GrausInstrucao.AsNoTracking().SingleAsync(g => g.IdGrauInstrucao == id);
        await context.Database.ExecuteSqlRawAsync(
            "UPDATE GLOENTIDADEFISICA SET IDRHGRAUINSTRUCAO = {0} WHERE IDGLOENTIDADE = {1}", id, idFisica);
        var emUso = await service.ExcluirAsync(id); // por último: o erro 547 desfaz a transação do teste
        await transacao.RollbackAsync();

        Assert.True(criado.IsSuccess);
        Assert.True(alterado.IsSuccess);
        Assert.Equal(2, gravado.CodigoGrauInstrucao);
        Assert.False(gravado.Ativo);
        Assert.Equal(id + 1, outro.Value.IdGrauInstrucao);
        Assert.Equal(id + 1, Assert.Single(numero));
        Assert.True(excluido.IsSuccess);
        Assert.False(emUso.IsSuccess);
        Assert.Equal(CadastroRegras.MsgEmUso, emUso.Errors[0].Mensagem);
        Assert.False(await read.GrausInstrucao.AnyAsync(g => g.IdGrauInstrucao == id));
    }

    private static async Task<int> IdUsuarioAsync(AcessoGlobalReadDbContext read) =>
        await read.Usuarios.AsNoTracking().Select(u => u.IdUsuario).OrderBy(i => i).FirstAsync();
}
