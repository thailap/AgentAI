using Brain.Application.Knowledge;
using Brain.Application.Projects;
using Brain.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace Brain.Infrastructure.Knowledge;

public static class KnowledgePersistenceServiceCollectionExtensions
{
    public static IServiceCollection AddPostgresKnowledgePersistence(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddSingleton(new PostgresDocumentStore(connectionString));
        services.AddSingleton<IDocumentImportStore>(provider => provider.GetRequiredService<PostgresDocumentStore>());
        services.AddSingleton<IKnowledgeSearchStore>(provider => provider.GetRequiredService<PostgresDocumentStore>());
        services.AddSingleton<IKnowledgeDocumentReader>(provider => provider.GetRequiredService<PostgresDocumentStore>());
        services.AddScoped<ListKnowledgeDocuments>();
        services.AddScoped<GetKnowledgeDocument>();
        services.AddScoped<IWorkspaceScopeStore, WorkspaceScopeStore>();
        services.AddScoped<WorkspaceScopeService>();
        services.AddScoped<IDocumentImportScopeGuard, WorkspaceDocumentImportScopeGuard>();
        return services;
    }
}
