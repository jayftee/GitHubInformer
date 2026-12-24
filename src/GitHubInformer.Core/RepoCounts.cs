namespace GitHubInformer.Core;

/// <summary>
/// One Watched Repo's counts in the latest Snapshot, with how current they are.
/// </summary>
/// <param name="Repo">The Watched Repo.</param>
/// <param name="State">Whether its counts are current, stale or missing.</param>
/// <param name="LastHarvestedAt">When it was last harvested, or <see langword="null"/> when it has No data yet.</param>
/// <param name="Counts">Its counts per family and level; empty when it has No data yet.</param>
public sealed record RepoCounts(WatchedRepo Repo, RepoState State, DateTimeOffset? LastHarvestedAt, IReadOnlyList<SignalCount> Counts)
{
    /// <summary>Gets the Alert Families (<see cref="CountFamily"/> names) that are Not enabled on the repo; they have no counts and show as "—".</summary>
    public IReadOnlyList<string> NotEnabledFamilies { get; init; } = [];

    /// <summary>Gets the repo's latest failed Harvest when it has not succeeded since: the error behind a Stale or No data yet state.</summary>
    public RepoFailure? Failure { get; init; }
}
