using Brain.Application.Orchestration;
using Brain.Infrastructure.Orchestration;
using Xunit;

namespace Brain.UnitTests.Orchestration;

public sealed class RedisIdempotencyStoreTests
{
    [Fact]
    public async Task Reserve_is_atomic_and_returns_the_original_task_for_a_duplicate_key()
    {
        var store = new RedisIdempotencyStore("localhost:6379", $"test:idempotency:{Guid.NewGuid():N}:");
        var firstTask = new OrchestrationTask("first", "first payload");
        var secondTask = new OrchestrationTask("second", "second payload");

        var first = await store.ReserveAsync("same-key", firstTask, TimeSpan.FromMinutes(1));
        var duplicate = await store.ReserveAsync("same-key", secondTask, TimeSpan.FromMinutes(1));

        Assert.False(first.IsDuplicate);
        Assert.Equal("first", first.Task.Id);
        Assert.True(duplicate.IsDuplicate);
        Assert.Equal("first", duplicate.Task.Id);
        await store.DisposeAsync();
    }

    [Fact]
    public async Task Reserve_allows_a_new_task_after_the_ttl_expires()
    {
        var store = new RedisIdempotencyStore("localhost:6379", $"test:idempotency:{Guid.NewGuid():N}:");
        var first = await store.ReserveAsync("expiring-key", new("first", "payload"), TimeSpan.FromMilliseconds(100));
        await Task.Delay(TimeSpan.FromMilliseconds(250));
        var afterExpiry = await store.ReserveAsync("expiring-key", new("second", "payload"), TimeSpan.FromMinutes(1));

        Assert.False(first.IsDuplicate);
        Assert.False(afterExpiry.IsDuplicate);
        Assert.Equal("second", afterExpiry.Task.Id);
        await store.DisposeAsync();
    }

    [Fact]
    public async Task Release_removes_only_the_reservation_owned_by_the_failed_enqueue()
    {
        var store = new RedisIdempotencyStore("localhost:6379", $"test:idempotency:{Guid.NewGuid():N}:");
        var reservedTask = new OrchestrationTask("reserved", "payload");
        var otherTask = new OrchestrationTask("other", "payload");
        await store.ReserveAsync("rollback-key", reservedTask, TimeSpan.FromMinutes(1));

        var releasedByOtherTask = await store.ReleaseAsync("rollback-key", otherTask);
        var stillReserved = await store.ReserveAsync("rollback-key", otherTask, TimeSpan.FromMinutes(1));
        var releasedByOwner = await store.ReleaseAsync("rollback-key", reservedTask);
        var retry = await store.ReserveAsync("rollback-key", otherTask, TimeSpan.FromMinutes(1));

        Assert.False(releasedByOtherTask);
        Assert.True(stillReserved.IsDuplicate);
        Assert.Equal("reserved", stillReserved.Task.Id);
        Assert.True(releasedByOwner);
        Assert.False(retry.IsDuplicate);
        Assert.Equal("other", retry.Task.Id);
        await store.DisposeAsync();
    }
}
