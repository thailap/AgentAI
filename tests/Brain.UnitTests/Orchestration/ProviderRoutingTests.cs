using Brain.Application.Providers;
using Brain.SharedKernel.Ids;
using Brain.Worker.Providers;
using Xunit;

namespace Brain.UnitTests.Orchestration;

public sealed class ProviderRoutingTests
{
    [Fact]
    public void Default_local_profiles_fail_closed_until_runtime_readiness_is_supplied()
    {
        var profiles = ProviderProfiles.CreateDefault();

        Assert.False(profiles.Single(provider => provider.Kind == ProviderKind.AntigravityCli).Healthy);
        Assert.False(profiles.Single(provider => provider.Kind == ProviderKind.CodexLocal).Healthy);
    }

    [Fact]
    public void Runtime_readiness_controls_local_provider_selection()
    {
        var router = new ProviderRouter(new ProviderRegistry(
            ProviderProfiles.CreateDefault(agyHealthy: false, codexHealthy: true)));

        var decision = router.Route(Request("task-runtime", ["implementation"], ProviderRiskLevel.Low, 10m));

        Assert.True(decision.IsRouted);
        Assert.Equal(ProviderKind.CodexLocal, decision.ProviderKind);
        Assert.Contains(decision.Audit.Rejections, rejection =>
            rejection.ProviderId == "agy" && rejection.Code == "unhealthy");
    }

    [Fact]
    public void Routes_an_approved_healthy_provider_that_meets_capability_risk_and_budget()
    {
        var router = new ProviderRouter(new ProviderRegistry(ProviderProfiles.CreateDefault(agyHealthy: true, codexHealthy: true)));

        var decision = router.Route(Request("task-implementation", ["implementation"], ProviderRiskLevel.Low, 5m));

        Assert.True(decision.IsRouted);
        Assert.Equal("agy", decision.ProviderId);
        Assert.Equal(ProviderKind.Agy, decision.ProviderKind);
        Assert.DoesNotContain(decision.Audit.Rejections, rejection => rejection.ProviderId == "agy");
        Assert.Contains(decision.Audit.Rejections, rejection => rejection.ProviderId == "groq-api" && rejection.Code == "disabled");
    }

    [Fact]
    public void Never_routes_disabled_or_unhealthy_provider_and_emits_audit_rejections()
    {
        var providers = new[]
        {
            new ProviderProfile("agy", ProviderKind.Agy, Approved: true, Enabled: false, Healthy: true, ["implementation"], ProviderRiskLevel.High, 1m, IsCodexReviewAuthority: false),
            new ProviderProfile("codex", ProviderKind.Codex, Approved: true, Enabled: true, Healthy: false, ["implementation"], ProviderRiskLevel.High, 2m, IsCodexReviewAuthority: true)
        };
        var router = new ProviderRouter(new ProviderRegistry(providers));

        var decision = router.Route(Request("task-none", ["implementation"], ProviderRiskLevel.Low, 5m));

        Assert.False(decision.IsRouted);
        Assert.Null(decision.ProviderId);
        Assert.Contains(decision.Audit.Rejections, rejection => rejection.Code == "disabled");
        Assert.Contains(decision.Audit.Rejections, rejection => rejection.Code == "unhealthy");
    }

    [Fact]
    public void Codex_review_authority_cannot_be_routed_to_agy_even_when_agy_is_cheaper()
    {
        var router = new ProviderRouter(new ProviderRegistry(ProviderProfiles.CreateDefault(agyHealthy: true, codexHealthy: true)));

        var decision = router.Route(Request("task-review", ["review"], ProviderRiskLevel.Medium, 20m, RequiresCodexReviewAuthority: true));

        Assert.True(decision.IsRouted);
        Assert.Equal("codex", decision.ProviderId);
        Assert.True(decision.Audit.RequiresCodexReviewAuthority);
    }

    [Fact]
    public void Rejects_provider_when_capability_risk_or_budget_requirements_are_not_met()
    {
        var providers = new[]
        {
            new ProviderProfile("capability", ProviderKind.Agy, true, true, true, ["implementation"], ProviderRiskLevel.High, 1m, false),
            new ProviderProfile("risk", ProviderKind.Agy, true, true, true, ["review"], ProviderRiskLevel.Low, 1m, false),
            new ProviderProfile("budget", ProviderKind.Codex, true, true, true, ["review"], ProviderRiskLevel.High, 10m, true)
        };
        var router = new ProviderRouter(new ProviderRegistry(providers));

        var decision = router.Route(Request("task-policy", ["review"], ProviderRiskLevel.High, 5m));

        Assert.False(decision.IsRouted);
        Assert.Contains(decision.Audit.Rejections, rejection => rejection.Code == "capability_missing");
        Assert.Contains(decision.Audit.Rejections, rejection => rejection.Code == "risk_exceeded");
        Assert.Contains(decision.Audit.Rejections, rejection => rejection.Code == "budget_exceeded");
    }

