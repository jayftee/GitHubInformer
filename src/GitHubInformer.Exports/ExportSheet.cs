namespace GitHubInformer.Exports;

/// <summary>One sheet of an exported workbook.</summary>
/// <param name="Name">The sheet's name, shown on its tab.</param>
public abstract record ExportSheet(string Name);
