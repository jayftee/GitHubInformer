namespace GitHubInformer.Exports;

/// <summary>A grouped heading of a summary sheet: one heading over several column headings, e.g. "Vulnerability" over Critical, High, Medium and Low.</summary>
/// <param name="Heading">The group heading, merged across the group's columns.</param>
/// <param name="Columns">The column headings under it, in display order.</param>
public sealed record ExportColumnGroup(string Heading, IReadOnlyList<string> Columns);
