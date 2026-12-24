using Microsoft.Extensions.Options;

namespace GitHubInformer.Core;

/// <summary>
/// Runs a Harvest: captures the current signals of every Watched Repo and stores them as the latest Snapshot.
/// </summary>
public sealed class Harvester
{
    private readonly IGitHubDataSource _gitHub;
    private readonly ISnapshotStore _store;
    private readonly IOptions<SharedSettings> _settings;
    private readonly TimeProvider _clock;

    /// <summary>Initializes a new instance of the <see cref="Harvester"/> class.</summary>
    /// <param name="gitHub">Where the signals come from.</param>
    /// <param name="store">Where the Snapshot goes.</param>
    /// <param name="settings">The shared settings naming the Watched Repos.</param>
    /// <param name="clock">The clock stamping the Harvest.</param>
    public Harvester(IGitHubDataSource gitHub, ISnapshotStore store, IOptions<SharedSettings> settings, TimeProvider clock)
    {
        _gitHub = gitHub;
        _store = store;
        _settings = settings;
        _clock = clock;
    }

    /// <summary>
    /// Harvests every Watched Repo, one at a time, and stores the result: its open items, and the items closed since the
    /// retention start as Activity. A repo whose Harvest fails is recorded with its error and keeps its last good data.
    /// Once stored, a successful Harvest (<see cref="HarvestResult.Succeeded"/>) purges Daily Counts and Activity older than <c>HistoryRetentionDays</c>.
    /// </summary>
    /// <param name="cancellationToken">Cancels the Harvest.</param>
    /// <returns>The stored Harvest.</returns>
    public async Task<HarvestResult> HarvestAsync(CancellationToken cancellationToken)
    {
        var harvestedAt = _clock.GetUtcNow();
        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(harvestedAt, _clock.LocalTimeZone).DateTime);
        var firstKeptDay = _settings.Value.FirstKeptDay(harvestedAt, _clock.LocalTimeZone);
        var retentionStart = _settings.Value.RetentionStart(harvestedAt, _clock.LocalTimeZone);
        var known = (await _store.GetActivityAsync(retentionStart, cancellationToken).ConfigureAwait(false)).Items
            .ToLookup(a => a.Repo.Name, StringComparer.OrdinalIgnoreCase);
        var repos = new List<RepoHarvest>();
        foreach (var name in _settings.Value.GitHub.WatchedRepos)
        {
            repos.Add(await HarvestRepoAsync(new WatchedRepo(name), retentionStart, [.. known[name]], cancellationToken).ConfigureAwait(false));
        }

        var harvest = new HarvestResult(harvestedAt, day, repos) { RateLimitRemaining = _gitHub.RateLimitRemaining };
        await _store.SaveHarvestAsync(harvest, cancellationToken).ConfigureAwait(false);
        if (harvest.Succeeded)
        {
            await _store.PurgeDailyCountsBeforeAsync(firstKeptDay, cancellationToken).ConfigureAwait(false);
            await _store.PurgeActivityBeforeAsync(retentionStart, cancellationToken).ConfigureAwait(false);
        }

        return harvest;
    }

    private async Task<RepoHarvest> HarvestRepoAsync(WatchedRepo repo, DateTimeOffset retentionStart, IReadOnlyList<Activity> known, CancellationToken cancellationToken)
    {
        try
        {
            var signals = await _gitHub.FetchSignalsAsync(repo, cancellationToken).ConfigureAwait(false);
            var activity = await _gitHub.FetchActivityAsync(repo, new ActivityFetch(retentionStart, signals) { Known = known }, cancellationToken).ConfigureAwait(false);
            var prAuthors = _settings.Value.GitHub.PrAuthors;
            return new RepoHarvest(repo, signals with
            {
                OpenPrs = [.. signals.OpenPrs.Select(p => p with { Group = prAuthors.Classify(p.Author, p.AuthorIsBot) })],
                Activity = [.. activity.Select(a => a.Signal == Signal.OpenPrs ? a with { Level = prAuthors.Classify(a.Author, a.AuthorIsBot).ToString() } : a)],
            });
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // Any failure (permission, missing repo, timeout, rate limit, unexpected response) fails this repo only.
            return new RepoHarvest(repo, null, ex.Message);
        }
    }
}
