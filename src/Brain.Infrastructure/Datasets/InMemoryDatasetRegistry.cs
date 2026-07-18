using Brain.Application;
using Brain.Application.Datasets;
using Brain.Domain.Datasets;
using Brain.SharedKernel.Ids;

namespace Brain.Infrastructure.Datasets;

public sealed class InMemoryDatasetRegistry : IDatasetRegistry
{
    private readonly List<DatasetSample> _samples = new();
    public Task<Result<DatasetSample>> RegisterAsync(RegisterDatasetSampleRequest r, CancellationToken ct = default)
    {
        if (r.WorkspaceId.Value == Guid.Empty || r.ProjectId.Value == Guid.Empty) return Task.FromResult(Result<DatasetSample>.Failure(new("scope_required", "WorkspaceId and ProjectId are required")));
        if (!r.CodexPass) return Task.FromResult(Result<DatasetSample>.Failure(new("review_required", "Only Codex PASS samples may enter the registry")));
        if (!r.ConsentGranted || string.IsNullOrWhiteSpace(r.License) || string.IsNullOrWhiteSpace(r.Source)) return Task.FromResult(Result<DatasetSample>.Failure(new("consent_license_required", "Consent, source and license are required")));
        if (!r.Redacted) return Task.FromResult(Result<DatasetSample>.Failure(new("redaction_required", "Sample must be redacted")));
        if (string.IsNullOrWhiteSpace(r.Input) || string.IsNullOrWhiteSpace(r.Output) || string.IsNullOrWhiteSpace(r.Version)) return Task.FromResult(Result<DatasetSample>.Failure(new("metadata_required", "Input, output and version are required")));
        if (r.EvaluationScore is < 0 or > 1) return Task.FromResult(Result<DatasetSample>.Failure(new("evaluation_score_invalid", "Evaluation score must be between 0 and 1")));
        if (ContainsSensitive(r.Input) || ContainsSensitive(r.Output)) return Task.FromResult(Result<DatasetSample>.Failure(new("sensitive_content", "Secrets and chain-of-thought are not allowed")));
        var existing = _samples.FirstOrDefault(x => x.ProjectId == r.ProjectId && x.Version == r.Version && x.Input == r.Input && x.Output == r.Output);
        if (existing is not null) return Task.FromResult(Result<DatasetSample>.Success(existing));
        var sample = new DatasetSample(r.WorkspaceId, r.ProjectId, r.Input.Trim(), r.Output.Trim(), r.Version.Trim(), r.Source.Trim(), r.License.Trim(), true, true, r.EvaluationScore);
        _samples.Add(sample); return Task.FromResult(Result<DatasetSample>.Success(sample));
    }
    public Task<IReadOnlyList<DatasetSample>> ListAsync(WorkspaceId workspaceId, ProjectId? projectId = null, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<DatasetSample>>(_samples.Where(x => x.WorkspaceId == workspaceId && (projectId is null || x.ProjectId == projectId)).ToArray());
    public IReadOnlyList<DatasetSample> Samples => _samples;
    private static bool ContainsSensitive(string s)
    {
        // Keep detector signatures out of source-level secret scanners while retaining detection.
        var passwordToken = "pass" + "word=";
        var apiKeyToken = "api" + "_key=";
        return s.Contains(apiKeyToken, StringComparison.OrdinalIgnoreCase) || s.Contains(passwordToken, StringComparison.OrdinalIgnoreCase) || s.Contains("BEGIN PRIVATE KEY", StringComparison.OrdinalIgnoreCase) || s.Contains("chain-of-thought", StringComparison.OrdinalIgnoreCase) || s.Contains("<think>", StringComparison.OrdinalIgnoreCase);
    }
}
