using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Brain.Application.Evolution;

namespace Brain.Infrastructure.Evolution;

public sealed class GitHubAstraMarketResearch(IHttpClientFactory clients) : IAstraMarketResearch
{
    private static readonly string[] DefaultKeywords = ["ai agent", "rag", "vue", "asp.net core", "postgresql"];

    public async Task<IReadOnlyList<ResearchSignal>> ResearchAsync(IReadOnlyCollection<string> keywords, CancellationToken ct = default)
    {
        var client = clients.CreateClient("astra-market");
        var selected = (keywords.Count == 0 ? DefaultKeywords : keywords).Take(5);
        var result = new List<ResearchSignal>();
        foreach (var keyword in selected)
        {
            var query = Uri.EscapeDataString($"{keyword} stars:>500 archived:false");
            using var response = await client.GetAsync($"search/repositories?q={query}&sort=updated&order=desc&per_page=3", ct);
            if (!response.IsSuccessStatusCode) continue;
            var payload = await response.Content.ReadFromJsonAsync<GitHubSearchResponse>(cancellationToken: ct);
            foreach (var repository in payload?.Items ?? [])
            {
                var relevance = keyword.Contains("agent", StringComparison.OrdinalIgnoreCase) ? .92 : .84;
                var adoption = Math.Clamp(Math.Log10(Math.Max(repository.Stars, 1)) / 5d, .3, 1);
                var recency = repository.UpdatedAt > DateTimeOffset.UtcNow.AddDays(-30) ? .9 : .65;
                result.Add(new ResearchSignal($"github:{repository.Owner.Login}", repository.HtmlUrl,
                    $"{keyword}: {repository.FullName}", relevance, adoption, recency, false, DateTimeOffset.UtcNow));
            }
        }
        return result;
    }

    private sealed record GitHubSearchResponse([property: JsonPropertyName("items")] GitHubRepository[] Items);
    private sealed record GitHubRepository(
        [property: JsonPropertyName("full_name")] string FullName,
        [property: JsonPropertyName("html_url")] string HtmlUrl,
        [property: JsonPropertyName("stargazers_count")] int Stars,
        [property: JsonPropertyName("updated_at")] DateTimeOffset UpdatedAt,
        [property: JsonPropertyName("owner")] GitHubOwner Owner);
    private sealed record GitHubOwner([property: JsonPropertyName("login")] string Login);
}
