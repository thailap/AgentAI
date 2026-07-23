using Brain.SharedKernel.Ids;
using System.Text.RegularExpressions;

namespace Brain.Application.Providers;

public enum ProviderKind
{
    Agy = 1,
    AntigravityCli = Agy,
    Codex = 2,
    CodexLocal = Codex,
    GroqApi = 3,
    GeminiApi = 4,
    ClaudeApi = 5
}
public enum ProviderRiskLevel { Low = 1, Medium = 2, High = 3 }

/// <summary>A non-secret reference into the configured secret store. Raw API keys are never part of provider contracts.</summary>
public sealed record ProviderSecretReference(string Value);

public sealed record ProviderSettingDescriptor(string Name, string Label, bool Required, bool IsSecret, string? Placeholder = null);

public sealed record ProviderConfigurationDescriptor(
    string DisplayName,
    string Description,
    bool SupportsConnectionTest,
    IReadOnlyCollection<ProviderSettingDescriptor> Settings);

/// <summary>Explicit runtime configuration for HTTP model providers. The secret is referenced, not embedded.</summary>
public sealed record ProviderEndpointConfiguration(
    ProviderKind Kind,
    string Endpoint,
    string Model,
    ProviderSecretReference SecretReference);

public sealed record ProviderConfigurationValidation(bool IsValid, string? Code, string? Message)
{
    public static ProviderConfigurationValidation Valid() => new(true, null, null);
    public static ProviderConfigurationValidation Invalid(string code, string message) => new(false, code, message);
}

public static class ProviderConfigurationValidator
{
    public static ProviderConfigurationValidation Validate(ProviderEndpointConfiguration configuration)
    {
        if (configuration is null) return ProviderConfigurationValidation.Invalid("configuration_required", "Provider configuration is required.");
        if (configuration.Kind is not (ProviderKind.GroqApi or ProviderKind.GeminiApi or ProviderKind.ClaudeApi))
            return ProviderConfigurationValidation.Invalid("unsupported_provider_kind", "Endpoint configuration is only valid for API providers.");
        if (!Uri.TryCreate(configuration.Endpoint, UriKind.Absolute, out var endpoint) || endpoint.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(endpoint.UserInfo) || !string.IsNullOrEmpty(endpoint.Query) || !string.IsNullOrEmpty(endpoint.Fragment))
            return ProviderConfigurationValidation.Invalid("endpoint_invalid", "Provider endpoint must be an absolute HTTPS URL without credentials, query, or fragment.");
        if (string.IsNullOrWhiteSpace(configuration.Model) || configuration.Model.Length > 200 || configuration.Model.Any(char.IsWhiteSpace))
            return ProviderConfigurationValidation.Invalid("model_invalid", "Provider model is required and cannot contain whitespace.");
        if (configuration.SecretReference is null || !IsSafeSecretReference(configuration.SecretReference.Value))
            return ProviderConfigurationValidation.Invalid("secret_reference_invalid", "Provider secret must be a safe secret-store reference.");
        return ProviderConfigurationValidation.Valid();
    }

    private static bool IsSafeSecretReference(string? value) => ProviderSecretReferencePolicy.IsValid(value);
}

/// <summary>
/// A provider may name a value in the server-side secret store, but it must never
/// receive a key-shaped value from the API. The fixed scheme also prevents an
/// arbitrary configuration value from being treated as a secret-store lookup.
/// </summary>
public static partial class ProviderSecretReferencePolicy
{
    [GeneratedRegex("^secret://[A-Za-z0-9][A-Za-z0-9._/-]{0,239}$", RegexOptions.CultureInvariant)]
    private static partial Regex OpaqueReference();

    public static bool IsValid(string? value) =>
        !string.IsNullOrWhiteSpace(value) && OpaqueReference().IsMatch(value);
}

public sealed record ProviderProfile(
    string Id,
    ProviderKind Kind,
    bool Approved,
    bool Enabled,
    bool Healthy,
    IReadOnlyCollection<string> Capabilities,
    ProviderRiskLevel MaximumRisk,
    decimal EstimatedCost,
    bool IsCodexReviewAuthority,
    ProviderConfigurationDescriptor? Configuration = null);

public sealed record ProviderRouteRequest(
    string TaskId,
    WorkspaceId WorkspaceId,
    ProjectId ProjectId,
    IReadOnlyCollection<string> RequiredCapabilities,
    ProviderRiskLevel Risk,
    decimal Budget,
    bool RequiresCodexReviewAuthority = false);

public sealed record ProviderRoutingRejection(string ProviderId, string Code);
public sealed record ProviderRoutingAudit(
    string TaskId,
    WorkspaceId WorkspaceId,
    ProjectId ProjectId,
    ProviderRiskLevel Risk,
    decimal Budget,
    bool RequiresCodexReviewAuthority,
    IReadOnlyCollection<string> RequiredCapabilities,
    IReadOnlyCollection<ProviderRoutingRejection> Rejections,
    DateTimeOffset DecidedAt);
public sealed record ProviderRoutingDecision(
    bool IsRouted,
    string? ProviderId,
    ProviderKind? ProviderKind,
    string Reason,
    ProviderRoutingAudit Audit);

public interface IProviderRegistry
{
    IReadOnlyCollection<ProviderProfile> List();
}

public interface IProviderRouter
{
    ProviderRoutingDecision Route(ProviderRouteRequest request);
}

public interface IProviderSecretResolver
{
    ValueTask<string> ResolveAsync(ProviderSecretReference reference, CancellationToken ct = default);
}

public sealed record ProviderChatRequest(string TaskId, string Prompt);
public sealed record ProviderChatResult(string Content, string Model, string? ProviderRequestId);
public sealed record ProviderHealthCheckResult(bool IsHealthy, string Code, string Message);

public interface IRemoteProviderAdapter
{
    ProviderKind Kind { get; }
    Task<ProviderChatResult> CompleteAsync(ProviderChatRequest request, CancellationToken ct = default);
    Task<ProviderHealthCheckResult> CheckHealthAsync(CancellationToken ct = default);
}

public interface IProviderConnectionTester
{
    Task<ProviderHealthCheckResult> TestAsync(string providerId, CancellationToken ct = default);
}
