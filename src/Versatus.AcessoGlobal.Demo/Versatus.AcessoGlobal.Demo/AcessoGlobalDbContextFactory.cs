using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Versatus.AcessoGlobal.Infrastructure;

namespace Versatus.AcessoGlobal.Demo;

/// <summary>
/// Fábrica de tempo de design para o AcessoGlobalDbContext, localizada no projeto de inicialização (Startup).
/// </summary>
public class AcessoGlobalDbContextFactory : IDesignTimeDbContextFactory<AcessoGlobalDbContext>
{
    public AcessoGlobalDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<AcessoGlobalDbContext>();
        
        var connectionString = Environment.GetEnvironmentVariable("VERSATUS_SQL_CONNECTION")
            ?? throw new InvalidOperationException("Defina a variável de ambiente VERSATUS_SQL_CONNECTION com a string de conexão do banco de desenvolvimento.");
        optionsBuilder.UseSqlServer(connectionString);

        return new AcessoGlobalDbContext(optionsBuilder.Options);
    }
}
