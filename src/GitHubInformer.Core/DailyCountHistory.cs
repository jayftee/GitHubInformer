namespace GitHubInformer.Core;

/// <summary>
/// The stored Daily Counts, with the day-over-day deltas derived from them.
/// </summary>
public sealed class DailyCountHistory
{
    private readonly IReadOnlyList<DailyCount> _counts;
    private readonly HashSet<DateOnly> _days;

    /// <summary>Initializes a new instance of the <see cref="DailyCountHistory"/> class.</summary>
    /// <param name="counts">Every stored Daily Count.</param>
    public DailyCountHistory(IReadOnlyList<DailyCount> counts)
        : this(counts, [.. counts?.Select(c => c.Day) ?? throw new ArgumentNullException(nameof(counts))])
    {
    }

    private DailyCountHistory(IReadOnlyList<DailyCount> counts, HashSet<DateOnly> days)
    {
        _counts = counts;
        _days = days;
        LatestDay = _days.Count == 0 ? null : _days.Max();
    }

    /// <summary>Gets the day of the last successful Harvest, or <see langword="null"/> before the first one.</summary>
    public DateOnly? LatestDay { get; }

    /// <summary>Gets every stored Daily Count.</summary>
    public IReadOnlyList<DailyCount> Counts => _counts;

    /// <summary>Narrows the history to the repos a filter keeps. The days with a successful Harvest stay the same.</summary>
    /// <param name="filter">The repo filter.</param>
    /// <returns>The narrowed history.</returns>
    public DailyCountHistory For(RepoFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        return filter.IsAll ? this : new DailyCountHistory([.. _counts.Where(c => filter.Includes(c.Repo))], _days);
    }

    /// <summary>Sums the Daily Counts of one day matching a selector.</summary>
    /// <param name="day">The day.</param>
    /// <param name="selector">Which repos, families and levels to sum.</param>
    /// <returns>The sum, or <see langword="null"/> when no Harvest succeeded that day.</returns>
    public int? Total(DateOnly day, Func<DailyCount, bool> selector)
    {
        ArgumentNullException.ThrowIfNull(selector);
        return _days.Contains(day) ? _counts.Where(c => c.Day == day && selector(c)).Sum(c => c.Count) : null;
    }

    /// <summary>Builds the trend of the last <paramref name="days"/> calendar days, ending on the latest day.</summary>
    /// <param name="days">How many days the trend spans.</param>
    /// <param name="selector">Which repos, families and levels to sum each day.</param>
    /// <returns>
    /// One total per day, oldest first; empty before the first successful Harvest. A day with no Daily Count matching
    /// <paramref name="selector"/> at all (no Harvest that day, or a Level that did not exist yet) is a gap, not zero.
    /// </returns>
    public DailySeries Series(int days, Func<DailyCount, bool> selector)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(days);
        ArgumentNullException.ThrowIfNull(selector);
        if (LatestDay is not { } today)
        {
            return new DailySeries([], []);
        }

        var range = Enumerable.Range(0, days).Select(i => today.AddDays(i - days + 1)).ToList();
        return new DailySeries(range, [.. range.Select(day => _counts.Any(c => c.Day == day && selector(c)) ? Total(day, selector) : null)]);
    }

    /// <summary>
    /// Compares the latest day's counts with the previous calendar day's. Only repo × family × level combinations counted on both days
    /// take part, so a family that is Not enabled, or a repo that failed or had No data yet, on either day never shows as a rise or a drop.
    /// </summary>
    /// <param name="selector">Which repos, families and levels to compare.</param>
    /// <returns>Latest minus yesterday, or <see langword="null"/> when either day has no Daily Counts.</returns>
    public int? DeltaSinceYesterday(Func<DailyCount, bool> selector)
    {
        ArgumentNullException.ThrowIfNull(selector);
        if (LatestDay is not { } today || !_days.Contains(today.AddDays(-1)))
        {
            return null;
        }

        var yesterday = _counts
            .Where(c => c.Day == today.AddDays(-1) && selector(c))
            .ToDictionary(c => (c.Repo, c.Family, c.Level), c => c.Count);
        return _counts
            .Where(c => c.Day == today && selector(c) && yesterday.ContainsKey((c.Repo, c.Family, c.Level)))
            .Sum(c => c.Count - yesterday[(c.Repo, c.Family, c.Level)]);
    }
}
