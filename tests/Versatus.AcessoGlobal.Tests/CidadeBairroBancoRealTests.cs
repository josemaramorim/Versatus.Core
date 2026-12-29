using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Moq;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// spec_cadastro_cidade_bairro no banco de dev: descrição repetida com a comparação do banco (Latin1_General_CI_AI),
/// exclusão em uso (erro 547), inclusão com rollback e o país da filial logada. Os tamanhos, as chaves e os sequenciais
/// ficam em CadastroDinamicoBancoRealTests. O CI pula (Categoria=BancoReal).
/// </summary>
[Collection(BancoRealColecao.Nome)]
[Trait("Categoria", "BancoReal")]
public class CidadeBairroBancoRealTests
{
    private static string ConnectionString => Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION")
        ?? throw new InvalidOperationException("Defina a variável de ambiente VERSATUS_SQL_CONNECTION para rodar os testes de banco real.");

    private static AcessoGlobalDbContext Escrita() =>
        new(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlServer(ConnectionString).Options);

    private static AcessoGlobalReadDbContext Leitura() =>
        new(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>().UseSqlServer(ConnectionString).Options);

    [Fact]
    public async Task Cidade_Repetida_SemDiferenciarMaiusculasNemAcentos_VAL_CI_06()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var sp = await read.Cidades.AsNoTracking().Where(c => c.Uf == "SP" && c.Descricao == "São Paulo").Select(c => c.IdCidade).FirstAsync();

        var r = await Cidade(context, read, 1).CriarAsync(new SalvarCidadeDto("SAO PAULO", "SP", 1, null, null, true));

