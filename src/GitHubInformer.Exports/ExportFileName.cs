using System.Globalization;
using GitHubInformer.Core;

namespace GitHubInformer.Exports;

/// <summary>
/// Names the export files, the same for the dashboard's downloads and the Digest's attachments, so a file says what it
/// covers: <c>GitHubInformer-open-2026-12-23-1135.xlsx</c>, <c>GitHubInformer-activity-yesterday-2026-12-22.xlsx</c>.
/// </summary>
public static class ExportFileName
{
    private const string Prefix = "GitHubInformer";
    private const string Extension = ".xlsx";

    /// <summary>Names an Open Items Export after its export time.</summary>
    /// <param name="now">The export time.</param>
    /// <param name="timeZone">The server time zone.</param>
    /// <returns>The file name, e.g. <c>GitHubInformer-open-2026-12-23-1135.xlsx</c>.</returns>
    public static string Open(DateTimeOffset now, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);
        return Name("open", TimeZoneInfo.ConvertTime(now, timeZone).ToString("yyyy-MM-dd-HHmm", CultureInfo.InvariantCulture));
    }

    /// <summary>Names an Activity Export after its period and the period's first day.</summary>
    /// <param name="period">The period.</param>
    /// <param name="timeZone">The time zone the period was built in.</param>
    /// <returns>The file name, e.g. <c>GitHubInformer-activity-yesterday-2026-12-22.xlsx</c>.</returns>
    public static string Activity(Period period, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(period);
        ArgumentNullException.ThrowIfNull(timeZone);
        return Name($"activity-{period.Key}", TimeZoneInfo.ConvertTime(period.Start, timeZone).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
    }

    private static string Name(string kind, string stamp) => $"{Prefix}-{kind}-{stamp}{Extension}";
}
