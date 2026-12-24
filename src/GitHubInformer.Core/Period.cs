using System.Globalization;

namespace GitHubInformer.Core;

/// <summary>
/// A period chosen with the Period Selector, as a <c>[Start, End)</c> range of calendar days in a time zone. Ongoing
/// periods end now. Shared by the Activity page, the Activity Export and the Digest.
/// </summary>
/// <param name="Kind">The Period Selector choice.</param>
/// <param name="Start">The first instant included: midnight of the first day.</param>
/// <param name="End">The first instant excluded: now for an ongoing period, otherwise midnight after the last day.</param>
public sealed record Period(PeriodKind Kind, DateTimeOffset Start, DateTimeOffset End)
{
    private static readonly Dictionary<PeriodKind, (string Key, string Label)> _names = new()
    {
        [PeriodKind.Today] = ("today", "Today"),
        [PeriodKind.Yesterday] = ("yesterday", "Yesterday"),
        [PeriodKind.ThisWeek] = ("this-week", "This week"),
        [PeriodKind.LastWeek] = ("last-week", "Last week"),
        [PeriodKind.ThisMonth] = ("this-month", "This month"),
        [PeriodKind.Last30Days] = ("last-30-days", "Last 30 days"),
    };

    /// <summary>Gets every choice, in display order.</summary>
    public static IReadOnlyList<PeriodKind> Choices { get; } = Enum.GetValues<PeriodKind>();

    /// <summary>Gets the query-string value, e.g. <c>last-week</c>.</summary>
    public string Key => KeyOf(Kind);

    /// <summary>Gets the display name, e.g. <c>Last week</c>.</summary>
    public string Label => LabelOf(Kind);

    /// <summary>Gets a value indicating whether the period runs up to now (Today, This week, This month, Last 30 days).</summary>
    public bool IsOngoing => Kind is not (PeriodKind.Yesterday or PeriodKind.LastWeek);

    /// <summary>Gets a choice's query-string value.</summary>
    /// <param name="kind">The choice.</param>
    /// <returns>The value, e.g. <c>this-month</c>.</returns>
    public static string KeyOf(PeriodKind kind) => _names[kind].Key;

    /// <summary>Gets a choice's display name.</summary>
    /// <param name="kind">The choice.</param>
    /// <returns>The name, e.g. <c>This month</c>.</returns>
    public static string LabelOf(PeriodKind kind) => _names[kind].Label;

    /// <summary>Reads a Period Selector value.</summary>
    /// <param name="value">One of <c>today</c>, <c>yesterday</c>, <c>this-week</c>, <c>last-week</c>, <c>this-month</c> or <c>last-30-days</c>, in any case.</param>
    /// <param name="kind">The choice, when known.</param>
    /// <returns><see langword="false"/> when the value is missing or unknown.</returns>
    public static bool TryParse(string? value, out PeriodKind kind)
    {
        var trimmed = value?.Trim();
        foreach (var (candidate, names) in _names)
        {
            if (string.Equals(names.Key, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                kind = candidate;
                return true;
            }
        }

        kind = default;
        return false;
    }

    /// <summary>Turns a choice into its range of calendar days in a time zone.</summary>
    /// <param name="kind">The choice.</param>
    /// <param name="now">The current time.</param>
    /// <param name="timeZone">The time zone whose calendar days count (the server's, as for Daily Counts).</param>
    /// <returns>The period.</returns>
    public static Period Of(PeriodKind kind, DateTimeOffset now, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, timeZone).DateTime);
        var sunday = today.AddDays(-(int)today.DayOfWeek);
        DateTimeOffset Midnight(DateOnly day) => StartOfDay(day, timeZone);

