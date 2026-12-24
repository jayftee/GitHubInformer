namespace GitHubInformer.Core;

/// <summary>
/// One KPI tile of the Activity page: how many Activity in the period one column counts, with a breakdown line.
/// </summary>
/// <param name="Key">The tile's CSS family key, which picks its border colour, e.g. <c>prs-merged</c>.</param>
/// <param name="Label">The tile's label, e.g. <c>PRs merged</c>.</param>
/// <param name="Value">The headline number.</param>
/// <param name="Breakdown">The breakdown line, e.g. <c>Dependabot 2 · AI Garage 1 · Other automation 0 · Human 1</c>, or <see langword="null"/>.</param>
/// <param name="FeedColumn">The <see cref="ActivityColumn.Key"/> the tile links the feed to, or <see langword="null"/> for a tile that does not link (New alerts, Net change).</param>
public sealed record ActivityTile(string Key, string Label, int Value, string? Breakdown, string? FeedColumn)
{
    /// <summary>Gets which way the number says the open alerts moved, which picks the tile's colour; <see cref="ActivityTrend.Neutral"/> for every tile but Net change.</summary>
    public ActivityTrend Trend { get; init; }
}
