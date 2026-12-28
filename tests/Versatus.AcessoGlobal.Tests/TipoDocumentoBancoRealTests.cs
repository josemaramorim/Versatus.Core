using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Moq;
using Versatus.AcessoGlobal.Domain.DTOs;
using Versatus.AcessoGlobal.Domain.Services;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.AcessoGlobal.Infrastructure.Repositories;
using Versatus.Framework.Context;
using Versatus.Framework.Sequences;
using Versatus.Infra.Data.Context;
using Versatus.Infra.Data.Repositories;
using Versatus.SharedKernel.Enums;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// E5-T09b0b no banco de dev (critérios de aceite 2-4 da spec). Toda gravação roda numa transação desfeita no fim;
/// o id do tipo é simulado, o sequencial do tipo ("Documento{Id}") é o real, na mesma transação. O CI pula (Categoria=BancoReal).
/// </summary>
[Trait("Categoria", "BancoReal")]
public class TipoDocumentoBancoRealTests
{
    private static string ConnectionString => Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION")
        ?? throw new InvalidOperationException("Defina a variável de ambiente VERSATUS_SQL_CONNECTION para rodar os testes de banco real.");

    private static AcessoGlobalDbContext Escrita() =>
        new(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlServer(ConnectionString).Options);

    private static AcessoGlobalReadDbContext Leitura() =>
        new(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>().UseSqlServer(ConnectionString).Options);

    private static VersatusDbContext Framework() =>
        new(new DbContextOptionsBuilder<VersatusDbContext>().UseSqlServer(ConnectionString).Options);

    [Fact]
    public async Task Regra19_AsDisponibilidadesDoBanco_BatemComOEnum()
    {
        await using var read = Leitura();
        var banco = await read.TiposEnumerados.AsNoTracking()
            .Where(t => t.IdTipoEnumeradoPai == TipoDocumentoService.IdTipoEnumeradoDisponibilidade)
            .Select(t => t.IdTipoEnumerado).ToListAsync();
        var usados = await read.TiposDocumento.AsNoTracking().Select(t => t.IdDisponibilidade).Distinct().ToListAsync();

        Assert.Equal(Enum.GetValues<DisponibilidadeTipoDocumento>().Select(e => (int)e).OrderBy(i => i), banco.OrderBy(i => i));
        Assert.All(usados, u => Assert.Contains(u, banco));
    }

    [Fact]
    public async Task TodosOsTiposDoBanco_RegravamPeloServico_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        await using var framework = Framework();
        var service = NovoServico(context, read, framework, await IdUsuarioAsync(context), proximoId: 0, idFilial: 0);
        var ids = await read.TiposDocumento.AsNoTracking().Select(t => t.IdTipoDocumento).ToListAsync();
        var series = await SeriesAsync(read);

        await using var transacao = await context.Database.BeginTransactionAsync();
        var falhas = new List<string>();
        foreach (var id in ids)
        {
            var atual = (await service.ObterPorIdAsync(id))!;
            var r = await service.AtualizarAsync(id, new SalvarTipoDocumentoDto(atual.Descricao, atual.SiglaDocumento, atual.Ativo,
                atual.Sequencial, atual.IdDisponibilidade));
            if (!r.IsSuccess)
                falhas.Add($"{id}: {r.Errors[0].Mensagem}");
        }
        var seriesDepois = await SeriesAsync(context);
        await transacao.RollbackAsync();

