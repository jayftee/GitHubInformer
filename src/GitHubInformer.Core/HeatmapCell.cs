namespace GitHubInformer.Core;

/// <summary>One cell of the <see cref="Heatmap"/>: a repo's count in one column.</summary>
/// <param name="Column">The column.</param>
/// <param name="Count">The count, or <see langword="null"/> when the family is Not enabled on the repo.</param>
public sealed record HeatmapCell(HeatmapColumn Column, int? Count)
{
    /// <summary>
    /// Gets the colour strength in percent: 0 for zero or Not enabled; otherwise 100 for a flat column, or 18 to 100
    /// relative to the column maximum for a <see cref="HeatmapColumn.IsScaled"/> one.
    /// </summary>
    public int Intensity { get; init; }
}
