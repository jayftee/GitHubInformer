namespace GitHubInformer.Core;

/// <summary>
/// The latest Snapshot as counts per Watched Repo per family and level, with totals and freshness: the read model the Cli prints.
/// </summary>
/// <param name="LastHarvestedAt">When the last Harvest ran, or <see langword="null"/> before the first one.</param>
/// <param name="IsStale">Whether the data may be out of date: no Harvest yet, or the last one is older than <see cref="SharedSettings.StaleWarningAfterMinutes"/>.</param>
/// <param name="Totals">The counts summed over every Watched Repo that has data.</param>
/// <param name="Repos">One entry per Watched Repo, in configuration order.</param>
public sealed record SnapshotCounts(DateTimeOffset? LastHarvestedAt, bool IsStale, IReadOnlyList<SignalCount> Totals, IReadOnlyList<RepoCounts> Repos)
{
    // In Signal.All order, so "Enabled in" lists families as the heatmap does.
    private static readonly string[] _alertFamilies = [CountFamily.Malware, CountFamily.SecretScanning, CountFamily.Dependabot, CountFamily.CodeQuality];

    /// <summary>Gets, per Alert Family, on how many Watched Repos with data it is enabled.</summary>
    public IReadOnlyList<FamilyCoverage> Coverage { get; init; } = [];

    /// <summary>Gets the Watched Repos with No data yet, in configuration order.</summary>
    public IReadOnlyList<RepoCounts> NoDataYet => [.. Repos.Where(r => r.State == RepoState.NoDataYet)];

    /// <summary>Gets the Watched Repos whose counts are stale (their last good data), in configuration order.</summary>
    public IReadOnlyList<RepoCounts> Stale => [.. Repos.Where(r => r.State == RepoState.Stale)];

    /// <summary>Sums a Signal's open items over the Watched Repos with data.</summary>
    /// <param name="signal">The Signal.</param>
    /// <returns>The total, or <see langword="null"/> for an Alert Family enabled on none of the Watched Repos with data.</returns>
    public int? OpenTotal(Signal signal)
    {
        ArgumentNullException.ThrowIfNull(signal);
        var coverage = Coverage.FirstOrDefault(c => c.Family == signal.CountFamily);
        return coverage is { Of: > 0, Enabled: 0 }
            ? null
            : Totals.Where(c => c.Family == signal.CountFamily).Sum(c => c.Count);
    }

    /// <summary>Counts the latest Snapshot for the configured Watched Repos.</summary>
    /// <param name="snapshot">The latest Snapshot.</param>
    /// <param name="settings">The shared settings: Watched Repos and stale threshold.</param>
    /// <param name="now">The current time, to judge staleness.</param>
    /// <param name="filter">Narrows the Watched Repos counted; all of them when omitted.</param>
    /// <returns>The counts.</returns>
    public static SnapshotCounts From(Snapshot snapshot, SharedSettings settings, DateTimeOffset now, RepoFilter? filter = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(settings);

        var stored = snapshot.Repos.ToDictionary(r => r.Repo.Name, StringComparer.OrdinalIgnoreCase);
        var repos = settings.GitHub.WatchedRepos
            .Where(name => filter is null || filter.Includes(new WatchedRepo(name)))
            .Select(name =>
            {
                var failure = snapshot.Failures.GetValueOrDefault(name);
                return stored.TryGetValue(name, out var repo)
                    ? new RepoCounts(
                        repo.Repo,
                        failure is not null || repo.LastHarvestedAt < snapshot.LastHarvestedAt ? RepoState.Stale : RepoState.Current,
                        repo.LastHarvestedAt,
                        repo.Counts) { NotEnabledFamilies = repo.NotEnabledFamilies, Failure = failure }
                    : new RepoCounts(new WatchedRepo(name), RepoState.NoDataYet, null, []) { Failure = failure };
            })
            .ToList();

        var totals = repos
            .SelectMany(r => r.Counts)
            .GroupBy(c => (c.Family, c.Level))
            .Select(g => new SignalCount(g.Key.Family, g.Key.Level, g.Sum(c => c.Count)))
            .ToList();

        var isStale = snapshot.IsStale(now, settings.StaleWarningAfterMinutes);

        var withData = repos.Where(r => r.State != RepoState.NoDataYet).ToList();
        var coverage = _alertFamilies
            .Select(family => new FamilyCoverage(family, withData.Count(r => !r.NotEnabledFamilies.Contains(family, StringComparer.Ordinal)), withData.Count))
            .ToList();

        return new SnapshotCounts(snapshot.LastHarvestedAt, isStale, totals, repos) { Coverage = coverage };
    }
}