        Assert.NotEmpty(ids);
        Assert.Empty(falhas);
        Assert.Equal(series, seriesDepois); // IDGLOSERIEDOCUMENTO não é tocada
    }

    [Fact]
    public async Task OP_TD_01_a_04_CicloCompletoDoSequencial_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        await using var framework = Framework();
        var idUsuario = await IdUsuarioAsync(context);
        var idFilial = (await context.Database.SqlQueryRaw<int>("SELECT TOP 1 IDGLOFILIAL AS Value FROM GLOFILIAL ORDER BY 1").ToListAsync())[0];
        var proximo = await context.TiposDocumento.MaxAsync(t => t.IdTipoDocumento) + 1000;
        var nome = TipoDocumentoService.NomeSequencial(proximo);
        var service = NovoServico(context, read, framework, idUsuario, proximo, idFilial);
        var gerador = Gerador(context, framework, idFilial);
        var manutencao = Manutencao(context, framework);

        await using var transacao = await context.Database.BeginTransactionAsync();

        // OP-TD-01: incluir com "Gerar sequencial" cria a linha de GLOSEQUENCIAL, tipo Filial, sem itens
        var criado = await service.CriarAsync(new SalvarTipoDocumentoDto("Teste rollback", "TST", true, true, 468));
        var linha = await Linha(context, nome);
        var iniciadoAntes = criado.Value!.SequencialIniciado;

        // O primeiro número do documento desse tipo (o mesmo nome e tipo que o DocumentoPersistencia usa)
        var numero = await gerador.ProximoAsync(nome, SequencialTipo.Filial);
        var iniciadoDepois = await manutencao.IniciadoAsync(nome);

        // VAL-TD-06: desligar agora é recusado
        var desligar = await service.AtualizarAsync(proximo, new SalvarTipoDocumentoDto("Teste rollback", "TST", true, false, 468));

        // OP-TD-03: excluir remove o tipo, os itens e a linha do sequencial
        context.ChangeTracker.Clear();
        var excluido = await service.ExcluirAsync(proximo);
        var linhaDepois = await Linha(context, nome);
        var itensDepois = (await context.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS Value FROM GLOSEQUENCIALITEM i WHERE NOT EXISTS (SELECT 1 FROM GLOSEQUENCIAL s WHERE s.IDGLOSEQUENCIAL = i.IDGLOSEQUENCIAL)")
            .ToListAsync())[0];
        var tipoExiste = await context.TiposDocumento.AnyAsync(t => t.IdTipoDocumento == proximo);

        await transacao.RollbackAsync();

        Assert.True(criado.IsSuccess);
        Assert.NotNull(linha);
        Assert.Equal(232, linha!.Value.IdTipo);
        Assert.False(iniciadoAntes);
        Assert.Equal(1, numero);
        Assert.True(iniciadoDepois);
        Assert.False(desligar.IsSuccess);
        Assert.Equal(TipoDocumentoService.MsgSequencialIniciado, desligar.Errors[0].Mensagem);
        Assert.True(excluido.IsSuccess);
        Assert.Null(linhaDepois);
        Assert.Equal(0, itensDepois);
        Assert.False(tipoExiste);
        Assert.Null(await Linha(context, nome));
    }

    [Fact]
    public async Task OP_TD_02_DesligarSequencialNaoIniciado_RemoveALinha_ComRollback()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        await using var framework = Framework();
        var proximo = await context.TiposDocumento.MaxAsync(t => t.IdTipoDocumento) + 1000;
        var nome = TipoDocumentoService.NomeSequencial(proximo);
        var service = NovoServico(context, read, framework, await IdUsuarioAsync(context), proximo, 0);

        await using var transacao = await context.Database.BeginTransactionAsync();
        await service.CriarAsync(new SalvarTipoDocumentoDto("Teste rollback", "TST", true, true, 466));
        var criou = await Linha(context, nome) != null;
        context.ChangeTracker.Clear();
        var r = await service.AtualizarAsync(proximo, new SalvarTipoDocumentoDto("Teste rollback", "TST", true, false, 466));
        var removeu = await Linha(context, nome) == null;
        await transacao.RollbackAsync();

        Assert.True(criou);
        Assert.True(r.IsSuccess);
        Assert.True(removeu);
    }

    [Fact]
    public async Task TD_D1_Referencias_ReconheceTipoUsadoPorUmaOperacao()
    {
        await using var read = Leitura();
        var referencias = new TabelaReferencias(read);
        var usado = await read.Database
            .SqlQueryRaw<int>("SELECT TOP 1 IDGLOTIPODOCUMENTO AS Value FROM GLOOPERACAORECEBER WHERE IDGLOTIPODOCUMENTO IS NOT NULL")
            .ToListAsync();

        Assert.NotEmpty(usado);
        Assert.True(await referencias.EmUsoAsync(TipoDocumentoService.Tabela, usado[0]));
        Assert.False(await referencias.EmUsoAsync(TipoDocumentoService.Tabela, -1));
    }

    [Fact]
    public async Task Disponibilidades_PelaOrdemDoBanco()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        await using var framework = Framework();
        var service = NovoServico(context, read, framework, 1, 0, 0);

        var lista = await service.ListarDisponibilidadesAsync();

        Assert.Equal(new[] { 466, 467, 1193, 468 }, lista.Select(d => d.IdDisponibilidade));
    }

    private static async Task<(int IdTipo, bool Existe)?> Linha(AcessoGlobalDbContext context, string nome)
    {
        var l = await context.Database.SqlQueryRaw<int>(
            "SELECT ISNULL(IDTIPO, 0) AS Value FROM GLOSEQUENCIAL WHERE NOMEOBJETO = {0}", nome).ToListAsync();
        return l.Count == 0 ? null : (l[0], true);
    }

    private static async Task<List<string>> SeriesAsync(AcessoGlobalDbContext context) =>
        await context.Database.SqlQueryRaw<string>(
            "SELECT CAST(IDGLOTIPODOCUMENTO AS varchar(12)) + ':' + ISNULL(IDGLOSERIEDOCUMENTO, '-') AS Value FROM GLOTIPODOCUMENTO ORDER BY IDGLOTIPODOCUMENTO")
            .ToListAsync();

    private static async Task<int> IdUsuarioAsync(AcessoGlobalDbContext context) =>
        await context.Usuarios.AsNoTracking().Select(u => u.IdUsuario).OrderBy(i => i).FirstAsync();

    private static SequenciaRepository Manutencao(AcessoGlobalDbContext context, VersatusDbContext framework) =>
        new(framework, [new ParticipanteTransacaoEf<AcessoGlobalDbContext>(context)]);

    private static GeradorSequencialService Gerador(AcessoGlobalDbContext context, VersatusDbContext framework, int idFilial)
    {
        var contexto = new Mock<IContextoExecucao>();
        contexto.Setup(c => c.IdFilial).Returns(idFilial);
        return new GeradorSequencialService(Manutencao(context, framework), contexto.Object);
    }

    private static TipoDocumentoService NovoServico(AcessoGlobalDbContext context, AcessoGlobalReadDbContext read,
        VersatusDbContext framework, int idUsuario, int proximoId, int idFilial)
    {
        var sequencial = new Mock<IGeradorSequencial>();
        sequencial.Setup(s => s.ProximoAsync("TipoDocumento", SequencialTipo.Geral, It.IsAny<CancellationToken>())).ReturnsAsync(proximoId);
        var contexto = new Mock<IContextoExecucao>();
        contexto.Setup(c => c.IdUsuario).Returns(idUsuario);
        contexto.Setup(c => c.IdFilial).Returns(idFilial);
        return new TipoDocumentoService(context, read, sequencial.Object, Manutencao(context, framework), contexto.Object,
            new TabelaReferencias(read));
    }
}
