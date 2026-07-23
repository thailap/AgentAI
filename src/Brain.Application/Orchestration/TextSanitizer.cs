using System.Text;

namespace Brain.Application.Orchestration;

public static class TextSanitizer
{
    public static string? RepairMojibake(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return value;
        if (!LooksCorrupted(value)) return value;

        try
        {
            var bytes = Encoding.GetEncoding(28591).GetBytes(value);
            var repaired = Encoding.UTF8.GetString(bytes);
            return string.IsNullOrWhiteSpace(repaired) || ContainsReplacementCharacter(repaired) ? value : repaired;
        }
        catch
        {
            return value;
        }
    }

    private static bool LooksCorrupted(string value)
        => value.Contains("Ã", StringComparison.Ordinal)
        || value.Contains("à", StringComparison.Ordinal)
        || value.Contains("á", StringComparison.Ordinal)
        || value.Contains("â", StringComparison.Ordinal)
        || value.Contains("ä", StringComparison.Ordinal)
        || value.Contains("Å", StringComparison.Ordinal)
        || value.Contains("ã", StringComparison.Ordinal)
        || value.Contains("ç", StringComparison.Ordinal)
        || value.Contains("ì", StringComparison.Ordinal)
        || value.Contains("œ", StringComparison.Ordinal);

    private static bool ContainsReplacementCharacter(string value) => value.Contains('\uFFFD');
}
