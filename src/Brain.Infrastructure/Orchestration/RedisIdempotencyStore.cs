using System.Text.Json;
using Brain.Application.Orchestration;
using StackExchange.Redis;

namespace Brain.Infrastructure.Orchestration;

public sealed class RedisIdempotencyStore : IIdempotencyStore, IIdempotencyReadinessProbe, IAsyncDisposable
{
    private const string ReserveScript = "local value = redis.call('GET', KEYS[1]); if value then return {0, value}; end; redis.call('PSETEX', KEYS[1], ARGV[1], ARGV[2]); return {1, ARGV[2]};";
    private const string ReleaseScript = "local value = redis.call('GET', KEYS[1]); if value == ARGV[1] then return redis.call('DEL', KEYS[1]); end; return 0;";
    private readonly IConnectionMultiplexer _connection;
    private readonly string _keyPrefix;

    public RedisIdempotencyStore(string connectionString, string keyPrefix = "astra:idempotency:")
    {
        if (string.IsNullOrWhiteSpace(connectionString)) throw new ArgumentException("Redis connection string is required.", nameof(connectionString));
        if (string.IsNullOrWhiteSpace(keyPrefix)) throw new ArgumentException("Redis key prefix is required.", nameof(keyPrefix));

        var options = ConfigurationOptions.Parse(connectionString);
        options.AbortOnConnectFail = false;
        _connection = ConnectionMultiplexer.Connect(options);
        _keyPrefix = keyPrefix;
    }

    public async Task<IdempotencyReservation> ReserveAsync(string key, OrchestrationTask task, TimeSpan timeToLive, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (timeToLive <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(timeToLive));

        var payload = JsonSerializer.Serialize(task);
        var result = (RedisResult[])(await _connection.GetDatabase().ScriptEvaluateAsync(
            ReserveScript,
            [ToRedisKey(key)],
            [(long)Math.Ceiling(timeToLive.TotalMilliseconds), payload]).ConfigureAwait(false))!;

        var wasCreated = (long)result[0] == 1;
        var savedTask = JsonSerializer.Deserialize<OrchestrationTask>((string)result[1]!)
            ?? throw new InvalidOperationException("Redis idempotency value is invalid.");
        return new IdempotencyReservation(!wasCreated, savedTask);
    }

    public async Task<bool> ReleaseAsync(string key, OrchestrationTask task, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var payload = JsonSerializer.Serialize(task);
        var result = await _connection.GetDatabase().ScriptEvaluateAsync(
            ReleaseScript,
            [ToRedisKey(key)],
            [payload]).ConfigureAwait(false);
        return (long)result! == 1;
    }

    public Task PingAsync() => _connection.GetDatabase().PingAsync();

    public ValueTask DisposeAsync()
    {
        _connection.Dispose();
        return ValueTask.CompletedTask;
    }

    private RedisKey ToRedisKey(string key) => _keyPrefix + key;
}
