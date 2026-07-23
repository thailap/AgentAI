namespace Brain.Application.Evolution;

public static class AstraMarketItemForge
{
    public static EvolutionItem? CreateItem(IReadOnlyCollection<ResearchSignal> signals)
    {
        var valid = signals
            .Where(x => Uri.TryCreate(x.Url, UriKind.Absolute, out var uri) && uri.Scheme is "https")
            .GroupBy(x => x.Source, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.OrderByDescending(signal => Score(signal)).First())
            .ToArray();
        if (valid.Length == 0 || (!valid.Any(x => x.Official) && valid.Length < 2)) return null;

        var score = valid.Average(Score);
        if (score < .70) return null;
        var lead = valid.OrderByDescending(Score).First();
        var text = string.Join(' ', valid.Select(x => x.Title)).ToLowerInvariant();
        var skill = text.Contains("security") || text.Contains("cve") ? "review"
            : text.Contains("code") || text.Contains("compiler") ? "code"
            : text.Contains("image") || text.Contains("vision") ? "image"
            : "browser";
        var name = skill switch
        {
            "review" => "Market Sentinel Shield",
            "code" => "Repository Byte Gauntlet",
            "image" => "Prism Vision Lens",
            _ => "Trend Scout Drone",
        };
        var rarity = score >= .90 ? "legendary" : score >= .82 ? "epic" : "rare";
        return new EvolutionItem(
            $"market-{skill}-{Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(lead.Url)))[..12].ToLowerInvariant()}",
            name, skill, rarity, Math.Round(score, 3), "equipped", lead.Url,
            $"Tạo từ {valid.Length} nguồn; market score {score:P0}.", DateTimeOffset.UtcNow);
    }

    private static double Score(ResearchSignal signal) => Math.Clamp(
        signal.Relevance * .35 + signal.Confidence * .30 + signal.Growth * .20 + (signal.Official ? .15 : .05), 0, 1);
}
