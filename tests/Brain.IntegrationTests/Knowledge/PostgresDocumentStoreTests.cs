using Brain.Application.Knowledge;
using Brain.Bootstrap;
using Brain.Infrastructure.Knowledge;
using Brain.Infrastructure.Persistence;
using Brain.SharedKernel.Ids;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Brain.IntegrationTests.Knowledge;

public sealed class PostgresDocumentStoreTests
{
    [Fact]
    public void Registration_composes_one_store_for_both_knowledge_abstractions()
    {
        var services = new ServiceCollection();
        services.AddPostgresKnowledgePersistence(ConnectionString);
        using var provider = services.BuildServiceProvider();

        var importStore = provider.GetRequiredService<IDocumentImportStore>();
        var searchStore = provider.GetRequiredService<IKnowledgeSearchStore>();

        Assert.Same(importStore, searchStore);
    }

    [Fact]
    public async Task Bootstrap_composes_knowledge_use_cases_and_initializes_the_same_postgres_store()
    {
        await ResetKnowledgeSchemaAsync();
        var services = new ServiceCollection();
        services.AddDbContext<BrainDbContext>(options => options.UseNpgsql(ConnectionString));
        services.AddAstraKnowledgePersistence(ConnectionString);
        await using var provider = services.BuildServiceProvider();

        Assert.Same(provider.GetRequiredService<IDocumentImportStore>(), provider.GetRequiredService<IKnowledgeSearchStore>());
        Assert.NotNull(provider.GetRequiredService<ImportDocument>());
        Assert.NotNull(provider.GetRequiredService<SearchKnowledge>());

        var initializer = provider.GetRequiredService<KnowledgePersistenceInitializer>();
        await initializer.InitializeAsync();

        Assert.True(await KnowledgeTableExistsAsync());
    }