        Assert.False(r.IsSuccess);
        Assert.StartsWith("Para a cidade 'SAO PAULO' informada já EXISTE um cadastro com ID: ", r.Errors[0].Mensagem);
        Assert.True(await read.Cidades.AnyAsync(c => c.IdCidade == sp));
    }

    [Fact]
    public async Task Bairro_Repetido_SemDiferenciarMaiusculas_VAL_BA_04()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var b = await read.Bairros.AsNoTracking().Include(x => x.Cidade).OrderBy(x => x.IdBairro).FirstAsync();

        var r = await Bairro(context, read, 1).CriarAsync(new SalvarBairroDto(b.Descricao.ToUpperInvariant(), b.IdCidade, true));

        Assert.Equal($"O bairro/cidade ({b.Descricao.ToUpperInvariant()}/{b.Cidade!.Descricao}) informado já foi cadastrado. Verifique.",
            r.Errors[0].Mensagem);
    }

    [Fact]
    public async Task Cidade_ExclusaoEmUso_Erro547_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var usada = await read.EntidadeEnderecos.AsNoTracking().Select(e => e.IdCidade).FirstAsync();

        await using var transacao = await context.Database.BeginTransactionAsync();
        var r = await Cidade(context, read, 1).ExcluirAsync(usada);   // usuário master: passa a trava do sistema
        await transacao.RollbackAsync();

        Assert.Equal(CadastroRegras.MsgEmUso, r.Errors[0].Mensagem);
        Assert.True(await read.Cidades.AnyAsync(c => c.IdCidade == usada));
    }

    [Fact]
    // A exclusão em uso fica em Cidade_ExclusaoEmUso: o erro 547 dentro desta transação externa a desfaria inteira.
    public async Task CidadeEBairro_InclusaoAlteracaoExclusao_ComRollback()
    {
        await using var context = Escrita();
        await using var transacao = await context.Database.BeginTransactionAsync();
        // A leitura usa a mesma conexão e transação: noutra conexão a cidade nova não apareceria (e a leitura esperaria o lock).
        await using var read = new AcessoGlobalReadDbContext(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>()
            .UseSqlServer(context.Database.GetDbConnection()).Options);
        await read.Database.UseTransactionAsync(transacao.GetDbTransaction());
        var idCidade = await read.Cidades.MaxAsync(c => c.IdCidade) + 1000;
        var idBairro = await read.Bairros.MaxAsync(b => b.IdBairro) + 1000;
        var idUsuario = await read.Usuarios.AsNoTracking().Select(u => u.IdUsuario).OrderBy(i => i).FirstAsync();
        var sequencial = new Mock<IGeradorSequencial>();
        sequencial.Setup(s => s.ProximoAsync("Cidade", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(idCidade);
        sequencial.Setup(s => s.ProximoAsync("Bairro", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(idBairro);
        var cidades = new CidadeService(context, read, sequencial.Object, Contexto(idUsuario), new ViolacaoChaveEstrangeiraSqlServer());
        var bairros = new BairroService(context, read, sequencial.Object, Contexto(idUsuario), new ViolacaoChaveEstrangeiraSqlServer());

        var falhas = new List<string>();
        void Conferir(bool ok, IReadOnlyList<Versatus.Framework.Validation.ValidationError> erros, string passo)
        {
            if (!ok) falhas.Add($"{passo}: {erros[0].Mensagem}");
            context.ChangeTracker.Clear(); // cada passo é uma requisição da API, com o seu próprio contexto
        }
        var c = await cidades.CriarAsync(new SalvarCidadeDto("Teste rollback", "SP", 1, "11000000", "3500000", true));
        Conferir(c.IsSuccess, c.Errors, "cidade");
        var b = await bairros.CriarAsync(new SalvarBairroDto("Bairro rollback", idCidade, true));
        Conferir(b.IsSuccess, b.Errors, "bairro");
        var ba = await bairros.AtualizarAsync(idBairro, new SalvarBairroDto("Bairro rollback 2", idCidade, false));
        Conferir(ba.IsSuccess, ba.Errors, "alterar bairro");
        var be = await bairros.ExcluirAsync(idBairro);
        Conferir(be.IsSuccess, be.Errors, "excluir bairro");
        var ce = await cidades.ExcluirAsync(idCidade);
        Conferir(ce.IsSuccess, ce.Errors, "excluir cidade");
        await transacao.RollbackAsync();

        Assert.Empty(falhas);
        await using var depois = Leitura();
        Assert.False(await depois.Cidades.AnyAsync(x => x.IdCidade == idCidade));
    }

    [Fact]
    public async Task InfoPais_FilialNoBrasil_PaisEstrangeiroPreencheExterior_OP_CI_03()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var service = Cidade(context, read, 1);
        var estrangeiro = await read.Paises.AsNoTracking().Where(p => p.IdPais != 1).Select(p => p.IdPais).FirstAsync();
        var temEx = await read.Estados.AnyAsync(e => e.Uf == "EX");

        Assert.Equal(new InfoPaisCidadeDto(null, null, null), await service.InfoPaisAsync(1));   // dev: filial 1 no Brasil
        Assert.Equal(new InfoPaisCidadeDto("00000000", "9999999", temEx ? "EX" : null), await service.InfoPaisAsync(estrangeiro));
    }

    // ── RV-38a2: cadastro rápido (spec_cadastro_bairro_cidade) ─────────────────

    [Fact]
    public async Task CadastroRapido_CidadeComBairro_GravaJunto_ComRollback_CR_D1()
    {
        await using var context = Escrita();
        await using var transacao = await context.Database.BeginTransactionAsync();
        await using var read = new AcessoGlobalReadDbContext(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>()
            .UseSqlServer(context.Database.GetDbConnection()).Options);
        await read.Database.UseTransactionAsync(transacao.GetDbTransaction());
        var idCidade = await read.Cidades.MaxAsync(c => c.IdCidade) + 1000;
        var idBairro = await read.Bairros.MaxAsync(b => b.IdBairro) + 1000;
        var idUsuario = await read.Usuarios.AsNoTracking().Select(u => u.IdUsuario).OrderBy(i => i).FirstAsync();
        var sequencial = new Mock<IGeradorSequencial>();
        sequencial.Setup(s => s.ProximoAsync("Cidade", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(idCidade);
        sequencial.Setup(s => s.ProximoAsync("Bairro", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(idBairro);

        var r = await Rapido(context, read, sequencial.Object, idUsuario)
            .CriarCidadeComBairroAsync(new SalvarCidadeComBairroDto("Teste rapido rollback", "SP", 1, "11000000", "3500000", " Centro "));
        var gravouCidade = await read.Cidades.AnyAsync(c => c.IdCidade == idCidade);
        var bairro = await read.Bairros.AsNoTracking().FirstOrDefaultAsync(b => b.IdBairro == idBairro);
        await transacao.RollbackAsync();

        Assert.True(r.IsSuccess, r.IsSuccess ? null : r.Errors[0].Mensagem);
        Assert.True(gravouCidade);
        Assert.Equal("Centro", bairro?.Descricao);
        Assert.Equal(idCidade, bairro?.IdCidade);
        await using var depois = Leitura();
        Assert.False(await depois.Cidades.AnyAsync(x => x.IdCidade == idCidade));
    }

    [Fact]
    public async Task CadastroRapido_CidadeRepetida_VAL_CI_06_NadaGravado()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var sequencial = new Mock<IGeradorSequencial>();

        var r = await Rapido(context, read, sequencial.Object, 1)
            .CriarCidadeComBairroAsync(new SalvarCidadeComBairroDto("SAO PAULO", "SP", 1, null, null, "Centro"));

        Assert.StartsWith("Para a cidade 'SAO PAULO' informada já EXISTE um cadastro com ID: ", r.Errors[0].Mensagem);
        sequencial.Verify(s => s.ProximoAsync(It.IsAny<string>(), It.IsAny<SequencialTipo>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CadastroRapido_ModoCidade_SemCidade_UsaAFilialLogada_OP_CR_03()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var esperado = await (from ee in read.EntidadeEnderecos.AsNoTracking()
                              join c in read.Cidades.AsNoTracking() on ee.IdCidade equals c.IdCidade
                              where ee.IdEntidade == 1 && ee.TipoEndereco == Versatus.AcessoGlobal.Domain.Entities.EnderecoTipo.ComercialResidencial
                              orderby ee.IdEntidadeEndereco
                              select new { c.Uf, c.IdPais }).FirstAsync();

        var r = await Rapido(context, read, new Mock<IGeradorSequencial>().Object, 1).PadroesAsync(true, null);

        Assert.Equal(esperado.Uf, r.Value!.Uf);
        Assert.Equal(esperado.IdPais, r.Value.IdPais);
        Assert.Null(r.Value.Cidade);
    }

    private static CadastroCidadeBairroService Rapido(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read,
        IGeradorSequencial sequencial, int idUsuario) =>
        new(context, read, sequencial, Contexto(idUsuario),
            new CidadeService(context, read, sequencial, Contexto(idUsuario), new ViolacaoChaveEstrangeiraSqlServer()),
            new BairroService(context, read, sequencial, Contexto(idUsuario), new ViolacaoChaveEstrangeiraSqlServer()));

    private static CidadeService Cidade(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read, int idUsuario) =>
        new(context, read, new Mock<IGeradorSequencial>().Object, Contexto(idUsuario), new ViolacaoChaveEstrangeiraSqlServer());

    private static BairroService Bairro(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read, int idUsuario) =>
        new(context, read, new Mock<IGeradorSequencial>().Object, Contexto(idUsuario), new ViolacaoChaveEstrangeiraSqlServer());

    private static IContextoExecucao Contexto(int idUsuario)
    {
        var c = new Mock<IContextoExecucao>();
        c.Setup(x => x.IdUsuario).Returns(idUsuario);
        c.Setup(x => x.IdFilial).Returns(1);
        return c.Object;
    }
}
