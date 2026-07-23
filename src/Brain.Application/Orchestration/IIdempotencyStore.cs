namespace Brain.Application.Orchestration;

public sealed record IdempotencyReservation(bool IsDuplicate, OrchestrationTask Task);

public interface IIdempotencyStore
{
    Task<IdempotencyReservation> ReserveAsync(
        string key,
        OrchestrationTask task,
        TimeSpan timeToLive,
        CancellationToken ct = default);

    Task<bool> ReleaseAsync(
        string key,
        OrchestrationTask task,
        CancellationToken ct = default);
}

public interface IIdempotencyReadinessProbe
{
    Task PingAsync();
}
