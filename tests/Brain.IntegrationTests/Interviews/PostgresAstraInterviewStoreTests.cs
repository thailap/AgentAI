using Brain.Infrastructure.Interviews;
using Npgsql;

namespace Brain.IntegrationTests.Interviews;

public sealed class PostgresAstraInterviewStoreTests
{
    private static readonly string Connection = Environment.GetEnvironmentVariable("BRAIN_TEST_DB") ?? "Host=localhost;Port=5432;Database=brain;Username=brain;Password=brain";

    [Fact]
    public async Task Active_interview_is_idempotent_scoped_and_persisted_after_restart()
    {
        var first = new PostgresAstraInterviewStore(Connection);
        await first.InitializeAsync();
        await ResetAsync();
        var workspace = Guid.NewGuid();

        var created = await first.EnsureNanobotAsync(workspace, "astra-global");
        var duplicate = await first.EnsureNanobotAsync(workspace, "astra-global");
        var isolated = await first.GetActiveAsync(Guid.NewGuid(), "astra-global");
        var afterRestart = await new PostgresAstraInterviewStore(Connection).GetActiveAsync(workspace, "astra-global");

        Assert.Equal(created.Id, duplicate.Id);
        Assert.Null(isolated);
        Assert.Equal(created.Id, afterRestart?.Id);
    }

    [Fact]
    public async Task Answer_completes_the_persisted_session()
    {
        var store = new PostgresAstraInterviewStore(Connection);
        await store.InitializeAsync();
        await ResetAsync();
        var workspace = Guid.NewGuid();
        var session = await store.EnsureNanobotAsync(workspace, "astra-global");

        var answered = await store.AnswerAsync(session.Id, workspace, "astra-global", "all");
        var duplicate = await store.AnswerAsync(session.Id, workspace, "astra-global", "all");

        Assert.Equal("completed", answered?.State);
        Assert.Equal("all", answered?.Answer);
        Assert.Equal(answered?.Id, duplicate?.Id);
        Assert.Equal("completed", duplicate?.State);
        Assert.Equal("all", duplicate?.Answer);
        Assert.Null(await store.GetActiveAsync(workspace, "astra-global"));
    }

    private static async Task ResetAsync()
    {
        await using var connection = new NpgsqlConnection(Connection);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("TRUNCATE TABLE astra_interview_sessions", connection);
        await command.ExecuteNonQueryAsync();
    }
}
