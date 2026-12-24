using GitHubInformer.Core;

namespace GitHubInformer.Exports;

/// <summary>The scope lines every export's summary sheet shares, so a forwarded file explains itself the same way.</summary>
internal static class ExportScope
{
    /// <summary>The warning added when the last Harvest is older than expected.</summary>
    public const string StaleWarning = "Data may be out of date: the last Harvest is older than expected.";

    /// <summary>States the repos covered: all Watched Repos, or the names in the filter.</summary>
    /// <param name="settings">The shared settings.</param>
    /// <param name="filter">The repo filter.</param>
    /// <returns>The line, e.g. <c>Repos: all 38 Watched Repos</c>.</returns>
    public static string Repos(SharedSettings settings, RepoFilter filter) =>
        filter.IsAll
            ? FormattableString.Invariant($"Repos: all {settings.GitHub.WatchedRepos.Count} Watched Repos")
            : $"Repos: {string.Join(", ", filter.Selected.Select(r => r.Name))}";

    /// <summary>States when the last Harvest ran.</summary>
    /// <param name="label">The line's label, e.g. <c>Last Harvest</c>.</param>
    /// <param name="none">What follows the label before the first Harvest, e.g. <c>none yet</c>.</param>
    /// <param name="counts">The latest Snapshot's counts, with the last Harvest's time.</param>
    /// <param name="timeZone">The server time zone.</param>
    /// <returns>The line, e.g. <c>Last Harvest 2026-12-23 11:30 Eastern Standard Time</c> or <c>Last Harvest: none yet</c>.</returns>
    public static string Harvest(string label, string none, SnapshotCounts counts, TimeZoneInfo timeZone) =>
        counts.LastHarvestedAt is { } harvested ? $"{label} {Time(harvested, timeZone)}" : $"{label}: {none}";

    /// <summary>The lines that close every scope: when the file was exported, then the stale warning when the data may be out of date.</summary>
    /// <param name="counts">The latest Snapshot's counts, with freshness.</param>
    /// <param name="now">The export time.</param>
    /// <param name="timeZone">The server time zone.</param>
    /// <returns>The lines.</returns>
    public static IEnumerable<string> Closing(SnapshotCounts counts, DateTimeOffset now, TimeZoneInfo timeZone) =>
        counts.IsStale ? [Exported(now, timeZone), StaleWarning] : [Exported(now, timeZone)];

    /// <summary>States when the file was exported.</summary>
    /// <param name="now">The export time.</param>
    /// <param name="timeZone">The server time zone.</param>
    /// <returns>The line.</returns>
    public static string Exported(DateTimeOffset now, TimeZoneInfo timeZone) => $"Exported {Time(now, timeZone)}";

    /// <summary>Formats a time with its time zone's name, e.g. <c>2026-12-23 11:30 Eastern Standard Time</c>.</summary>
    /// <param name="time">The time.</param>
    /// <param name="timeZone">The server time zone.</param>
    /// <returns>The text.</returns>
    public static string Time(DateTimeOffset time, TimeZoneInfo timeZone) =>
        $"{HarvestTime.Format(time, timeZone)} {HarvestTime.ZoneName(time, timeZone)}";
}
