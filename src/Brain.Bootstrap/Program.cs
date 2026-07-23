using Brain.Api;
using Brain.Application.Audit;
using Brain.Application.Orchestration;
using Brain.Bootstrap;
using Brain.Infrastructure.Knowledge;
using Brain.Infrastructure.Orchestration;
using Brain.Infrastructure.Persistence;
using Brain.Application.Providers;
using Brain.Worker.Providers;
using Brain.Worker.Evolution;
using Brain.Application.Evolution;
using Brain.Infrastructure.Evolution;
using Brain.Application.Interviews;
using Brain.Infrastructure.Interviews;
using Brain.Application.Traceability;
using Brain.Application.Projects;
using Brain.Infrastructure.Traceability;
using Brain.Application.Conversations;
using Brain.Infrastructure.Conversations;
using Brain.Application.Governance;
using Brain.Infrastructure.Governance;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddProblemDetails();
var redisConnection = builder.Configuration.GetConnectionString("Redis")
    ?? builder.Configuration["Redis:Configuration"]
    ?? Environment.GetEnvironmentVariable("BRAIN_REDIS_CONNECTION")
    ?? "localhost:6379";
var idempotencyTtl = TimeSpan.FromHours(builder.Configuration.GetValue<int?>("Redis:IdempotencyTtlHours") ?? 24);
var postgresConnection = builder.Configuration.GetConnectionString("Postgres")
    ?? builder.Configuration["Postgres:ConnectionString"]
    ?? Environment.GetEnvironmentVariable("BRAIN_POSTGRES_CONNECTION")
    ?? "Host=localhost;Port=5432;Database=brain;Username=brain;Password=brain";
// PostgresTaskQueue is a singleton hosted by the API; keep its immutable EF
// options singleton while DbContext instances remain scoped per operation.
builder.Services.AddDbContext<BrainDbContext>(options => options.UseNpgsql(postgresConnection),
    contextLifetime: ServiceLifetime.Scoped,
    optionsLifetime: ServiceLifetime.Singleton);
builder.Services.AddAstraKnowledgePersistence(postgresConnection);
builder.Services.AddScoped<IAuditWriter, PostgresAuditWriter>();
builder.Services.AddScoped<ICodexTaskDecisionService, CodexTaskDecisionService>();
builder.Services.AddSingleton(new RedisIdempotencyStore(redisConnection));
builder.Services.AddSingleton<IIdempotencyStore>(services => services.GetRequiredService<RedisIdempotencyStore>());
builder.Services.AddSingleton<IIdempotencyReadinessProbe>(services => services.GetRequiredService<RedisIdempotencyStore>());
builder.Services.AddHealthChecks().AddCheck<RedisReadinessHealthCheck>("redis", tags: ["ready"]);
builder.Services.AddHealthChecks().AddCheck("postgres", () =>
{
    try
    {
        using var connection = new Npgsql.NpgsqlConnection(postgresConnection);
        connection.Open();
        return Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Healthy("PostgreSQL is reachable.");
    }
    catch (Exception exception)
    {
        return Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Unhealthy("PostgreSQL is unavailable.", exception);
    }
}, tags: ["ready"]);
builder.Services.AddSingleton<PostgresTaskQueue>();
builder.Services.AddSingleton<ITaskQueue>(sp => sp.GetRequiredService<PostgresTaskQueue>());
builder.Services.AddSingleton<PostgresProviderSettingsStore>();
builder.Services.AddSingleton<IProviderSettingsStore>(services => services.GetRequiredService<PostgresProviderSettingsStore>());
builder.Services.AddSingleton<PostgresAgyRunnerReadinessStore>(_ => new PostgresAgyRunnerReadinessStore(postgresConnection));
builder.Services.AddSingleton<IAgyRunnerReadinessStore>(services => services.GetRequiredService<PostgresAgyRunnerReadinessStore>());
var providerVaultKeyPath = builder.Configuration["BRAIN_PROVIDER_VAULT_KEY_PATH"]
    ?? Path.Combine(builder.Environment.ContentRootPath, ".astra-secrets", "provider-vault.key");
