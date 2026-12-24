using GitHubInformer.Core;

namespace GitHubInformer.Cli;

/// <summary>
/// Everything one Digest says, formatted as plain text by <see cref="DigestText"/>.
/// </summary>
/// <param name="Counts">The latest Snapshot's counts, with freshness: the open totals and the harvest time.</param>
/// <param name="StaleWarningAfterMinutes">The stale threshold, named in the stale warning.</param>
/// <param name="Overview">The dashboard's Overview.</param>
/// <param name="ActivityPage">The Activity page, for the attached period when there is one.</param>
/// <param name="TimeZone">The server time zone: the periods' calendar days and every time shown.</param>
public sealed record DigestContent(
    SnapshotCounts Counts,
    int StaleWarningAfterMinutes,
    Uri Overview,
    Uri ActivityPage,
    TimeZoneInfo TimeZone)
{
    /// <summary>Gets the period's Activity and the attached Activity Export's file name, or <see langword="null"/> when not attached.</summary>
    public (ActivityReport Report, string FileName)? Activity { get; init; }

    /// <summary>Gets the attached Open Items Export's file name, or <see langword="null"/> when not attached.</summary>
    public string? OpenItemsFileName { get; init; }

    /// <summary>Gets the stale warning, or <see langword="null"/> when the data is current.</summary>
    public string? StaleWarning => Counts.IsStale
        ? Counts.LastHarvestedAt is null
            ? "Data may be out of date: no Harvest has succeeded yet."
            : FormattableString.Invariant($"Data may be out of date: no Harvest in the last {StaleWarningAfterMinutes} minutes.")
        : null;

    /// <summary>Gets the subject, naming what is attached, e.g. <c>GitHub Informer: activity yesterday (2026-12-22) + open items</c>.</summary>
    public string Subject
    {
        get
        {
            var parts = new List<string>();
            if (Activity is { Report.Period: var period })
            {
                parts.Add($"activity {period.Key.Replace('-', ' ')} ({period.Dates(TimeZone)})");
            }

            if (OpenItemsFileName is not null)
            {
                parts.Add("open items");
            }

            return $"GitHub Informer: {string.Join(" + ", parts)}{(Counts.IsStale ? " · data may be out of date" : null)}";
        }
    }

    /// <summary>Formats a time with the time zone's name, e.g. <c>2026-12-23 06:55 Mountain Standard Time</c>.</summary>
    /// <param name="time">The time, or <see langword="null"/>.</param>
    /// <returns>The text, or "never".</returns>
    public string FormatTime(DateTimeOffset? time) =>
        time is { } t ? $"{HarvestTime.Format(t, TimeZone)} {HarvestTime.ZoneName(t, TimeZone)}" : HarvestTime.Format(null, TimeZone);
}
