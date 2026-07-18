namespace Brain.Application.Knowledge;

public sealed record DocumentImportPolicy(IReadOnlySet<string> AllowedContentTypes, long MaxBytes)
{
    public static DocumentImportPolicy Default { get; } = new(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "text/plain", "text/markdown", "application/pdf", "application/json" }, 10 * 1024 * 1024);
    public (bool Allowed, string? Code) Validate(string contentType, string extension, long size)
    {
        if (size < 0 || size > MaxBytes) return (false, "size_not_allowed");
        if (!AllowedContentTypes.Contains(contentType)) return (false, "content_type_not_allowed");
        var allowedExt = new[] { ".txt", ".md", ".pdf", ".json" };
        if (!allowedExt.Contains(extension, StringComparer.OrdinalIgnoreCase)) return (false, "extension_not_allowed");
        return (true, null);
    }
    public static string Redact(string content) => System.Text.RegularExpressions.Regex.Replace(content, @"(?i)(api[_-]?key|password|secret|token)\s*[:=]\s*[^\s;]+", "$1=[REDACTED]");
}
