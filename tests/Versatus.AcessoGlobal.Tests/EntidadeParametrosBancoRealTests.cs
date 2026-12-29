using Microsoft.EntityFrameworkCore;
using Versatus.AcessoGlobal.Domain.Entities;
using Versatus.AcessoGlobal.Infrastructure;
using Versatus.AcessoGlobal.Infrastructure.Repositories;
using Xunit;

namespace Versatus.AcessoGlobal.Tests;

/// <summary>
/// spec_entidade_parametros no banco de dev, só leitura: as consultas do CPF/CNPJ duplicado e do funcionário demitido
/// rodam no SQL Server real, e os enumerados batem com o GLOTIPOENUMERADO (Regra 19). O CI pula (Categoria=BancoReal).
/// </summary>
[Collection(BancoRealColecao.Nome)]
[Trait("Categoria", "BancoReal")]
public class EntidadeParametrosBancoRealTests
{
    private static string ConnectionString => Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION")
        ?? throw new InvalidOperationException("Defina a variável de ambiente VERSATUS_SQL_CONNECTION para rodar os testes de banco real.");

    private static AcessoGlobalDbContext Escrita() =>
        new(new DbContextOptionsBuilder<AcessoGlobalDbContext>().UseSqlServer(ConnectionString).Options);

    private static AcessoGlobalReadDbContext Leitura() =>
        new(new DbContextOptionsBuilder<AcessoGlobalReadDbContext>().UseSqlServer(ConnectionString).Options);

    [Fact]
    public async Task Regra19_TipoEndereco_BateComOBanco()
    {
        await using var read = Leitura();
        var banco = await read.TiposEnumerados.AsNoTracking().Where(t => t.IdTipoEnumeradoPai == 9)
            .Select(t => t.IdTipoEnumerado).OrderBy(i => i).ToListAsync();
        Assert.Equal(Enum.GetValues<EnderecoTipo>().Select(e => (int)e).OrderBy(i => i), banco);
    }

    [Fact]
    public async Task Regra19_FuncionarioDemitido_E506()
    {
        await using var read = Leitura();
        var demitido = await read.TiposEnumerados.AsNoTracking().SingleAsync(t => t.IdTipoEnumerado == 506);
        Assert.Equal(502, demitido.IdTipoEnumeradoPai);
    }

    [Fact]
    public async Task CpfDuplicado_ConsultaRodaENaoTrazAPropriaEntidade()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var repo = new EntidadeRepository(context, read);
        var alguma = await read.Entidades.AsNoTracking().Include(e => e.PessoaFisica)
            .Where(e => e.PessoaFisica != null && e.PessoaFisica.Cpf != null && e.PessoaFisica.Cpf != "")
            .Select(e => new { e.IdEntidade, e.PessoaFisica!.Cpf }).FirstOrDefaultAsync();
        Assert.NotNull(alguma);

        var semFiltro = await repo.ListarCpfCnpjDuplicadoAsync(alguma!.IdEntidade, true, alguma.Cpf, null);
        var comFiltro = await repo.ListarCpfCnpjDuplicadoAsync(alguma.IdEntidade, true, alguma.Cpf,
            new Domain.Repositories.FiltroInscricaoDuplicado(false, null, null));

        Assert.DoesNotContain(semFiltro, d => d.IdEntidade == alguma.IdEntidade);
        Assert.All(comFiltro, d => Assert.Contains(semFiltro, s => s.IdEntidade == d.IdEntidade));
    }

    [Fact]
    public async Task FuncionarioDemitido_ConsultaRoda()
    {
        await using var context = Escrita();
        await using var read = Leitura();
        var repo = new EntidadeRepository(context, read);
        // Sem linha em GLOFUNCIONARIOFILIAL para o par, o legado considera demitido.
        Assert.True(await repo.FuncionarioDemitidoAsync(-1, -1));
    }
}