builder.Services.AddSingleton<EncryptedProviderSecretVault>(_ => new EncryptedProviderSecretVault(postgresConnection, providerVaultKeyPath));
builder.Services.AddSingleton<IProviderSecretVault>(services => services.GetRequiredService<EncryptedProviderSecretVault>());
builder.Services.AddSingleton<IProviderSecretResolver, EnvironmentProviderSecretResolver>();
builder.Services.AddHttpClient("provider-remote", client => client.Timeout = TimeSpan.FromSeconds(20));
builder.Services.AddHttpClient("astra-market", client =>
{
    client.BaseAddress = new Uri("https://api.github.com/");
    client.DefaultRequestHeaders.UserAgent.ParseAdd("AGGROW-Astra/1.0");
    client.Timeout = TimeSpan.FromSeconds(20);
});
builder.Services.AddHttpClient("youtube-resolver", client =>
{
    client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 AGGROW-Astra/1.0");
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddSingleton<IAstraMarketResearch, GitHubAstraMarketResearch>();
builder.Services.AddSingleton<PostgresAstraEvolutionStore>(_ => new PostgresAstraEvolutionStore(postgresConnection));
builder.Services.AddSingleton<IAstraEvolutionStore>(sp => sp.GetRequiredService<PostgresAstraEvolutionStore>());
builder.Services.AddSingleton<PostgresAstraInterviewStore>(_ => new PostgresAstraInterviewStore(postgresConnection));
builder.Services.AddSingleton<IAstraInterviewStore>(sp => sp.GetRequiredService<PostgresAstraInterviewStore>());
builder.Services.AddSingleton<IProviderConnectionTester, RemoteProviderConnectionTester>();
builder.Services.AddSingleton<PostgresTraceStore>(_ => new PostgresTraceStore(postgresConnection));
builder.Services.AddSingleton<ITraceStore>(sp => sp.GetRequiredService<PostgresTraceStore>());
builder.Services.AddSingleton<TraceService>();
builder.Services.AddSingleton<PostgresLocalProjectMappingStore>(_ => new PostgresLocalProjectMappingStore(postgresConnection));
builder.Services.AddSingleton<ILocalProjectMappingStore>(sp => sp.GetRequiredService<PostgresLocalProjectMappingStore>());
builder.Services.AddSingleton<LocalProjectMappingService>();
builder.Services.AddSingleton<PostgresConversationStore>(_ => new PostgresConversationStore(postgresConnection));
builder.Services.AddSingleton<IConversationStore>(sp => sp.GetRequiredService<PostgresConversationStore>());
builder.Services.AddSingleton<ConversationService>();
builder.Services.AddSingleton<PostgresApprovalStore>(_ => new PostgresApprovalStore(postgresConnection));
builder.Services.AddSingleton<IApprovalStore>(sp => sp.GetRequiredService<PostgresApprovalStore>());
builder.Services.AddSingleton<ApprovalService>();
builder.Services.AddHostedService<AstraResearchWorker>();
var app = builder.Build();
await app.Services.GetRequiredService<PostgresTaskQueue>().InitializeAsync();
await app.Services.GetRequiredService<EncryptedProviderSecretVault>().InitializeAsync();
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<BrainDbContext>();
    await db.Database.EnsureCreatedAsync();
    await WorkspaceScopeSeeder.SeedAsync(db);
}
await app.Services.GetRequiredService<PostgresProviderSettingsStore>().InitializeAsync();
await app.Services.GetRequiredService<PostgresAgyRunnerReadinessStore>().InitializeAsync();
await app.Services.GetRequiredService<PostgresAstraEvolutionStore>().InitializeAsync();
await app.Services.GetRequiredService<PostgresAstraInterviewStore>().InitializeAsync();
await app.Services.GetRequiredService<PostgresTraceStore>().InitializeAsync();
await app.Services.GetRequiredService<PostgresLocalProjectMappingStore>().InitializeAsync();
await app.Services.GetRequiredService<PostgresConversationStore>().InitializeAsync();
await app.Services.GetRequiredService<PostgresApprovalStore>().InitializeAsync();
BrainApiEndpoints.Map(app, idempotencyTtl);
app.Run();