    [Fact]
    public async Task Initializer_creates_a_persisted_search_vector_and_scope_gin_index()
    {
        await ResetKnowledgeSchemaAsync();
        var store = new PostgresDocumentStore(ConnectionString);
        await store.InitializeAsync();

        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT EXISTS (
                SELECT 1 FROM pg_indexes
                WHERE schemaname = current_schema()
                  AND tablename = 'knowledge_documents'
                  AND indexname = 'ix_knowledge_documents_scope_search'
                  AND indexdef LIKE '%USING gin%'
            )
            AND EXISTS (
                SELECT 1 FROM information_schema.columns
                WHERE table_schema = current_schema()
                  AND table_name = 'knowledge_documents'
                  AND column_name = 'search_vector'
                  AND data_type = 'tsvector'
            )
            """, connection);

        Assert.True((bool)(await command.ExecuteScalarAsync())!);
    }

    [Fact]
    public async Task Reimport_returns_the_persisted_document_identity()
    {
        await ResetKnowledgeSchemaAsync();
        var workspaceId = new WorkspaceId(Guid.NewGuid());
        var projectId = new ProjectId(Guid.NewGuid());
        var store = new PostgresDocumentStore(ConnectionString);
        await store.InitializeAsync();
        var useCase = new ImportDocument(store, AllowDocumentImportScopeGuard.Instance);
        var request = new ImportDocumentRequest(workspaceId, projectId, "owner", "v1", "MIT", "internal", "text/plain", ".txt", "Astra persistence guide", Title: "Persistence guide");

        var first = await useCase.ExecuteAsync(request);
        var second = await useCase.ExecuteAsync(request);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Equal(first.Value!.Id, second.Value!.Id);
        Assert.Equal("Persistence guide", second.Value.Title);
    }

    [Fact]
    public async Task Search_is_scope_isolated_and_preserves_citation_metadata()
    {
        await ResetKnowledgeSchemaAsync();
        var workspaceId = new WorkspaceId(Guid.NewGuid());
        var allowedProjectId = new ProjectId(Guid.NewGuid());
        var otherProjectId = new ProjectId(Guid.NewGuid());
        var store = new PostgresDocumentStore(ConnectionString);
        await store.InitializeAsync();
        var import = new ImportDocument(store, AllowDocumentImportScopeGuard.Instance);

        var allowed = await import.ExecuteAsync(new(workspaceId, allowedProjectId, "astra-owner", "v42", "MIT", "internal", "text/plain", ".txt", "PostgreSQL retrieval citation guide"));
        await import.ExecuteAsync(new(workspaceId, otherProjectId, "other-owner", "v9", "MIT", "internal", "text/plain", ".txt", "PostgreSQL retrieval citation guide"));

        var result = await new SearchKnowledge(store).ExecuteAsync(new(workspaceId, allowedProjectId, "postgresql retrieval"));

        Assert.True(result.IsSuccess);
        var hit = Assert.Single(result.Value!);
        Assert.Equal(allowed.Value!.Id, hit.DocumentId);
        Assert.Equal("astra-owner", hit.SourceOwner);
        Assert.Equal("v42", hit.Version);
        Assert.Equal("user-provided", hit.Provenance);
        Assert.Contains("astra-owner", hit.Citation);
        Assert.Contains("v42", hit.Citation);
        Assert.Contains("PostgreSQL", hit.Snippet);
    }

    [Fact]
    public async Task Document_listing_and_detail_are_bound_to_workspace_and_project_scope()
    {
        await ResetKnowledgeSchemaAsync();
        var workspaceId = new WorkspaceId(Guid.NewGuid());
        var projectId = new ProjectId(Guid.NewGuid());
        var otherProjectId = new ProjectId(Guid.NewGuid());
        var store = new PostgresDocumentStore(ConnectionString);
        await store.InitializeAsync();
        var import = new ImportDocument(store, AllowDocumentImportScopeGuard.Instance);
        var allowed = await import.ExecuteAsync(new(workspaceId, projectId, "wiki-owner", "v1", "MIT", "internal", "text/markdown", ".md", "# Scoped guide"));
        await import.ExecuteAsync(new(workspaceId, otherProjectId, "other-owner", "v1", "MIT", "internal", "text/markdown", ".md", "# Other guide"));

        var listMethod = typeof(PostgresDocumentStore).GetMethod("ListAsync", [typeof(WorkspaceId), typeof(ProjectId), typeof(int), typeof(CancellationToken)]);
        var getMethod = typeof(PostgresDocumentStore).GetMethod("GetAsync", [typeof(WorkspaceId), typeof(ProjectId), typeof(Guid), typeof(CancellationToken)]);

        Assert.NotNull(listMethod);
        Assert.NotNull(getMethod);
        var documents = (IReadOnlyList<KnowledgeDocumentSummary>)(await (Task<IReadOnlyList<KnowledgeDocumentSummary>>)listMethod!.Invoke(store, [workspaceId, projectId, 20, CancellationToken.None])!)!;
        var scopedDetail = (KnowledgeDocumentDetail?)(await (Task<KnowledgeDocumentDetail?>)getMethod!.Invoke(store, [workspaceId, projectId, allowed.Value!.Id, CancellationToken.None])!)!;
        var crossScopeDetail = (KnowledgeDocumentDetail?)(await (Task<KnowledgeDocumentDetail?>)getMethod.Invoke(store, [workspaceId, otherProjectId, allowed.Value!.Id, CancellationToken.None])!)!;

        var document = Assert.Single(documents);
        Assert.Equal(allowed.Value!.Id, document.Id);
        Assert.Equal("wiki-owner", document.SourceOwner);
        Assert.Equal("# Scoped guide", scopedDetail!.Content);
        Assert.Null(crossScopeDetail);
    }

    private const string ConnectionString = "Host=localhost;Port=5432;Database=brain;Username=brain;Password=brain";

    private static async Task ResetKnowledgeSchemaAsync()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("DROP TABLE IF EXISTS knowledge_documents", connection);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<bool> KnowledgeTableExistsAsync()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT to_regclass('knowledge_documents') IS NOT NULL", connection);
        return (bool)(await command.ExecuteScalarAsync())!;
    }
}
