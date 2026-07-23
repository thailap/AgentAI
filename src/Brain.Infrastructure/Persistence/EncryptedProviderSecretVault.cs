using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Brain.Application.Providers;
using Npgsql;

namespace Brain.Infrastructure.Persistence;

public sealed partial class EncryptedProviderSecretVault(string connectionString, string keyPath) : IProviderSecretVault
{
    private byte[]? _key;

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        _key = await LoadOrCreateKeyAsync(ct);
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("""
            CREATE TABLE IF NOT EXISTS provider_secret_vault (
                "Reference" character varying(256) PRIMARY KEY,
                "Ciphertext" bytea NOT NULL,
                "Nonce" bytea NOT NULL,
                "Tag" bytea NOT NULL,
                "UpdatedAt" timestamp with time zone NOT NULL
            );
            """, connection);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<ProviderSecretReference> StoreAsync(string providerId, string secret, CancellationToken ct = default)
    {
        if (!ProviderId().IsMatch(providerId)) throw new ArgumentException("provider_id_invalid", nameof(providerId));
        if (string.IsNullOrWhiteSpace(secret) || secret.Length > 8192) throw new ArgumentException("provider_secret_invalid", nameof(secret));
        var reference = $"secret://vault/providers/{providerId.ToLowerInvariant()}";
        var (ciphertext, nonce, tag) = ProviderSecretProtector.Encrypt(secret, Key());
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("""
            INSERT INTO provider_secret_vault ("Reference", "Ciphertext", "Nonce", "Tag", "UpdatedAt")
            VALUES ($1, $2, $3, $4, NOW())
            ON CONFLICT ("Reference") DO UPDATE SET
              "Ciphertext" = EXCLUDED."Ciphertext", "Nonce" = EXCLUDED."Nonce",
              "Tag" = EXCLUDED."Tag", "UpdatedAt" = EXCLUDED."UpdatedAt";
            """, connection);
        command.Parameters.AddWithValue(reference);
        command.Parameters.AddWithValue(ciphertext);
        command.Parameters.AddWithValue(nonce);
        command.Parameters.AddWithValue(tag);
        await command.ExecuteNonQueryAsync(ct);
        return new ProviderSecretReference(reference);
    }

    public async ValueTask<string> ResolveAsync(ProviderSecretReference reference, CancellationToken ct = default)
    {
        if (!ProviderSecretReferencePolicy.IsValid(reference.Value) || !reference.Value.StartsWith("secret://vault/", StringComparison.Ordinal))
            throw new InvalidOperationException("secret_reference_invalid");
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("SELECT \"Ciphertext\", \"Nonce\", \"Tag\" FROM provider_secret_vault WHERE \"Reference\" = $1", connection);
        command.Parameters.AddWithValue(reference.Value);
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) throw new InvalidOperationException("secret_unavailable");
        return ProviderSecretProtector.Decrypt((byte[])reader[0], (byte[])reader[1], (byte[])reader[2], Key());
    }

    private byte[] Key() => _key ?? throw new InvalidOperationException("provider_secret_vault_not_initialized");

    private async Task<byte[]> LoadOrCreateKeyAsync(CancellationToken ct)
    {
        var fullPath = Path.GetFullPath(keyPath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        if (File.Exists(fullPath))
        {
            var existing = await File.ReadAllBytesAsync(fullPath, ct);
            if (existing.Length != 32) throw new InvalidOperationException("provider_secret_vault_key_invalid");
            return existing;
        }
        var created = RandomNumberGenerator.GetBytes(32);
        try
        {
            await using var stream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await stream.WriteAsync(created, ct);
            return created;
        }
        catch (IOException) when (File.Exists(fullPath))
        {
            return await File.ReadAllBytesAsync(fullPath, ct);
        }
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,79}$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex ProviderId();
}

public static class ProviderSecretProtector
{
    public static (byte[] Ciphertext, byte[] Nonce, byte[] Tag) Encrypt(string value, byte[] key)
    {
        var plaintext = System.Text.Encoding.UTF8.GetBytes(value);
        var ciphertext = new byte[plaintext.Length];
        var nonce = RandomNumberGenerator.GetBytes(12);
        var tag = new byte[16];
        using var aes = new AesGcm(key, 16);
        aes.Encrypt(nonce, plaintext, ciphertext, tag);
        CryptographicOperations.ZeroMemory(plaintext);
        return (ciphertext, nonce, tag);
    }

    public static string Decrypt(byte[] ciphertext, byte[] nonce, byte[] tag, byte[] key)
    {
        var plaintext = new byte[ciphertext.Length];
        using var aes = new AesGcm(key, 16);
        aes.Decrypt(nonce, ciphertext, tag, plaintext);
        try { return System.Text.Encoding.UTF8.GetString(plaintext); }
        finally { CryptographicOperations.ZeroMemory(plaintext); }
    }
}
