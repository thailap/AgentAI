using Brain.Application.Traceability;
using Xunit;

namespace Brain.UnitTests.Traceability;

public sealed class TraceServiceTests
{
    [Fact]
    public async Task Append_is_idempotent_and_preserves_event_order_within_scope()
    {
        var store = new MemoryTraceStore();
        var service = new TraceService(store);
        var workspace = Guid.NewGuid();
        var project = Guid.NewGuid();
        var first = new TraceEventDraft(workspace, project, "trace-1", "request.created", "user", "request-1", "request", "idem-1");

        var created = await service.AppendAsync(first);
        var duplicate = await service.AppendAsync(first);
        await service.AppendAsync(first with { Kind = "topic.created", EntityId = "topic-1", EntityType = "topic", IdempotencyKey = "idem-2" });

        var history = await service.GetAsync(workspace, project, "trace-1");
        Assert.Equal(created.Id, duplicate.Id);
        Assert.Equal(["request.created", "topic.created"], history.Select(item => item.Kind));
    }

    [Fact]
    public async Task Read_never_returns_events_from_another_project()
    {
        var store = new MemoryTraceStore();
        var service = new TraceService(store);
        var workspace = Guid.NewGuid();
        var project = Guid.NewGuid();
        await service.AppendAsync(new(workspace, project, "trace-1", "request.created", "user", "r1", "request", "idem-1"));

        Assert.Empty(await service.GetAsync(workspace, Guid.NewGuid(), "trace-1"));
    }

    private sealed class MemoryTraceStore : ITraceStore
    {
        private readonly List<TraceEvent> events = [];

        public Task<TraceEvent> AppendAsync(TraceEventDraft draft, CancellationToken ct = default)
        {
            var existing = events.FirstOrDefault(item => item.WorkspaceId == draft.WorkspaceId && item.ProjectId == draft.ProjectId && item.IdempotencyKey == draft.IdempotencyKey);
            if (existing is not null) return Task.FromResult(existing);
            var created = TraceEvent.Create(draft, events.Count + 1);
            events.Add(created);
            return Task.FromResult(created);
        }

        public Task<IReadOnlyList<TraceEvent>> ListAsync(Guid workspaceId, Guid projectId, string traceId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<TraceEvent>>(events.Where(item => item.WorkspaceId == workspaceId && item.ProjectId == projectId && item.TraceId == traceId).OrderBy(item => item.Sequence).ToArray());
    }
}
