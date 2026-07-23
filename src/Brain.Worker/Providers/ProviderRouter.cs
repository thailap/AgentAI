using Brain.Application.Providers;

namespace Brain.Worker.Providers;

public sealed class ProviderRouter(IProviderRegistry registry) : IProviderRouter
{
    public ProviderRoutingDecision Route(ProviderRouteRequest request)
    {
        Validate(request);
        var rejections = new List<ProviderRoutingRejection>();
        var eligible = new List<ProviderProfile>();

        foreach (var provider in registry.List())
        {
            var rejection = RejectReason(provider, request);
            if (rejection is null) eligible.Add(provider);
            else rejections.Add(new ProviderRoutingRejection(provider.Id, rejection));
        }

        var selected = eligible.OrderBy(provider => provider.EstimatedCost).ThenBy(provider => provider.Id, StringComparer.Ordinal).FirstOrDefault();
        var audit = new ProviderRoutingAudit(
            request.TaskId,
            request.WorkspaceId,
            request.ProjectId,
            request.Risk,
            request.Budget,
            request.RequiresCodexReviewAuthority,
            Array.AsReadOnly(request.RequiredCapabilities.ToArray()),
            Array.AsReadOnly(rejections.ToArray()),
            DateTimeOffset.UtcNow);
        return selected is null
            ? new ProviderRoutingDecision(false, null, null, "no_eligible_provider", audit)
            : new ProviderRoutingDecision(true, selected.Id, selected.Kind, "eligible_provider_selected", audit);
    }

    private static string? RejectReason(ProviderProfile provider, ProviderRouteRequest request)
    {
        if (!provider.Approved) return "not_approved";
        if (!provider.Enabled) return "disabled";
        if (!provider.Healthy) return "unhealthy";
        if (provider.MaximumRisk < request.Risk) return "risk_exceeded";
        if (provider.EstimatedCost > request.Budget) return "budget_exceeded";
        if (request.RequiresCodexReviewAuthority && (!IsCodexKind(provider.Kind) || !provider.IsCodexReviewAuthority)) return "codex_review_authority_required";
        if (request.RequiredCapabilities.Any(capability => !provider.Capabilities.Contains(capability, StringComparer.OrdinalIgnoreCase))) return "capability_missing";
        return null;
    }

    private static void Validate(ProviderRouteRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.TaskId)) throw new ArgumentException("Provider routing requires a task id.", nameof(request));
        if (request.WorkspaceId.Value == Guid.Empty) throw new ArgumentException("Provider routing requires a workspace scope.", nameof(request));
        if (request.ProjectId.Value == Guid.Empty) throw new ArgumentException("Provider routing requires a project scope.", nameof(request));
        if (request.RequiredCapabilities is null || request.RequiredCapabilities.Count == 0 || request.RequiredCapabilities.Any(string.IsNullOrWhiteSpace)) throw new ArgumentException("Provider routing requires non-blank capabilities.", nameof(request));
        if (request.Budget < 0) throw new ArgumentOutOfRangeException(nameof(request));
    }

    private static bool IsCodexKind(ProviderKind kind) => kind == ProviderKind.Codex;
}
