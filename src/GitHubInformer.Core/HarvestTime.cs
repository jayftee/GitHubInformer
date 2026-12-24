using System.Globalization;

namespace GitHubInformer.Core;

/// <summary>
/// Shows Harvest times the same way everywhere a reader sees them: the dashboard's freshness strip and heatmap, and the Digest.
/// </summary>
public static class HarvestTime
{
    /// <summary>Formats a Harvest time as <c>yyyy-MM-dd HH:mm</c> in a time zone.</summary>
    /// <param name="time">The time, or <see langword="null"/> when there was none.</param>
    /// <param name="timeZone">The time zone to show it in.</param>
    /// <returns>The local time, or "never".</returns>
    public static string Format(DateTimeOffset? time, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);
        return time is { } t ? TimeZoneInfo.ConvertTime(t, timeZone).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : "never";
    }

    /// <summary>Names the time zone as it applied at a time, e.g. <c>Eastern Standard Time</c> or <c>Eastern Daylight Time</c>.</summary>
    /// <param name="time">The time the name must hold for.</param>
    /// <param name="timeZone">The time zone to name.</param>
    /// <returns>The zone's daylight name when daylight saving time is in effect at <paramref name="time"/>, otherwise its standard name.</returns>
    public static string ZoneName(DateTimeOffset time, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);
        return timeZone.IsDaylightSavingTime(time) ? timeZone.DaylightName : timeZone.StandardName;
    }

    /// <summary>Abbreviates the time zone as it applied at a time, e.g. <c>EST</c> or <c>EDT</c>, from the initials of its <see cref="ZoneName"/>.</summary>
    /// <param name="time">The time the abbreviation must hold for.</param>
    /// <param name="timeZone">The time zone to abbreviate.</param>
    /// <returns>The initials of the zone's name, or <c>UTC</c> for Coordinated Universal Time.</returns>
    /// <remarks>Windows names its zones but gives no abbreviation; initials match the usual abbreviation for North American zones.</remarks>
    public static string ZoneAbbreviation(DateTimeOffset time, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);
        if (timeZone.BaseUtcOffset == TimeSpan.Zero && !timeZone.SupportsDaylightSavingTime)
        {
            return "UTC";
        }

        return string.Concat(ZoneName(time, timeZone)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(word => char.IsLetter(word[0]))
            .Select(word => char.ToUpperInvariant(word[0])));
    }
}