    [Fact]
    public void Registry_rejects_duplicate_provider_identifiers()
    {
        var duplicate = new ProviderProfile("agy", ProviderKind.Agy, true, true, true, ["implementation"], ProviderRiskLevel.Low, 1m, false);

        var exception = Assert.Throws<ProviderRegistrationException>(() => new ProviderRegistry([duplicate, duplicate]));
        Assert.Contains("agy", exception.Message);
    }

    [Fact]
    public void Registry_rejects_blank_capability_and_negative_cost()
    {
        var blankCapability = new ProviderProfile("agy", ProviderKind.Agy, true, true, true, ["implementation", " "], ProviderRiskLevel.Low, 1m, false);
        var negativeCost = new ProviderProfile("codex", ProviderKind.Codex, true, true, true, ["review"], ProviderRiskLevel.High, -1m, true);

        Assert.Throws<ProviderRegistrationException>(() => new ProviderRegistry([blankCapability]));
        Assert.Throws<ProviderRegistrationException>(() => new ProviderRegistry([negativeCost]));
    }

    [Fact]
    public void Registry_rejects_non_codex_and_multiple_codex_review_authorities()
    {
        var agyAuthority = new ProviderProfile("agy", ProviderKind.Agy, true, true, true, ["review"], ProviderRiskLevel.High, 1m, true);
        var codexAuthority = new ProviderProfile("codex-a", ProviderKind.Codex, true, true, true, ["review"], ProviderRiskLevel.High, 1m, true);
        var secondCodexAuthority = new ProviderProfile("codex-b", ProviderKind.Codex, true, true, true, ["review"], ProviderRiskLevel.High, 2m, true);

        Assert.Throws<ProviderRegistrationException>(() => new ProviderRegistry([agyAuthority]));
        Assert.Throws<ProviderRegistrationException>(() => new ProviderRegistry([codexAuthority, secondCodexAuthority]));
    }

    [Fact]
    public void Routing_rejects_missing_workspace_or_project_scope()
    {
        var router = new ProviderRouter(new ProviderRegistry(ProviderProfiles.CreateDefault(agyHealthy: true, codexHealthy: true)));

        Assert.Throws<ArgumentException>(() => router.Route(new ProviderRouteRequest("task", default, new ProjectId(Guid.NewGuid()), ["implementation"], ProviderRiskLevel.Low, 5m)));
        Assert.Throws<ArgumentException>(() => router.Route(new ProviderRouteRequest("task", new WorkspaceId(Guid.NewGuid()), default, ["implementation"], ProviderRiskLevel.Low, 5m)));
    }

    [Fact]
    public void Routing_audit_is_a_defensive_snapshot_of_request_and_rejections()
    {
        var capabilities = new List<string> { "implementation" };
        var providers = new[]
        {
            new ProviderProfile("disabled", ProviderKind.Agy, true, false, true, ["implementation"], ProviderRiskLevel.High, 1m, false),
            new ProviderProfile("codex", ProviderKind.Codex, true, true, true, ["implementation"], ProviderRiskLevel.High, 2m, true)
        };
        var router = new ProviderRouter(new ProviderRegistry(providers));

        var decision = router.Route(Request("task-audit", capabilities, ProviderRiskLevel.Low, 5m));
        capabilities[0] = "review";
        var auditCapabilities = Assert.IsAssignableFrom<IList<string>>(decision.Audit.RequiredCapabilities);
        Assert.Throws<NotSupportedException>(() => auditCapabilities[0] = "changed");
        var auditRejections = Assert.IsAssignableFrom<IList<ProviderRoutingRejection>>(decision.Audit.Rejections);
        Assert.Throws<NotSupportedException>(() => auditRejections.Clear());
        Assert.Equal(["implementation"], decision.Audit.RequiredCapabilities);
        Assert.Single(decision.Audit.Rejections);
    }

    [Fact]
    public void Review_authority_route_requires_a_registered_codex_authority()
    {
        var codexWithoutAuthority = new ProviderProfile("codex", ProviderKind.Codex, true, true, true, ["review"], ProviderRiskLevel.High, 1m, false);
        var router = new ProviderRouter(new ProviderRegistry([codexWithoutAuthority]));

        var decision = router.Route(Request("task-review", ["review"], ProviderRiskLevel.Low, 10m, RequiresCodexReviewAuthority: true));

        Assert.False(decision.IsRouted);
        Assert.Contains(decision.Audit.Rejections, rejection => rejection.Code == "codex_review_authority_required");
    }

    private static ProviderRouteRequest Request(
        string taskId,
        IReadOnlyCollection<string> capabilities,
        ProviderRiskLevel risk,
        decimal budget,
        bool RequiresCodexReviewAuthority = false) =>
        new(taskId, new WorkspaceId(Guid.NewGuid()), new ProjectId(Guid.NewGuid()), capabilities, risk, budget, RequiresCodexReviewAuthority);
}
