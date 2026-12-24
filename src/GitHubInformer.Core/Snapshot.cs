namespace GitHubInformer.Core;

/// <summary>
/// The state of every signal across the Watched Repos as of the last Harvest.
/// </summary>
/// <param name="LastHarvestedAt">When the last successful Harvest (at least one Watched Repo harvested) ran, or <see langword="null"/> before the first one.</param>
/// <param name="Repos">The stored state per Watched Repo that has had a successful Harvest.</param>
public sealed record Snapshot(DateTimeOffset? LastHarvestedAt, IReadOnlyList<RepoSnapshot> Repos)
{
    /// <summary>Gets each Watched Repo's latest failed Harvest, by repo name, for repos that have not succeeded since.</summary>
    public IReadOnlyDictionary<string, RepoFailure> Failures { get; init; } = new Dictionary<string, RepoFailure>();

    /// <summary>Gets the <c>X-RateLimit-Remaining</c> GitHub reported during the last Harvest, or <see langword="null"/> if unknown.</summary>
    public int? RateLimitRemaining { get; init; }

    /// <summary>Counts a Signal's open items at every Level across all Watched Repos: its tally card's number.</summary>
    /// <param name="signal">The Signal.</param>
    /// <returns>The count, e.g. Critical, High, Medium and Low Dependabot Alerts for the "Vulnerability" tile.</returns>
    public int Total(Signal signal)
    {
        ArgumentNullException.ThrowIfNull(signal);
        return Repos.Sum(r => r.Counts.Where(c => c.Family == signal.CountFamily).Sum(c => c.Count));
    }

    /// <summary>Counts a Signal's open items at one Level across all Watched Repos.</summary>
    /// <param name="signal">The Signal.</param>
    /// <param name="level">One of its Levels.</param>
    /// <returns>The count.</returns>
    public int LevelTotal(Signal signal, string level)
    {
        ArgumentNullException.ThrowIfNull(signal);
        return Repos.Sum(r => r.Counts.Where(c => c.Family == signal.CountFamily && c.Level == level).Sum(c => c.Count));
    }

    /// <summary>Lists a Signal's count at every Level, as a tally card's breakdown line, e.g. <c>Critical 0 · High 12 · Medium 3 · Low 1</c>.</summary>
    /// <param name="signal">The Signal.</param>
    /// <returns>Each Level's display name and count, separated by " · ".</returns>
    public string Breakdown(Signal signal)
    {
        ArgumentNullException.ThrowIfNull(signal);
        return string.Join(" · ", signal.Levels.Select(l => FormattableString.Invariant($"{signal.LevelLabel(l)} {LevelTotal(signal, l)}")));
    }

    /// <summary>Counts the open Dependabot Alerts of one Severity across all Watched Repos.</summary>
    /// <param name="severity">The Severity.</param>
    /// <returns>The count.</returns>
    public int DependabotCount(Severity severity) => Repos.Sum(r => r.DependabotCount(severity));

    /// <summary>Counts the open Code Quality Alerts of one Level across all Watched Repos.</summary>
    /// <param name="level">The Level.</param>
    /// <returns>The count.</returns>
    public int CodeQualityCount(CodeQualityLevel level) => Repos.Sum(r => r.CodeQualityCount(level));

    /// <summary>Whether the data may be out of date: no successful Harvest yet, or the last one is older than the stale threshold.</summary>
    /// <param name="now">The current time.</param>
    /// <param name="staleWarningAfterMinutes">The threshold, <see cref="SharedSettings.StaleWarningAfterMinutes"/>.</param>
    /// <returns><see langword="true"/> when readers should warn "data may be out of date" and <c>/health/ready</c> should fail.</returns>
    public bool IsStale(DateTimeOffset now, int staleWarningAfterMinutes) =>
        LastHarvestedAt is not { } last || now - last > TimeSpan.FromMinutes(staleWarningAfterMinutes);

    /// <summary>Narrows the Snapshot to the repos a filter keeps.</summary>
    /// <param name="filter">The repo filter.</param>
    /// <returns>The narrowed Snapshot, with the same last-harvested time.</returns>
    public Snapshot For(RepoFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        return filter.IsAll ? this : this with { Repos = [.. Repos.Where(r => filter.Includes(r.Repo))] };
    }
}
