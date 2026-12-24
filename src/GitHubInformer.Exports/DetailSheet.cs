namespace GitHubInformer.Exports;

/// <summary>A detail sheet: one row per item, under a frozen, filterable header row.</summary>
/// <param name="Name">The sheet's name.</param>
/// <param name="Columns">The column headings, in display order.</param>
/// <param name="Rows">The rows, each with one cell per column.</param>
public sealed record DetailSheet(string Name, IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<ExportValue>> Rows) : ExportSheet(Name);
