namespace Brain.Application.Orchestration; public interface ITaskQueue { Task EnqueueAsync(string id,CancellationToken ct); Task<string?> DequeueAsync(CancellationToken ct); }
