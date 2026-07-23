using Brain.Application.Providers;
using Brain.Infrastructure.Persistence;
using Npgsql;
using Xunit;

namespace Brain.IntegrationTests.Providers;

public sealed class PostgresAgyRunnerReadinessStoreTests
{
    private const string ConnectionString = "Host=localhost;Port=5432;Database=brain;Username=brain;Password=brain";

    [Fact]
    public async Task Heartbeat_survives_a_fresh_store_instance_without_persisting_local_paths()
    {
        var runnerId = $"test-{Guid.NewGuid():N}";
        try
        {
            var heartbeat = DateTimeOffset.UtcNow;
            var first = new PostgresAgyRunnerReadinessStore(ConnectionString, runnerId);
            await first.InitializeAsync();
            await first.RecordAsync(new(true, true, true, AgyRunnerReadiness.RequiredModel, true, heartbeat, CliVersion: "agy 1.4.2"));

            var afterRestart = new PostgresAgyRunnerReadinessStore(ConnectionString, runnerId);
            await afterRestart.InitializeAsync();
            var snapshot = await afterRestart.GetAsync();

            Assert.NotNull(snapshot);
            Assert.True(snapshot!.Enabled);
            Assert.True(snapshot.ExecutableAvailable);
            Assert.True(snapshot.WorkspaceAvailable);
            Assert.Equal(AgyRunnerReadiness.RequiredModel, snapshot.Model);
            Assert.NotNull(snapshot.HeartbeatAt);
            Assert.NotNull(snapshot.ObservedAt);
            Assert.InRange((snapshot.ObservedAt!.Value - DateTimeOffset.UtcNow).Duration(), TimeSpan.Zero, TimeSpan.FromSeconds(5));
            Assert.Equal("agy 1.4.2", snapshot.CliVersion);
            Assert.NotNull(snapshot.DatabaseNow);
            Assert.InRange((snapshot.DatabaseNow!.Value - DateTimeOffset.UtcNow).Duration(), TimeSpan.Zero, TimeSpan.FromSeconds(5));
            Assert.InRange((snapshot.DatabaseNow.Value - snapshot.HeartbeatAt.Value).Duration(), TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }
        finally
        {
            await using var connection = new NpgsqlConnection(ConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("DELETE FROM agy_runner_readiness WHERE \"RunnerId\"=@runnerId", connection);
            command.Parameters.AddWithValue("runnerId", runnerId);
            await command.ExecuteNonQueryAsync();
        }
    }
}
