namespace GitHubInformer.Core;

/// <summary>
/// How an Activity KPI tile is computed: the column whose Activity it counts, and its breakdown line.
/// </summary>
/// <param name="Key">The tile's CSS family key, e.g. <c>prs-merged</c>.</param>
/// <param name="Label">The tile's label.</param>
/// <param name="Column">The column whose Activity the tile counts; the tile links to the feed filtered to it.</param>
/// <param name="Breakdown">Builds the breakdown line from the Activity counted.</param>
public sealed record ActivityTileDefinition(string Key, string Label, ActivityColumn Column, Func<IReadOnlyList<Activity>, string?> Breakdown)
{
    /// <summary>Computes the tile over the Activity of a period.</summary>
    /// <param name="activity">The Activity in the period, already narrowed to the repo filter.</param>
    /// <returns>The tile.</returns>
    public ActivityTile Compute(IEnumerable<Activity> activity)
    {
        var counted = activity.Where(Column.Matches).ToList();
        return new ActivityTile(Key, Label, counted.Count, Breakdown(counted), Column.Key);
    }
}
