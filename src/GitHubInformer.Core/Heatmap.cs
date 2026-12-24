namespace GitHubInformer.Core;

/// <summary>
/// The landing page's "What is opened" heatmap: Watched Repos against Alert Family and level, showing which repos carry the exposure.
/// </summary>
/// <param name="Columns">The columns, in display order.</param>
/// <param name="Rows">
/// One row per Watched Repo with data, in <see cref="RepoOrder"/>: by every column in display order, each
/// descending (a Not enabled cell below zero), then by repo name; No data yet repos are left out.
/// </param>
public sealed record Heatmap(IReadOnlyList<HeatmapColumn> Columns, IReadOnlyList<HeatmapRow> Rows)
{
    private const int FullIntensity = 100;

    // A scaled column's lowest non-zero count still shows a visible tint.
    private const int LowestScaledIntensity = 18;

    /// <summary>Builds the heatmap from the latest Snapshot's counts.</summary>
    /// <param name="counts">The counts, already narrowed by the repo filter.</param>
    /// <returns>The heatmap.</returns>
    public static Heatmap From(SnapshotCounts counts)
    {
        ArgumentNullException.ThrowIfNull(counts);
        var columns = HeatmapColumn.All;
        var repos = RepoOrder.Sort(
            counts.Repos.Where(r => r.State != RepoState.NoDataYet),
            r => r.Repo.Name,
            r => [.. columns.Select(c => c.CountOf(r))]);
        var maxima = columns.Select(c => repos.Select(c.CountOf).Max() ?? 0).ToList();
        var rows = repos
            .Select(r => new HeatmapRow(r.Repo, [.. columns.Select((c, i) => Cell(c, c.CountOf(r), maxima[i]))])
            {
                IsStale = r.State == RepoState.Stale,
                LastHarvestedAt = r.LastHarvestedAt,
                Failure = r.Failure,
            })
            .ToList();
        return new Heatmap(columns, rows);
    }

    private static HeatmapCell Cell(HeatmapColumn column, int? count, int columnMax) =>
        new(column, count) { Intensity = IntensityOf(column, count, columnMax) };

    private static int IntensityOf(HeatmapColumn column, int? count, int columnMax) => count switch
    {
        not > 0 => 0,
        _ when !column.IsScaled => FullIntensity,
        _ => LowestScaledIntensity + ((FullIntensity - LowestScaledIntensity) * count.Value / columnMax),
    };
}
