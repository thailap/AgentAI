using Brain.Application.Providers;
using Brain.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Brain.IntegrationTests.Providers;

public sealed class PostgresProviderSettingsStoreTests
{
    private const string ConnectionString = "Host=localhost;Port=5432;Database=brain;Username=brain;Password=brain";

    [Fact]
    public async Task Update_survives_a_fresh_store_instance_without_exposing_a_raw_secret()
    {
        await ResetAsync();
        var options = new DbContextOptionsBuilder<BrainDbContext>().UseNpgsql(ConnectionString).Options;
        var first = new PostgresProviderSettingsStore(options);
        await first.InitializeAsync();

        var updated = await first.UpdateAsync(new ProviderSafeConfigurationUpdate(
            "groq", Enabled: true, Model: "llama-3.3-70b-versatile", Endpoint: "https://gateway.example.test/openai/v1",
            IsDefault: true, SecretReference: "secret://providers/groq/api-key"));

        Assert.True(updated.IsSuccess);

        var afterRestart = new PostgresProviderSettingsStore(options);
        await afterRestart.InitializeAsync();
        var provider = Assert.Single(await afterRestart.ListAsync(), item => item.Id == "groq");

        Assert.True(provider.Enabled);
        Assert.True(provider.Configured);
        Assert.True(provider.IsDefault);
        Assert.Equal("https://gateway.example.test/openai/v1", provider.Endpoint);
        Assert.DoesNotContain("Secret", string.Join('|', provider.GetType().GetProperties().Select(property => property.Name)), StringComparison.OrdinalIgnoreCase);
        Assert.Equal("secret://providers/groq/api-key", (await afterRestart.TryGetSecretReferenceAsync("groq"))?.Value);
    }

    private static async Task ResetAsync()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("DROP TABLE IF EXISTS provider_settings", connection);
        await command.ExecuteNonQueryAsync();
    }
}
