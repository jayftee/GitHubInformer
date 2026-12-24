namespace GitHubInformer.Exports;

/// <summary>One row of a summary sheet, e.g. one Watched Repo.</summary>
/// <param name="Label">The row's label, in the first column.</param>
/// <param name="Cells">One cell per column of the sheet's groups, in the same order.</param>
public sealed record SummaryRow(string Label, IReadOnlyList<ExportValue> Cells);
