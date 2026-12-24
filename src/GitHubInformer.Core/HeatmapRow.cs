namespace GitHubInformer.Core;

/// <summary>One Watched Repo's row of the <see cref="Heatmap"/>.</summary>
/// <param name="Repo">The Watched Repo.</param>
/// <param name="Cells">One cell per <see cref="Heatmap.Columns"/> entry, in the same order.</param>
public sealed record HeatmapRow(WatchedRepo Repo, IReadOnlyList<HeatmapCell> Cells)
{
    /// <summary>Gets a value indicating whether the repo's counts are its last good data rather than the last Harvest's.</summary>
    public bool IsStale { get; init; }

    /// <summary>Gets when the repo was last harvested successfully.</summary>
    public DateTimeOffset? LastHarvestedAt { get; init; }

    /// <summary>Gets the repo's latest failed Harvest, when it has not succeeded since.</summary>
    public RepoFailure? Failure { get; init; }

    /// <summary>Builds the link of one of the row's cells: the drill-down narrowed to this repo, the cell's Signal and Levels.</summary>
    /// <param name="query">The current dashboard state; everything but the repo filter, Signal and Levels is kept (e.g. TV mode).</param>
    /// <param name="cell">One of the row's cells.</param>
    /// <returns>The drill-down link, relative to the app base.</returns>
    public string Href(DashboardQuery query, HeatmapCell cell)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(cell);
        return (query with { Repos = RepoFilter.Only(Repo) }).DrillDownHref(cell.Column.Family, cell.Column.LinkLevels);
    }
}