        return kind switch
        {
            PeriodKind.Today => new(kind, Midnight(today), now),
            PeriodKind.Yesterday => new(kind, Midnight(today.AddDays(-1)), Midnight(today)),
            PeriodKind.ThisWeek => new(kind, Midnight(sunday), now),
            PeriodKind.LastWeek => new(kind, Midnight(sunday.AddDays(-7)), Midnight(sunday)),
            PeriodKind.ThisMonth => new(kind, Midnight(new DateOnly(today.Year, today.Month, 1)), now),
            PeriodKind.Last30Days => new(kind, Midnight(today.AddDays(-29)), now),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown period."),
        };
    }

    /// <summary>Gets the first instant of a calendar day in a time zone.</summary>
    /// <param name="day">The day.</param>
    /// <param name="timeZone">The time zone.</param>
    /// <returns>Midnight, or the first valid time after it where daylight saving time skips midnight.</returns>
    public static DateTimeOffset StartOfDay(DateOnly day, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);
        var local = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        while (timeZone.IsInvalidTime(local))
        {
            local = local.AddMinutes(30);
        }

        return new DateTimeOffset(local, timeZone.GetUtcOffset(local));
    }

    /// <summary>Tells whether a time falls in the period.</summary>
    /// <param name="time">The time.</param>
    /// <returns><see langword="true"/> when <see cref="Start"/> &lt;= <paramref name="time"/> &lt; <see cref="End"/>.</returns>
    public bool Contains(DateTimeOffset time) => time >= Start && time < End;

    /// <summary>
    /// Splits the period's whole calendar span into time slots for a chart: hours for a one-day period (Today, Yesterday),
    /// days otherwise. An ongoing period still gets every slot up to the end of its span (e.g. all 24 hours of Today), so a
    /// chart's width always stands for the whole period and its empty end shows how far into it we are.
    /// </summary>
    /// <param name="timeZone">The time zone the period was built in.</param>
    /// <returns>Each slot's start, in order; a slot runs to the next one's start.</returns>
    public IReadOnlyList<DateTimeOffset> Slots(TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);
        var first = Day(Start, timeZone);
        var days = Kind switch
        {
            PeriodKind.Today or PeriodKind.Yesterday => 1,
            PeriodKind.ThisWeek or PeriodKind.LastWeek => 7,
            PeriodKind.ThisMonth => DateTime.DaysInMonth(first.Year, first.Month),
            _ => 30,
        };
        if (days > 1)
        {
            return [.. Enumerable.Range(0, days).Select(d => StartOfDay(first.AddDays(d), timeZone))];
        }

        // Hours are stepped in absolute time, so a daylight saving day gets its 23 or 25 hours.
        var end = StartOfDay(first.AddDays(1), timeZone);
        var slots = new List<DateTimeOffset>();
        for (var hour = Start; hour < end; hour = hour.AddHours(1))
        {
            slots.Add(hour);
        }

        return slots;
    }

    /// <summary>
    /// Describes the period's span for a heading: Today reads <c>so far, as of 11:35 MST</c>; other periods show their dates,
    /// e.g. <c>2026-12-13 to 2026-12-19</c>, and ongoing ones add <c>so far, as of …</c>.
    /// </summary>
    /// <param name="timeZone">The time zone the period was built in.</param>
    /// <returns>The description.</returns>
    public string Describe(TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);
        var asOf = $"so far, as of {TimeZoneInfo.ConvertTime(End, timeZone).ToString("HH:mm", CultureInfo.InvariantCulture)} {HarvestTime.ZoneAbbreviation(End, timeZone)}";
        if (Kind == PeriodKind.Today)
        {
            return asOf;
        }

        return IsOngoing ? $"{Dates(timeZone)}, {asOf}" : Dates(timeZone);
    }

    /// <summary>Gets the period's calendar days, e.g. <c>2026-12-22</c> or <c>2026-12-13 to 2026-12-19</c>; an ongoing period ends today.</summary>
    /// <param name="timeZone">The time zone the period was built in.</param>
    /// <returns>The first day, or the first and last days.</returns>
    public string Dates(TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);
        var first = Day(Start, timeZone);
        var last = IsOngoing ? Day(End, timeZone) : Day(End, timeZone).AddDays(-1);
        return first == last ? Format(first) : $"{Format(first)} to {Format(last)}";
    }

    private static DateOnly Day(DateTimeOffset time, TimeZoneInfo timeZone) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time, timeZone).DateTime);

    private static string Format(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
