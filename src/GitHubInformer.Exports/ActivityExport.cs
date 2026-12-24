using GitHubInformer.Core;

namespace GitHubInformer.Exports;

/// <summary>
/// The Activity Export: a workbook of what the Activity page shows for a period and repo filter. Sheet "Summary" holds
/// the page's per-repo table (its grouped headings and totals row); sheet "Activity" lists every Activity in the period
/// with the feed's columns. Built from the stored data alone, so the dashboard and the Digest attach the same bytes.
/// </summary>
public static class ActivityExport
{
    /// <summary>The summary sheet's name.</summary>
    public const string SummarySheetName = "Summary";

    /// <summary>The detail sheet's name.</summary>
    public const string ActivitySheetName = "Activity";

    private static readonly string[] _activityColumns = ["Repo", "Signal", "Level or PR Group", "Number", "Title", "Link", "Outcome", "Closed", "Who", "Reason", "Comment"];

    /// <summary>Reads the Activity and the latest Snapshot from the store and builds the export for a period.</summary>
    /// <param name="store">The Snapshot store.</param>
    /// <param name="settings">The shared settings: the Watched Repos and the stale threshold.</param>
    /// <param name="kind">The Period Selector choice.</param>
    /// <param name="filter">The repo filter.</param>
    /// <param name="now">The export time, which ends an ongoing period.</param>
    /// <param name="timeZone">The server time zone, whose calendar days make the period.</param>
    /// <param name="cancellationToken">Cancels the reads.</param>
    /// <returns>The workbook and its file name.</returns>
    public static async Task<ExportFile> BuildAsync(
        ISnapshotStore store,
        SharedSettings settings,
        PeriodKind kind,
        RepoFilter filter,
        DateTimeOffset now,
        TimeZoneInfo timeZone,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(store);
        var snapshot = await store.GetLatestSnapshotAsync(cancellationToken).ConfigureAwait(false);
        var report = await ActivityReport.ReadAsync(store, snapshot, settings, kind, filter, now, timeZone, cancellationToken).ConfigureAwait(false);
        return Build(report, snapshot, settings, filter, now, timeZone);
    }

    /// <summary>Builds the export.</summary>
    /// <param name="report">The period's Activity report, as <see cref="ActivityReport.ReadAsync"/> reads it for the same repo filter.</param>
    /// <param name="snapshot">The latest Snapshot (unfiltered), for the scope's last Harvest and stale warning.</param>
    /// <param name="settings">The shared settings: the Watched Repos and the stale threshold.</param>
    /// <param name="filter">The repo filter.</param>
    /// <param name="now">The export time.</param>
    /// <param name="timeZone">The time zone the period was built in, used for the file name and every date and time shown.</param>
    /// <returns>The workbook and its file name.</returns>
    public static ExportFile Build(ActivityReport report, Snapshot snapshot, SharedSettings settings, RepoFilter filter, DateTimeOffset now, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(timeZone);

        var counts = SnapshotCounts.From(snapshot, settings, now, filter);
        var content = WorkbookBuilder.Build(
        [
            Summary(report, counts, settings, filter, now, timeZone),
            new DetailSheet(ActivitySheetName, _activityColumns, [.. report.Items.Select(a => ActivityRow(a, timeZone))]),
        ]);
        return new ExportFile(ExportFileName.Activity(report.Period, timeZone), content);
    }

    private static SummarySheet Summary(ActivityReport report, SnapshotCounts counts, SharedSettings settings, RepoFilter filter, DateTimeOffset now, TimeZoneInfo timeZone)
    {
        var groups = report.Groups.Select(g => new ExportColumnGroup(g.Label, [.. g.Columns.Select(c => c.Label)])).ToList();
        var rows = report.Rows.Select(r => new SummaryRow(r.Repo!.Name, Numbers(r))).ToList();
        return new SummarySheet(SummarySheetName, Scope(report, counts, settings, filter, now, timeZone), "Repo", groups, rows)
        {
            Totals = Numbers(report.Totals),
        };
    }

    private static List<ExportValue> Numbers(ActivityTableRow row) => [.. row.Counts.Select(ExportValue.Number)];

    private static List<string> Scope(ActivityReport report, SnapshotCounts counts, SharedSettings settings, RepoFilter filter, DateTimeOffset now, TimeZoneInfo timeZone)
    {
        var scope = new List<string>
        {
            "GitHub Informer: activity",
            $"Period: {report.Period.Label}, {report.Period.Describe(timeZone)}",
        };
        if (report.KeptSinceNote(timeZone) is { } keptSinceNote)
        {
            scope.Add(keptSinceNote);
        }

        scope.Add(ExportScope.Repos(settings, filter));
        scope.Add(ExportScope.Harvest("Last Harvest", "none yet", counts, timeZone));
        scope.AddRange(ExportScope.Closing(counts, now, timeZone));
        return scope;
    }

    private static List<ExportValue> ActivityRow(Activity activity, TimeZoneInfo timeZone) =>
    [
        ExportValue.Text(activity.Repo.Name),
        ExportValue.Text(ActivityLayout.SignalLabel(activity.Signal)),
        ExportValue.Text(ActivityLayout.LevelLabel(activity)),
        ExportValue.Number(activity.Number),
        ExportValue.Text(activity.Title),
        ExportValue.LinkTo(activity.HtmlUrl),
        ExportValue.Text(ActivityLayout.OutcomeLabel(activity.Outcome)),
        ExportValue.Timestamp(TimeZoneInfo.ConvertTime(activity.ClosedAt, timeZone).DateTime),
        ExportValue.TextOrEmpty(activity.Actor),
        ExportValue.TextOrEmpty(string.IsNullOrWhiteSpace(activity.Reason) ? null : ActivityLayout.ReasonLabel(activity.Reason)),
        ExportValue.TextOrEmpty(activity.Comment),
    ];
}
