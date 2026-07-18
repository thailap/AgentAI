namespace Brain.Application.Orchestration;
public interface ITaskExecutor { Task ExecuteAsync(OrchestrationTask task, CancellationToken ct); Task<bool> CodexPassAsync(OrchestrationTask task, CancellationToken ct); }
