namespace GitHubInformer.Core;

/// <summary>
/// Settings in the shared settings file (<c>githubinformer.shared.json</c>) read by every host.
/// </summary>
public sealed class SharedSettings
{
    /// <summary>The minimum allowed <see cref="HarvestIntervalMinutes"/>.</summary>
    public const int MinimumHarvestIntervalMinutes = 5;

    /// <summary>The minimum allowed <see cref="HistoryRetentionDays"/>: the Activity page's This month needs up to 31 days.</summary>
    public const int MinimumHistoryRetentionDays = 31;

    /// <summary>Gets the GitHub organization and its Watched Repos.</summary>
    public GitHubSettings GitHub { get; } = new();

    /// <summary>Gets or sets the minutes between two Harvests; at least 5.</summary>
    public int HarvestIntervalMinutes { get; set; } = MinimumHarvestIntervalMinutes;

    /// <summary>Gets or sets the age of the last Harvest, in minutes, after which readers warn that data may be out of date.</summary>
    public int StaleWarningAfterMinutes { get; set; } = 15;

    /// <summary>Gets or sets how many days of Daily Counts and Activity are kept before today; older ones are purged after a successful Harvest. At least 31.</summary>
    public int HistoryRetentionDays { get; set; } = MinimumHistoryRetentionDays;

    /// <summary>Gets or sets the SQLite database file path; a relative path is resolved against the shared settings file's folder.</summary>
    public string DatabasePath { get; set; } = string.Empty;

    /// <summary>Gets or sets the dashboard's base URL, e.g. <c>https://server/</c>; every Digest link starts with it.</summary>
    public Uri? DashboardBaseUrl { get; set; }

    /// <summary>Gets the Digest's sender and Reply-To addresses.</summary>
    public EmailSettings Email { get; } = new();

    /// <summary>Gets the first calendar day kept: <see cref="HistoryRetentionDays"/> days before today, in a time zone.</summary>
    /// <param name="now">The current time.</param>
    /// <param name="timeZone">The server time zone, whose calendar days count.</param>
    /// <returns>The day; Daily Counts before it are purged.</returns>
    public DateOnly FirstKeptDay(DateTimeOffset now, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, timeZone).DateTime).AddDays(-HistoryRetentionDays);
    }

    /// <summary>Gets the retention start: midnight of <see cref="FirstKeptDay"/>. Activity closed before it isn't kept.</summary>
    /// <param name="now">The current time.</param>
    /// <param name="timeZone">The server time zone, whose calendar days count.</param>
    /// <returns>The retention start.</returns>
    public DateTimeOffset RetentionStart(DateTimeOffset now, TimeZoneInfo timeZone) => Period.StartOfDay(FirstKeptDay(now, timeZone), timeZone);
}
