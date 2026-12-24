using System.Globalization;

namespace GitHubInformer.Core;

/// <summary>
/// The Activity page's read model for one period and repo filter: KPI tiles, the per-repo table with its totals row, and
/// the activity feed. Built from <see cref="ActivityLayout"/>, so the Activity page and the Activity Export show the same numbers.
/// </summary>
public sealed class ActivityReport
{
    private readonly IReadOnlyList<NewAlert> _newAlerts;

    private ActivityReport(Period period, IReadOnlyList<Activity> items, IReadOnlyList<NewAlert> newAlerts, IReadOnlyList<ActivityTableRow> rows, ActivityTableRow totals)
    {
        Period = period;
        Items = items;
        Rows = rows;
        Totals = totals;
        _newAlerts = newAlerts;
        Tiles = [.. ActivityLayout.Tiles.Select(t => t.Compute(items)), .. ActivityLayout.FlowTiles([.. newAlerts.Select(a => a.Signal)], items)];
    }

    /// <summary>Gets the period reported on.</summary>
    public Period Period { get; }

    /// <summary>Gets every Activity of the kept repos that closed in the period, newest first.</summary>
    public IReadOnlyList<Activity> Items { get; }

    /// <summary>Gets the KPI tiles, in display order.</summary>
    public IReadOnlyList<ActivityTile> Tiles { get; }

    /// <summary>Gets the table's column groups, in display order.</summary>
    public IReadOnlyList<ActivityColumnGroup> Groups { get; } = ActivityLayout.Groups;

    /// <summary>Gets the table's columns, group after group.</summary>
    public IReadOnlyList<ActivityColumn> Columns { get; } = [.. ActivityLayout.Groups.SelectMany(g => g.Columns)];

    /// <summary>Gets one row per kept Watched Repo, most Activity first, then by name.</summary>
    public IReadOnlyList<ActivityTableRow> Rows { get; }

    /// <summary>Gets the totals row over every kept Watched Repo.</summary>
    public ActivityTableRow Totals { get; }

    /// <summary>
    /// Gets the retention start when the period starts before it, so readers say the period is only partly covered rather
    /// than under-report quietly; <see langword="null"/> otherwise.
    /// </summary>
    public DateTimeOffset? ActivityKeptSince { get; private init; }

    /// <summary>
    /// Reads a period's Activity from the store and builds the report: the one read path of the Activity page, the Activity
    /// Export and the Digest.
    /// </summary>
    /// <param name="store">The Snapshot store.</param>
    /// <param name="snapshot">The latest Snapshot, already read by the caller.</param>
    /// <param name="settings">The shared settings: the Watched Repos and the retention.</param>
    /// <param name="kind">The Period Selector choice.</param>
    /// <param name="filter">The repo filter.</param>
    /// <param name="now">The current time, which ends an ongoing period.</param>
    /// <param name="timeZone">The server time zone, whose calendar days make the period and the retention start.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The report.</returns>
    public static async Task<ActivityReport> ReadAsync(
        ISnapshotStore store,
        Snapshot snapshot,
        SharedSettings settings,
        PeriodKind kind,
        RepoFilter filter,
        DateTimeOffset now,
        TimeZoneInfo timeZone,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(settings);
        var period = Period.Of(kind, now, timeZone);
        var log = await store.GetActivityAsync(period.Start, cancellationToken).ConfigureAwait(false);
        return From(log, snapshot, period, filter, settings.GitHub.ToWatchedRepos(), settings.RetentionStart(now, timeZone));
    }

    /// <summary>Builds the report.</summary>
    /// <param name="log">The Activity read from the store, at least since the period's start.</param>
    /// <param name="snapshot">The latest Snapshot: its open alerts opened in the period count as New alerts, with the closed ones.</param>
    /// <param name="period">The period.</param>
    /// <param name="filter">The repo filter.</param>
    /// <param name="watchedRepos">The Watched Repos; each kept one gets a row, with or without Activity.</param>
    /// <param name="retentionStart">The retention start (<see cref="SharedSettings.RetentionStart"/>): Activity closed before it isn't kept.</param>
    /// <returns>The report.</returns>
    public static ActivityReport From(ActivityLog log, Snapshot snapshot, Period period, RepoFilter filter, IEnumerable<WatchedRepo> watchedRepos, DateTimeOffset retentionStart)
    {
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(period);
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(watchedRepos);
        var kept = log.For(filter).Items;
        var items = kept
            .Where(a => period.Contains(a.ClosedAt))
            .OrderByDescending(a => a.ClosedAt)
            .ToList();

        // An alert opened in the period may close after it (e.g. Yesterday): the whole log counts, not only the period's.
        var newAlerts = NewAlert.In(kept, snapshot.For(filter), period);
        var columns = ActivityLayout.Groups.SelectMany(g => g.Columns).ToList();
        ActivityTableRow RowOf(WatchedRepo? repo, IReadOnlyList<Activity> activity, int opened) =>
            new(repo, [.. columns.Select(c => c.CountsNewAlerts ? opened : activity.Count(c.Matches))], activity.Count);

        var byRepo = items.ToLookup(a => a.Repo.Name, StringComparer.OrdinalIgnoreCase);
        var openedByRepo = newAlerts.ToLookup(a => a.Repo.Name, StringComparer.OrdinalIgnoreCase);
        var rows = watchedRepos
            .Where(filter.Includes)
            .Select(r => RowOf(r, [.. byRepo[r.Name]], openedByRepo[r.Name].Count()))
            .OrderByDescending(r => r.Total)
            .ThenBy(r => r.Repo!.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return new ActivityReport(period, items, newAlerts, rows, RowOf(null, items, newAlerts.Count))
        {
            ActivityKeptSince = period.Start < retentionStart ? retentionStart : null,
        };
    }

    /// <summary>Says the period is only partly covered, when it starts before the retention start: the page, the Activity Export and the Digest show it.</summary>
    /// <param name="timeZone">The server time zone, for the date shown.</param>
    /// <returns>The note, e.g. <c>Activity kept since 2026-11-22: …</c>, or <see langword="null"/> when the period is fully covered.</returns>
    public string? KeptSinceNote(TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);
        return ActivityKeptSince is { } since
            ? $"Activity kept since {TimeZoneInfo.ConvertTime(since, timeZone).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}: earlier Activity isn't kept, so this period is only partly covered."
            : null;
    }

