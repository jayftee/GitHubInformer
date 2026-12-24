namespace GitHubInformer.Exports;

/// <summary>An exported workbook ready to download or attach.</summary>
/// <param name="FileName">The file name, e.g. <c>GitHubInformer-open-2026-12-23-1135.xlsx</c>.</param>
/// <param name="Content">The <c>.xlsx</c> bytes.</param>
public sealed record ExportFile(string FileName, ReadOnlyMemory<byte> Content)
{
    /// <summary>The media type of an <c>.xlsx</c> workbook.</summary>
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
}
