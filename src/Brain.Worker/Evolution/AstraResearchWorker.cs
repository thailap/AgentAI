using Brain.Application.Evolution;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Brain.Worker.Evolution;

public sealed class AstraResearchWorker(
    IAstraMarketResearch research,
    IAstraEvolutionStore evolution,
    ILogger<AstraResearchWorker> logger) : BackgroundService
{
    private static readonly string[] Keywords = ["ai agent", "rag", "vue", "asp.net core", "postgresql"];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RunSafelyAsync(stoppingToken);
        using var timer = new PeriodicTimer(TimeSpan.FromHours(6));
        while (await timer.WaitForNextTickAsync(stoppingToken)) await RunSafelyAsync(stoppingToken);
    }

    private async Task RunSafelyAsync(CancellationToken ct)
    {
        try
        {
            var signals = await research.ResearchAsync(Keywords, ct);
            var item = await evolution.SaveResearchAsync(signals, ct);
            logger.LogInformation("Astra research collected {SignalCount} signals; item={Item}", signals.Count, item?.Name ?? "none");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Astra market research failed; the last profile remains active.");
        }
    }
}
