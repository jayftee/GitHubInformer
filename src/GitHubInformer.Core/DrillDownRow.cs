namespace GitHubInformer.Core;

/// <summary>One Watched Repo's row in the drill-down's counts-by-repo table.</summary>
/// <param name="Repo">The Watched Repo.</param>
/// <param name="State">Whether its data is current, stale, or not there yet.</param>
/// <param name="LastHarvestedAt">When it was last harvested successfully, or <see langword="null"/> for No data yet.</param>
/// <param name="Counts">The count per level, in <see cref="Signal.Levels"/> order; empty for No data yet or Not enabled.</param>
public sealed record DrillDownRow(WatchedRepo Repo, RepoState State, DateTimeOffset? LastHarvestedAt, IReadOnlyList<int> Counts)
{
    /// <summary>Gets the total across every level.</summary>
    public int Total => Counts.Sum();

    /// <summary>Gets a value indicating whether the family is Not enabled on the repo: no counts, spelled out instead of zeros.</summary>
    public bool NotEnabled { get; init; }

    /// <summary>Gets the repo's latest failed Harvest when it has not succeeded since.</summary>
    public RepoFailure? Failure { get; init; }
}
