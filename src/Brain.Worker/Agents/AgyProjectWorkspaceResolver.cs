using Brain.Application.Orchestration;
using Brain.Application.Projects;

namespace Brain.Worker.Agents;

public sealed class AgyProjectWorkspaceResolver(ILocalProjectMappingStore mappings, AgyRunnerOptions options)
{
    public async Task<string> ResolveAsync(OrchestrationTask task, CancellationToken ct = default)
    {
        if (task.WorkspaceId == Guid.Empty || string.IsNullOrWhiteSpace(task.ProjectId))
            throw new AgyProjectWorkspaceUnavailableException("workspace_scope_missing", "Task chưa có Workspace/Project scope hợp lệ.");

        var mapping = await mappings.FindAsync(task.WorkspaceId, task.ProjectId, ct);
        if (mapping is null)
            throw new AgyProjectWorkspaceUnavailableException("workspace_mapping_missing", "Project chưa được map tới thư mục local.");

        var allowedRoot = string.IsNullOrWhiteSpace(options.AllowedWorkspaceRoot) ? options.WorkspaceRoot : options.AllowedWorkspaceRoot;
        if (!PathPolicy.IsExistingDirectory(mapping.NormalizedPath))
            throw new AgyProjectWorkspaceUnavailableException("workspace_missing", "Thư mục Project đã map không còn khả dụng.");
        if (!PathPolicy.IsWithin(allowedRoot, mapping.NormalizedPath))
            throw new AgyProjectWorkspaceUnavailableException("workspace_outside_allowed_root", "Thư mục Project nằm ngoài vùng workspace được phép.");
        return PathPolicy.Resolve(mapping.NormalizedPath);
    }
}

public sealed class AgyProjectWorkspaceUnavailableException(string code, string diagnostic) : Exception($"{code}:{diagnostic}")
{
    public string Code { get; } = code;
    public string Diagnostic { get; } = diagnostic;
}
