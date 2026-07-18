using Brain.Application.Orchestration;
using Brain.Infrastructure.Orchestration;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.AddSingleton<IdempotencyStore>();
var queuePath = builder.Configuration["AGY_QUEUE_FILE"] ?? Path.Combine(AppContext.BaseDirectory, "agy-queue.json");
builder.Services.AddSingleton<ITaskQueue>(_ => new FileTaskQueue(queuePath));
var app = builder.Build();
app.UseExceptionHandler();
app.MapHealthChecks("/health/live");
app.MapHealthChecks("/health/ready");
app.MapHealthChecks("/health");
if (app.Environment.IsDevelopment() || app.Environment.EnvironmentName.Equals("Test", StringComparison.OrdinalIgnoreCase))
{
    app.MapGet("/openapi/v1.json", () => Results.Json(new
    {
        openapi = "3.0.3",
        info = new { title = "Brain API", version = "v1" },
        paths = new Dictionary<string, object>
        {
            ["/health/live"] = new { get = new { operationId = "getHealthLive" } },
            ["/health/ready"] = new { get = new { operationId = "getHealthReady" } },
            ["/api/v1/tasks"] = new { post = new { operationId = "createTask" } }
        }
    }));
    app.MapGet("/scalar", () => Results.Content("<!doctype html><title>Brain API</title><a href='/openapi/v1.json'>OpenAPI document</a>", "text/html"));
}
app.MapPost("/api/v1/tasks", async (HttpRequest http, CreateTaskRequest request, ITaskQueue queue, IdempotencyStore idempotency, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Text)) return Results.BadRequest(new { error = "text is required" });
    var key = http.Headers["Idempotency-Key"].FirstOrDefault();
    if (!string.IsNullOrWhiteSpace(key) && idempotency.TryGet(key, out var existing))
        return Results.Accepted($"/api/v1/tasks/{existing.Id}", new { id = existing.Id, state = existing.State });
    var task = new OrchestrationTask(Guid.NewGuid().ToString("n"), request.Text.Trim());
    await queue.EnqueueAsync(task, ct);
    if (!string.IsNullOrWhiteSpace(key)) idempotency.Set(key, task);
    return Results.Accepted($"/api/v1/tasks/{task.Id}", new { id = task.Id, state = task.State });
});
app.MapGet("/api/v1/tasks/{id}", async (string id, ITaskQueue queue, CancellationToken ct) =>
{
    var task = (await queue.SnapshotAsync(ct)).FirstOrDefault(x => x.Id == id);
    return task is null ? Results.NotFound() : Results.Ok(new { id = task.Id, state = task.State.ToString(), report = task.State == TaskState.passed ? "Task completed" : null, payload = task.Payload, attempts = task.Attempts });
});
app.Run();

public sealed record CreateTaskRequest(string? Text);

public sealed class IdempotencyStore
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, OrchestrationTask> _items = new(StringComparer.Ordinal);
    public bool TryGet(string key, out OrchestrationTask task) => _items.TryGetValue(key, out task!);
    public void Set(string key, OrchestrationTask task) => _items.TryAdd(key, task);
}
