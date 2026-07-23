using Brain.Application.Providers;
using Microsoft.EntityFrameworkCore;

namespace Brain.Infrastructure.Persistence;

public sealed class PostgresProviderSettingsStore(DbContextOptions<BrainDbContext> options) : IProviderSettingsStore
{
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        await using var db = new BrainDbContext(options);
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS provider_settings (
                "Id" character varying(80) PRIMARY KEY,
                "Label" character varying(200) NOT NULL,
                "Enabled" boolean NOT NULL,
                "Configured" boolean NOT NULL,
                "Model" character varying(200) NOT NULL,
                "Endpoint" character varying(500) NULL,
                "IsDefault" boolean NOT NULL,
                "SecretReference" character varying(256) NULL,
                "Status" character varying(80) NOT NULL,
                "Message" character varying(500) NULL
            );
            """, ct);

        foreach (var item in ProviderSettingsDefaults.Create())
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO provider_settings ("Id", "Label", "Enabled", "Configured", "Model", "Endpoint", "IsDefault", "SecretReference", "Status", "Message")
                VALUES ({item.Id}, {item.Label}, {item.Enabled}, {item.Configured}, {item.Model}, {item.Endpoint}, {item.IsDefault}, {null}, {item.Status}, {item.Message})
                ON CONFLICT ("Id") DO NOTHING;
                """, ct);
        }

        await db.Database.ExecuteSqlRawAsync("""
            UPDATE provider_settings
            SET "Configured" = TRUE,
                "Status" = 'ready'
            WHERE "Id" IN ('codex-local', 'antigravity-cli')
              AND ("Configured" = FALSE OR "Status" = 'not_configured');
            """, ct);
    }

    public async Task<IReadOnlyCollection<ProviderSafeConfiguration>> ListAsync(CancellationToken ct = default)
    {
        await using var db = new BrainDbContext(options);
        return await db.ProviderSettings.AsNoTracking().OrderBy(item => item.Id).Select(item => ToSafe(item)).ToListAsync(ct);
    }

    public async Task<ProviderSettingsUpdateResult> UpdateAsync(ProviderSafeConfigurationUpdate update, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(update.Id)) return ProviderSettingsUpdateResult.Failure("provider_id_required", "Provider id is required.");
        if (update.SecretReference is not null && !ProviderSecretReferencePolicy.IsValid(update.SecretReference))
            return ProviderSettingsUpdateResult.Failure("secret_reference_invalid", "Provider secret must be an opaque secret-store reference.");

        await using var db = new BrainDbContext(options);
        var current = await db.ProviderSettings.SingleOrDefaultAsync(item => item.Id == update.Id.Trim(), ct);
        if (current is null) return ProviderSettingsUpdateResult.Failure("provider_not_found", "Provider was not found.");
        var model = update.Model is null ? current.Model : update.Model.Trim();
        var endpoint = update.Endpoint is null ? current.Endpoint : update.Endpoint.Trim();
        if (string.IsNullOrWhiteSpace(model) || model.Length > 200 || model.Any(char.IsWhiteSpace))
            return ProviderSettingsUpdateResult.Failure("model_invalid", "Provider model is required and cannot contain whitespace.");
        if (IsRemote(current.Id) && (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment)))
            return ProviderSettingsUpdateResult.Failure("endpoint_invalid", "Provider endpoint must be an absolute HTTPS URL without credentials, query, or fragment.");

        if (update.IsDefault == true)
            await db.ProviderSettings.Where(item => item.Id != current.Id && item.IsDefault).ExecuteUpdateAsync(setters => setters.SetProperty(item => item.IsDefault, false), ct);
        current.Enabled = update.Enabled ?? current.Enabled;
        current.Model = model;
        current.Endpoint = endpoint;
        current.IsDefault = update.IsDefault ?? current.IsDefault;
        current.SecretReference = update.SecretReference ?? current.SecretReference;
        current.Configured |= update.SecretReference is not null;
        current.Status = StatusFor(current);
        if (!current.Configured && IsRemote(current.Id)) current.Message = null;
        await db.SaveChangesAsync(ct);
        return ProviderSettingsUpdateResult.Success(ToSafe(current));
    }

    public async Task<ProviderSecretReference?> TryGetSecretReferenceAsync(string providerId, CancellationToken ct = default)
    {
        await using var db = new BrainDbContext(options);
        var value = await db.ProviderSettings.AsNoTracking()
            .Where(item => item.Id == providerId)
            .Select(item => item.SecretReference)
            .SingleOrDefaultAsync(ct);
        return value is not null && ProviderSecretReferencePolicy.IsValid(value) ? new ProviderSecretReference(value) : null;
    }

    public async Task<ProviderSafeConfiguration> RecordHealthAsync(string providerId, ProviderHealthCheckResult health, CancellationToken ct = default)
    {
        await using var db = new BrainDbContext(options);
        var current = await db.ProviderSettings.SingleOrDefaultAsync(item => item.Id == providerId, ct)
            ?? throw new KeyNotFoundException("provider_not_found");
        current.Status = health.IsHealthy ? "ready" : "error";
        current.Message = health.Message;
        await db.SaveChangesAsync(ct);
        return ToSafe(current);
    }

    private static bool IsRemote(string id) => id is "groq" or "gemini" or "claude";
    private static string StatusFor(ProviderSettingRecord provider) => !IsRemote(provider.Id) || provider.Configured ? "ready" : "not_configured";
    private static ProviderSafeConfiguration ToSafe(ProviderSettingRecord item) => new(item.Id, item.Label, item.Enabled, item.Configured, item.Model, item.Endpoint, item.IsDefault, item.Status, item.Message);
}
