using System.Globalization;
using System.Text;
using GitHubInformer.Core;

namespace GitHubInformer.Cli;

/// <summary>
/// The Digest's plain-text body: the period and headline numbers of what is attached, the harvest time, a stale
/// warning when applicable, and links to the Overview and the Activity page.
/// </summary>
public static class DigestText
{
    /// <summary>Formats the Digest as plain text.</summary>
    /// <param name="content">What the Digest says.</param>
    /// <returns>The text.</returns>
    public static string Format(DigestContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var text = new StringBuilder();
        text.AppendLine("GitHub Informer Digest");
        if (content.Activity is var (report, activityFile))
        {
            text.AppendLine();
            text.AppendLine(CultureInfo.InvariantCulture, $"Activity, {report.Period.Label}: {report.Period.Describe(content.TimeZone)}");
            foreach (var tile in report.Tiles)
            {
                // Only Net change has a direction: it reads +2 or -1.
                var value = tile.Trend == ActivityTrend.Neutral
                    ? tile.Value.ToString("N0", CultureInfo.InvariantCulture)
                    : tile.Value.ToString("+#,0;-#,0", CultureInfo.InvariantCulture);
                text.AppendLine(CultureInfo.InvariantCulture, $"  {tile.Label}: {value}{(tile.Breakdown is { } breakdown ? $" ({breakdown})" : null)}");
            }

            if (report.KeptSinceNote(content.TimeZone) is { } keptSinceNote)
            {
                text.AppendLine(CultureInfo.InvariantCulture, $"  {keptSinceNote}");
            }

            text.AppendLine(CultureInfo.InvariantCulture, $"  Attached: {activityFile}");
        }

        if (content.OpenItemsFileName is { } openFile)
        {
            text.AppendLine();
            text.AppendLine("Open items now:");
            foreach (var signal in Signal.All)
            {
                text.AppendLine(CultureInfo.InvariantCulture, $"  {signal.Label}: {OpenTotal(content.Counts, signal)}");
            }

            text.AppendLine(CultureInfo.InvariantCulture, $"  Attached: {openFile}");
        }

        text.AppendLine();
        text.AppendLine(CultureInfo.InvariantCulture, $"Last harvested: {content.FormatTime(content.Counts.LastHarvestedAt)}");
        if (content.StaleWarning is { } warning)
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"WARNING: {warning}");
        }

        if (content.Counts.NoDataYet.Count > 0)
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"No data yet: {string.Join(", ", content.Counts.NoDataYet.Select(r => r.Repo.Name))}");
        }

        text.AppendLine();
        text.AppendLine(CultureInfo.InvariantCulture, $"Overview: {content.Overview.AbsoluteUri}");
        text.AppendLine(CultureInfo.InvariantCulture, $"Activity page: {content.ActivityPage.AbsoluteUri}");
        return text.ToString();
    }

    // A Signal's open total over the Watched Repos with data, or "Not enabled".
    private static string OpenTotal(SnapshotCounts counts, Signal signal) =>
        counts.OpenTotal(signal) is { } total ? total.ToString("N0", CultureInfo.InvariantCulture) : "Not enabled";
}