    /// <summary>Lists the feed's Activity, newest first, optionally narrowed to one repo and one column.</summary>
    /// <param name="repo">A Watched Repo name, or <see langword="null"/> for every kept repo.</param>
    /// <param name="column">An <see cref="ActivityColumn.Key"/>, or <see langword="null"/>; an unknown key is ignored.</param>
    /// <returns>The Activity.</returns>
    public IReadOnlyList<Activity> Feed(string? repo, string? column)
    {
        var matches = Column(column)?.Matches ?? (_ => true);
        return [.. Items.Where(a => (repo is null || string.Equals(a.Repo.Name, repo, StringComparison.OrdinalIgnoreCase)) && matches(a))];
    }

    /// <summary>Finds a column and its group by key.</summary>
    /// <param name="key">The <see cref="ActivityColumn.Key"/>, case-insensitive.</param>
    /// <returns>The column, or <see langword="null"/> when missing or unknown.</returns>
    public ActivityColumn? Column(string? key) =>
        Columns.FirstOrDefault(c => string.Equals(c.Key, key?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Finds the group a column belongs to.</summary>
    /// <param name="column">One of <see cref="Columns"/>.</param>
    /// <returns>Its group.</returns>
    public ActivityColumnGroup GroupOf(ActivityColumn column) => Groups.First(g => g.Columns.Contains(column));

    /// <summary>
    /// Spreads the tiles over the period's time slots: each counting tile by when its items closed (New alerts: opened),
    /// and Net change as a running total, so a chart shows when the work happened and whether the backlog grew.
    /// </summary>
    /// <param name="timeZone">The time zone the period was built in.</param>
    /// <returns>The timeline, with one series per tile, keyed and ordered like <see cref="Tiles"/>.</returns>
    public ActivityTimeline Timeline(TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);
        var slots = Period.Slots(timeZone);
        var hourly = Period.Kind is PeriodKind.Today or PeriodKind.Yesterday;
        var labels = slots.Select(s => TimeZoneInfo.ConvertTime(s, timeZone).ToString(hourly ? "HH:00" : "MMM d", CultureInfo.InvariantCulture)).ToList();

        int?[] Count(IEnumerable<DateTimeOffset> times)
        {
            var counts = slots.Select(s => s < Period.End ? 0 : (int?)null).ToArray();
            foreach (var time in times.Where(Period.Contains))
            {
                counts[slots.Count(s => s <= time) - 1]++;
            }

            return counts;
        }

        var series = new Dictionary<string, IReadOnlyList<int?>>(StringComparer.Ordinal);
        foreach (var (definition, tile) in ActivityLayout.Tiles.Zip(Tiles))
        {
            series[tile.Key] = Count(Items.Where(definition.Column.Matches).Select(a => a.ClosedAt));
        }

        var opened = Count(_newAlerts.Select(a => a.OpenedAt));
        var closed = Count(Items.Where(ActivityLayout.ClosesAlert).Select(a => a.ClosedAt));
        var running = 0;

        // FlowTiles end the tiles: New alerts, then Net change.
        series[Tiles[^2].Key] = opened;
        series[Tiles[^1].Key] = [.. opened.Zip(closed, (o, c) => o is null ? null : (int?)(running += o.Value - c!.Value))];
        return new ActivityTimeline(slots, labels, series);
    }

    // An alert opened in the period, still open (from the Snapshot) or since closed (from the Activity), counted once.
    private sealed record NewAlert(WatchedRepo Repo, Signal Signal, int Number, DateTimeOffset OpenedAt)
    {
        public static List<NewAlert> In(IEnumerable<Activity> activity, Snapshot snapshot, Period period)
        {
            var open = snapshot.Repos.SelectMany(r => ActivityLayout.AlertFamilies.SelectMany(s => s.ItemsOf(r).Select(i => new NewAlert(r.Repo, s, i.Number, i.OpenedAt))));
            var closed = activity.Where(a => ActivityLayout.AlertFamilies.Contains(a.Signal)).Select(a => new NewAlert(a.Repo, a.Signal, a.Number, a.OpenedAt));
            return [.. open.Concat(closed)
                .Where(a => period.Contains(a.OpenedAt))
                .DistinctBy(a => (a.Repo.Name.ToUpperInvariant(), a.Signal.Key, a.Number))];
        }
    }
}
