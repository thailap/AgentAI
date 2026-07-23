using Brain.Application.Knowledge;
using Brain.Infrastructure.Knowledge;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Brain.Bootstrap;

/// <summary>Composes the scoped knowledge ports with one durable PostgreSQL adapter.</summary>
public static class KnowledgePersistenceComposition
{
    public static IServiceCollection AddAstraKnowledgePersistence(this IServiceCollection services, string connectionString)
    {
        services.AddPostgresKnowledgePersistence(connectionString);
        // These use the scoped audit/DbContext boundary; singleton registration makes
        // ASP.NET host validation fail before the API can start.
        services.AddScoped<ImportDocument>();
        services.AddScoped<SearchKnowledge>();
        services.AddSingleton<KnowledgePersistenceInitializer>();
        services.AddHostedService(provider => provider.GetRequiredService<KnowledgePersistenceInitializer>());
        return services;
    }
}

public sealed class KnowledgePersistenceInitializer(PostgresDocumentStore store) : IHostedService
{
    public Task InitializeAsync(CancellationToken cancellationToken = default) => store.InitializeAsync(cancellationToken);

    public Task StartAsync(CancellationToken cancellationToken) => InitializeAsync(cancellationToken);

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
