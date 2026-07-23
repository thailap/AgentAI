using Brain.Application.Providers;

namespace Brain.Worker.Providers;

public sealed class ProviderRegistrationException(string message) : InvalidOperationException(message);

public sealed class ProviderRegistry : IProviderRegistry
{
    private readonly IReadOnlyCollection<ProviderProfile> _providers;

    public ProviderRegistry(IEnumerable<ProviderProfile> providers)
    {
        var registered = new Dictionary<string, ProviderProfile>(StringComparer.OrdinalIgnoreCase);
        var codexReviewAuthorityCount = 0;
        foreach (var provider in providers)
        {
            if (string.IsNullOrWhiteSpace(provider.Id)) throw new ProviderRegistrationException("Provider id is required.");
            if (provider.Capabilities is null || provider.Capabilities.Count == 0 || provider.Capabilities.Any(string.IsNullOrWhiteSpace))
                throw new ProviderRegistrationException($"Provider '{provider.Id}' requires non-blank capabilities.");
            if (provider.EstimatedCost < 0) throw new ProviderRegistrationException($"Provider '{provider.Id}' cannot have a negative estimated cost.");
            if (provider.IsCodexReviewAuthority && provider.Kind != ProviderKind.Codex)
                throw new ProviderRegistrationException("Only Codex may be registered as review authority.");
            if (provider.IsCodexReviewAuthority && ++codexReviewAuthorityCount > 1)
                throw new ProviderRegistrationException("Only one Codex review authority may be registered.");

            var snapshot = provider with
            {
                Id = provider.Id.Trim(),
                Capabilities = Array.AsReadOnly(provider.Capabilities.Select(capability => capability.Trim()).ToArray())
            };
            if (!registered.TryAdd(snapshot.Id, snapshot)) throw new ProviderRegistrationException($"Duplicate provider registration '{snapshot.Id}'.");
        }

        _providers = Array.AsReadOnly(registered.Values.ToArray());
    }

    public IReadOnlyCollection<ProviderProfile> List() => _providers;
}

public static class ProviderProfiles
{
    /// <summary>
    /// Local providers fail closed. Their health must be supplied by the runtime
    /// composition root after validating the concrete runner configuration.
    /// </summary>
    public static IReadOnlyCollection<ProviderProfile> CreateDefault(
        bool agyHealthy = false,
        bool codexHealthy = false) =>
    [
        new ProviderProfile("agy", ProviderKind.AntigravityCli, Approved: true, Enabled: true, Healthy: agyHealthy,
            Capabilities: ["implementation", "research"], MaximumRisk: ProviderRiskLevel.Medium,
            EstimatedCost: 1m, IsCodexReviewAuthority: false, Configuration: CliDescriptor("Antigravity CLI", "Local Antigravity command-line worker.")),
        new ProviderProfile("codex", ProviderKind.CodexLocal, Approved: true, Enabled: true, Healthy: codexHealthy,
            Capabilities: ["implementation", "review", "reasoning"], MaximumRisk: ProviderRiskLevel.High,
            EstimatedCost: 5m, IsCodexReviewAuthority: true, Configuration: CliDescriptor("Codex Local", "Local Codex runner and sole review authority.")),
        new ProviderProfile("groq-api", ProviderKind.GroqApi, Approved: true, Enabled: false, Healthy: false,
            Capabilities: ["reasoning", "chat"], MaximumRisk: ProviderRiskLevel.Medium,
            EstimatedCost: 2m, IsCodexReviewAuthority: false, Configuration: ApiDescriptor("Groq API", "OpenAI-compatible Groq API.")),
        new ProviderProfile("gemini-api", ProviderKind.GeminiApi, Approved: true, Enabled: false, Healthy: false,
            Capabilities: ["reasoning", "chat"], MaximumRisk: ProviderRiskLevel.Medium,
            EstimatedCost: 2m, IsCodexReviewAuthority: false, Configuration: ApiDescriptor("Gemini API", "Google Gemini API.")),
        new ProviderProfile("claude-api", ProviderKind.ClaudeApi, Approved: true, Enabled: false, Healthy: false,
            Capabilities: ["reasoning", "chat"], MaximumRisk: ProviderRiskLevel.Medium,
            EstimatedCost: 3m, IsCodexReviewAuthority: false, Configuration: ApiDescriptor("Claude API", "Anthropic Claude API."))
    ];

    private static ProviderConfigurationDescriptor CliDescriptor(string displayName, string description) =>
        new(displayName, description, SupportsConnectionTest: true,
            [new ProviderSettingDescriptor("enabled", "Enabled", Required: true, IsSecret: false)]);

    private static ProviderConfigurationDescriptor ApiDescriptor(string displayName, string description) =>
        new(displayName, description, SupportsConnectionTest: true,
            [
                new ProviderSettingDescriptor("endpoint", "Endpoint", Required: true, IsSecret: false, "https://…"),
                new ProviderSettingDescriptor("model", "Model", Required: true, IsSecret: false),
                new ProviderSettingDescriptor("secretRef", "API key", Required: true, IsSecret: true)
            ]);
}
