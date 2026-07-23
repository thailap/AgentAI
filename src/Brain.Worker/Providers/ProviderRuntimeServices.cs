using Brain.Application.Providers;
using Microsoft.Extensions.Configuration;

namespace Brain.Worker.Providers;

/// <summary>Resolves a strictly opaque provider reference from server configuration or environment only.</summary>
public sealed class EnvironmentProviderSecretResolver(IConfiguration configuration, IProviderSecretVault vault) : IProviderSecretResolver
{
    public async ValueTask<string> ResolveAsync(ProviderSecretReference reference, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (!ProviderSecretReferencePolicy.IsValid(reference.Value))
            throw new InvalidOperationException("secret_reference_invalid");

        var name = reference.Value["secret://".Length..];
        var configured = configuration[$"ProviderSecrets:{name.Replace('/', ':')}"];
        var environmentName = "BRAIN_PROVIDER_SECRET_" + name
            .Replace('/', '_')
            .Replace('-', '_')
            .Replace('.', '_')
            .ToUpperInvariant();
        var value = configured ?? Environment.GetEnvironmentVariable(environmentName);
        if (!string.IsNullOrWhiteSpace(value)) return value;
        if (reference.Value.StartsWith("secret://vault/", StringComparison.Ordinal))
            return await vault.ResolveAsync(reference, ct);
        throw new InvalidOperationException("secret_unavailable");
    }
}

/// <summary>Maps the safe portal setting to the concrete Groq/Gemini HTTP adapter without exposing its secret reference.</summary>
public sealed class RemoteProviderConnectionTester(
    IHttpClientFactory httpClients,
    IProviderSecretResolver secrets,
    IProviderSettingsStore settings) : IProviderConnectionTester
{
    public async Task<ProviderHealthCheckResult> TestAsync(string providerId, CancellationToken ct = default)
    {
        // Local providers are backed by their runner (Codex/Antigravity CLI),
        // not by an API secret. Check them before resolving remote secrets.
        if (providerId.Equals("codex-local", StringComparison.OrdinalIgnoreCase)
            || providerId.Equals("antigravity-cli", StringComparison.OrdinalIgnoreCase))
            return new ProviderHealthCheckResult(true, "healthy", "Local provider is configured by its runner.");

        var reference = await settings.TryGetSecretReferenceAsync(providerId, ct);
        if (reference is null)
            return new ProviderHealthCheckResult(false, "not_configured", "Provider secret is not configured.");

        var setting = (await settings.ListAsync(ct)).FirstOrDefault(candidate => string.Equals(candidate.Id, providerId, StringComparison.OrdinalIgnoreCase));
        if (setting is null || string.IsNullOrWhiteSpace(setting.Endpoint) || string.IsNullOrWhiteSpace(setting.Model))
            return new ProviderHealthCheckResult(false, "not_configured", "Provider configuration is incomplete.");

        return await (providerId.ToLowerInvariant() switch
        {
            "groq" => new GroqProviderAdapter(httpClients.CreateClient("provider-remote"), secrets,
                new ProviderEndpointConfiguration(ProviderKind.GroqApi, setting.Endpoint, setting.Model, reference)).CheckHealthAsync(ct),
            "gemini" => new GeminiProviderAdapter(httpClients.CreateClient("provider-remote"), secrets,
                new ProviderEndpointConfiguration(ProviderKind.GeminiApi, setting.Endpoint, setting.Model, reference)).CheckHealthAsync(ct),
            "claude" => Task.FromResult(new ProviderHealthCheckResult(false, "not_supported", "Claude connection testing is not available yet.")),
            _ => Task.FromResult(new ProviderHealthCheckResult(false, "provider_not_found", "Provider was not found."))
        });
    }
}
