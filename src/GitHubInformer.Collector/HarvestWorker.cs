using GitHubInformer.Core;
using Microsoft.Extensions.Options;

namespace GitHubInformer.Collector;

/// <summary>
/// Runs a Harvest at start-up and then every <c>HarvestIntervalMinutes</c>.
/// </summary>
public sealed partial class HarvestWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IOptions<SharedSettings> _settings;
    private readonly TimeProvider _clock;
    private readonly ILogger<HarvestWorker> _logger;

    /// <summary>Initializes a new instance of the <see cref="HarvestWorker"/> class.</summary>
    /// <param name="scopes">Creates one scope (and one <see cref="Harvester"/>) per Harvest.</param>
    /// <param name="settings">The shared settings giving the interval.</param>
    /// <param name="clock">The clock driving the interval.</param>
    /// <param name="logger">The logger.</param>
    public HarvestWorker(IServiceScopeFactory scopes, IOptions<SharedSettings> settings, TimeProvider clock, ILogger<HarvestWorker> logger)
    {
        _scopes = scopes;
        _settings = settings;
        _clock = clock;
        _logger = logger;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(_settings.Value.HarvestIntervalMinutes), _clock);
        do
        {
            await HarvestOnceAsync(stoppingToken).ConfigureAwait(false);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Harvest of {RepoCount} Watched Repos stored: {SucceededCount} succeeded, {FailedCount} failed, {OpenPrTotal} Open PRs; GitHub rate limit remaining: {RateLimitRemaining}.")]
    private static partial void LogHarvestStored(ILogger logger, int repoCount, int succeededCount, int failedCount, int openPrTotal, int? rateLimitRemaining);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Harvest of {Repo} failed; it keeps its last good data, marked stale: {Error}")]
    private static partial void LogRepoFailed(ILogger logger, string repo, string error);

    [LoggerMessage(Level = LogLevel.Error, Message = "Harvest failed for every Watched Repo; nothing was updated or purged.")]
    private static partial void LogEveryRepoFailed(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Harvest failed; the previous Snapshot is kept.")]
    private static partial void LogHarvestFailed(ILogger logger, Exception exception);

    private async Task HarvestOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            var scope = _scopes.CreateAsyncScope();
            await using (scope.ConfigureAwait(false))
            {
                var harvest = await scope.ServiceProvider.GetRequiredService<Harvester>().HarvestAsync(stoppingToken).ConfigureAwait(false);
                foreach (var failed in harvest.Repos.Where(r => !r.Succeeded))
                {
                    LogRepoFailed(_logger, failed.Repo.Name, failed.Error ?? string.Empty);
                }

                if (!harvest.Succeeded)
                {
                    LogEveryRepoFailed(_logger);
                }

                var succeededCount = harvest.Repos.Count(r => r.Succeeded);
                var openPrTotal = harvest.Repos.Sum(r => r.Signals?.OpenPrs.Count ?? 0);
                LogHarvestStored(_logger, harvest.Repos.Count, succeededCount, harvest.Repos.Count - succeededCount, openPrTotal, harvest.RateLimitRemaining);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
#pragma warning disable CA1031 // A failed Harvest must not stop the Collector; the next interval retries.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogHarvestFailed(_logger, ex);
        }
    }
}
