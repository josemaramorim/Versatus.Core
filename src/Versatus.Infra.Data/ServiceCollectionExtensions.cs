using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Versatus.Framework.Repositories;
using Versatus.Framework.Sequences;
using Versatus.Infra.Data.Context;
using Versatus.Infra.Data.Repositories;

namespace Versatus.Infra.Data;

/// <summary>
/// Extensões para registro da camada de infraestrutura.
/// </summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddVersatusInfraData(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<VersatusDbContext>(options =>
            options.UseSqlServer(connectionString));

        services.AddScoped<ISequenciaRepository, SequenciaRepository>();
        services.AddScoped<ISequencialManutencao>(sp => (SequenciaRepository)sp.GetRequiredService<ISequenciaRepository>());

        return services;
    }

    /// <summary>
    /// Registra o contexto de escrita de um módulo como participante da transação do sequencial: o número gerado durante
    /// uma transação aberta nele é gravado nela. Todo contexto de escrita que abre transação e gera sequencial deve ser
    /// registrado (na WebAPI, o ponto de composição).
    /// </summary>
    public static IServiceCollection AddParticipanteTransacao<TContext>(this IServiceCollection services) where TContext : DbContext
    {
        services.AddScoped<IParticipanteTransacao, ParticipanteTransacaoEf<TContext>>();
        return services;
    }
}
