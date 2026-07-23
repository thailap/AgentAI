namespace Brain.Infrastructure.Persistence;

/// <summary>Durable provider metadata. SecretValue does not exist by design; SecretReference is opaque only.</summary>
public sealed class ProviderSettingRecord
{
    public string Id { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public bool Enabled { get; set; }
    public bool Configured { get; set; }
    public string Model { get; set; } = string.Empty;
    public string? Endpoint { get; set; }
    public bool IsDefault { get; set; }
    public string? SecretReference { get; set; }
    public string Status { get; set; } = "not_configured";
    public string? Message { get; set; }
}
