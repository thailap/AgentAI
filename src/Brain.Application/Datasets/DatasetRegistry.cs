using Brain.Application;
using Brain.Domain.Datasets;
using Brain.SharedKernel.Ids;

namespace Brain.Application.Datasets;

public sealed record RegisterDatasetSampleRequest(
    WorkspaceId WorkspaceId, ProjectId ProjectId, string Input, string Output,
    string Version, string Source, string License, bool ConsentGranted,
    bool Redacted, decimal EvaluationScore, bool CodexPass = false);

public interface IDatasetRegistry
{
    Task<Result<DatasetSample>> RegisterAsync(RegisterDatasetSampleRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<DatasetSample>> ListAsync(WorkspaceId workspaceId, ProjectId? projectId = null, CancellationToken ct = default);
}

public sealed class RegisterDatasetSample(IDatasetRegistry registry)
{
    public Task<Result<DatasetSample>> ExecuteAsync(RegisterDatasetSampleRequest request, CancellationToken ct = default) => registry.RegisterAsync(request, ct);
}
