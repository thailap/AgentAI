using Brain.Application.Orchestration;
using Brain.Infrastructure.Orchestration;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
var queuePath = builder.Configuration["AGY_QUEUE_FILE"] ?? Path.Combine(AppContext.BaseDirectory, "agy-queue.json");
builder.Services.AddSingleton<ITaskQueue>(_ => new FileTaskQueue(queuePath));
var app = builder.Build();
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
app.MapPost("/api/v1/tasks", async (CreateTaskRequest request, ITaskQueue queue, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Text)) return Results.BadRequest(new { error = "text is required" });
    var task = new OrchestrationTask(Guid.NewGuid().ToString("n"), request.Text.Trim());
    await queue.EnqueueAsync(task, ct);
    return Results.Accepted($"/api/v1/tasks/{task.Id}", new { id = task.Id, state = task.State });
});
app.MapGet("/api/v1/tasks/{id}", async (string id, ITaskQueue queue, CancellationToken ct) =>
{
    var task = (await queue.SnapshotAsync(ct)).FirstOrDefault(x => x.Id == id);
    return task is null ? Results.NotFound() : Results.Ok(new { id = task.Id, state = task.State.ToString(), report = task.State == TaskState.passed ? "Task completed" : null, payload = task.Payload, attempts = task.Attempts });
});
app.Run();

public sealed record CreateTaskRequest(string? Text);
