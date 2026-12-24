namespace GitHubInformer.Exports;

/// <summary>
/// A summary sheet: scope lines that make a forwarded file explain itself, then a table with grouped headings, one row
/// per <see cref="SummaryRow"/> and a totals row adding up every number in each column.
/// </summary>
/// <param name="Name">The sheet's name.</param>
/// <param name="Scope">The scope lines above the table, e.g. what the counts cover and as of when.</param>
/// <param name="RowHeading">The heading of the row-label column, e.g. <c>Repo</c>.</param>
/// <param name="Groups">The grouped column headings, in display order.</param>
/// <param name="Rows">The rows, in display order.</param>
public sealed record SummarySheet(
    string Name,
    IReadOnlyList<string> Scope,
    string RowHeading,
    IReadOnlyList<ExportColumnGroup> Groups,
    IReadOnlyList<SummaryRow> Rows) : ExportSheet(Name)
{
    /// <summary>The label of the totals row.</summary>
    public const string TotalLabel = "Total";

    /// <summary>
    /// Gets the totals row's cells, one per column, when they are computed elsewhere (e.g. the Activity page's totals);
    /// <see langword="null"/> to add up every number in each column.
    /// </summary>
    public IReadOnlyList<ExportValue>? Totals { get; init; }
}
