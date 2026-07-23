namespace Brain.Application.Providers;

/// <summary>Portal-facing shape. It deliberately has no secret or secret reference field.</summary>
public sealed record ProviderSafeConfiguration(
    string Id,
    string Label,
    bool Enabled,
    bool Configured,
    string? Model,
    string? Endpoint,
    bool IsDefault,
    string Status,
    string? Message,
    DateTimeOffset? HeartbeatAt = null);

/// <summary>Incoming provider configuration. SecretReference is accepted only as an opaque server-store reference.</summary>
public sealed record ProviderSafeConfigurationUpdate(
    string? Id,
    bool? Enabled,
    string? Model,
    string? Endpoint,
    bool? IsDefault,
    string? SecretReference = null);

public sealed record ProviderSettingsUpdateResult(bool IsSuccess, ProviderSafeConfiguration? Provider, string? Code, string? Message)
{
    public static ProviderSettingsUpdateResult Success(ProviderSafeConfiguration provider) => new(true, provider, null, null);
    public static ProviderSettingsUpdateResult Failure(string code, string message) => new(false, null, code, message);
}

public interface IProviderSettingsStore
{
    Task InitializeAsync(CancellationToken ct = default);
    Task<IReadOnlyCollection<ProviderSafeConfiguration>> ListAsync(CancellationToken ct = default);
    Task<ProviderSettingsUpdateResult> UpdateAsync(ProviderSafeConfigurationUpdate update, CancellationToken ct = default);
    Task<ProviderSecretReference?> TryGetSecretReferenceAsync(string providerId, CancellationToken ct = default);
    Task<ProviderSafeConfiguration> RecordHealthAsync(string providerId, ProviderHealthCheckResult health, CancellationToken ct = default);
}

public interface IProviderSecretVault
{
    Task InitializeAsync(CancellationToken ct = default);
    Task<ProviderSecretReference> StoreAsync(string providerId, string secret, CancellationToken ct = default);
    ValueTask<string> ResolveAsync(ProviderSecretReference reference, CancellationToken ct = default);
}

public sealed record ProviderConnectionUpdate(
    string? Model,
    string? Endpoint,
    string? ApiKey,
    bool? Enabled = true,
    bool? IsDefault = null);

public sealed record ProviderSettingsDefault(
    string Id,
    string Label,
    bool Enabled,
    bool Configured,
    string Model,
    string? Endpoint,
    bool IsDefault,
    string Status,
    string? Message);

public static class ProviderSettingsDefaults
{
    public static IReadOnlyCollection<ProviderSettingsDefault> Create() =>
    [
        new("codex-local", "Codex Local", true, true, "codex", null, true, "ready", "Local Codex runner."),
        new("antigravity-cli", "Antigravity CLI", true, true, "antigravity", null, false, "ready", "Local Antigravity runner."),
        new("groq", "Groq API", false, false, "llama-3.3-70b-versatile", "https://api.groq.com/openai/v1", false, "not_configured", null),
        new("gemini", "Gemini API", false, false, "gemini-2.5-flash", "https://generativelanguage.googleapis.com/v1beta", false, "not_configured", null),
        new("claude", "Claude API", false, false, "claude-sonnet-4-20250514", "https://api.anthropic.com/v1", false, "not_configured", null)
    ];
}

/// <summary>Non-durable implementation retained for isolated endpoint tests; runtime composition uses PostgreSQL.</summary>
public sealed class ProviderSettingsStore : IProviderSettingsStore
{
    private readonly Dictionary<string, Entry> _items = ProviderSettingsDefaults.Create()
        .ToDictionary(item => item.Id, item => new Entry(item.Id, item.Label, item.Enabled, item.Configured, item.Model, item.Endpoint, item.IsDefault, null, item.Status, item.Message), StringComparer.OrdinalIgnoreCase);

    public Task InitializeAsync(CancellationToken ct = default) => Task.CompletedTask;
    public Task<IReadOnlyCollection<ProviderSafeConfiguration>> ListAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyCollection<ProviderSafeConfiguration>>(_items.Values.Select(ToSafe).ToArray());

    public Task<ProviderSettingsUpdateResult> UpdateAsync(ProviderSafeConfigurationUpdate update, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(update.Id)) return Task.FromResult(ProviderSettingsUpdateResult.Failure("provider_id_required", "Provider id is required."));
        if (!_items.TryGetValue(update.Id.Trim(), out var current)) return Task.FromResult(ProviderSettingsUpdateResult.Failure("provider_not_found", "Provider was not found."));
        if (update.SecretReference is not null && !ProviderSecretReferencePolicy.IsValid(update.SecretReference)) return Task.FromResult(ProviderSettingsUpdateResult.Failure("secret_reference_invalid", "Provider secret must be an opaque secret-store reference."));
        var model = update.Model is null ? current.Model : update.Model.Trim();
        var endpoint = update.Endpoint is null ? current.Endpoint : update.Endpoint.Trim();
        if (string.IsNullOrWhiteSpace(model) || model.Length > 200 || model.Any(char.IsWhiteSpace)) return Task.FromResult(ProviderSettingsUpdateResult.Failure("model_invalid", "Provider model is required and cannot contain whitespace."));
        if (IsRemote(current.Id) && (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))) return Task.FromResult(ProviderSettingsUpdateResult.Failure("endpoint_invalid", "Provider endpoint must be an absolute HTTPS URL without credentials, query, or fragment."));
        if (update.IsDefault == true) foreach (var key in _items.Keys.ToArray()) _items[key] = _items[key] with { IsDefault = false };
        var next = current with { Enabled = update.Enabled ?? current.Enabled, Model = model, Endpoint = endpoint, IsDefault = update.IsDefault ?? current.IsDefault, SecretReference = update.SecretReference is null ? current.SecretReference : new ProviderSecretReference(update.SecretReference), Configured = current.Configured || update.SecretReference is not null };
        next = next with { Status = !IsRemote(next.Id) || next.Configured ? "ready" : "not_configured" };
        _items[next.Id] = next;
        return Task.FromResult(ProviderSettingsUpdateResult.Success(ToSafe(next)));
    }

    public Task<ProviderSecretReference?> TryGetSecretReferenceAsync(string providerId, CancellationToken ct = default) =>
        Task.FromResult(_items.TryGetValue(providerId, out var provider) ? provider.SecretReference : null);

    public Task<ProviderSafeConfiguration> RecordHealthAsync(string providerId, ProviderHealthCheckResult health, CancellationToken ct = default)
    {
        var current = _items.TryGetValue(providerId, out var provider) ? provider : throw new KeyNotFoundException("provider_not_found");
        var next = current with { Status = health.IsHealthy ? "ready" : "error", Message = health.Message };
        _items[providerId] = next;
        return Task.FromResult(ToSafe(next));
    }

    private static bool IsRemote(string id) => id is "groq" or "gemini" or "claude";
    private static ProviderSafeConfiguration ToSafe(Entry item) => new(item.Id, item.Label, item.Enabled, item.Configured, item.Model, item.Endpoint, item.IsDefault, item.Status, item.Message);
    private sealed record Entry(string Id, string Label, bool Enabled, bool Configured, string Model, string? Endpoint, bool IsDefault, ProviderSecretReference? SecretReference, string Status, string? Message);
}
