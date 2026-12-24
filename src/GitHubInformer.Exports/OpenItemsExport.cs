using GitHubInformer.Core;

namespace GitHubInformer.Exports;

/// <summary>
/// The Open Items Export: a workbook of what is open now for a repo filter. Sheet "Summary" holds the heatmap's counts
/// per Watched Repo (grouped by Signal, a totals row); sheet "Items" lists every open item with its GitHub link.
/// </summary>
public static class OpenItemsExport
{
    /// <summary>The summary sheet's name.</summary>
    public const string SummarySheetName = "Summary";

    /// <summary>The detail sheet's name.</summary>
    public const string ItemsSheetName = "Items";

    /// <summary>Spelled out in a Summary cell whose Alert Family is Not enabled on the repo.</summary>
    public const string NotEnabled = "Not enabled";

    /// <summary>Spelled out in every Summary cell of a repo that has never been harvested successfully.</summary>
    public const string NoDataYet = "No data yet";

    private static readonly string[] _itemColumns = ["Signal", "Level", "Repo", "Number", "Title", "Link", "Opened", "PR Group"];

    /// <summary>Builds the export from the latest Snapshot.</summary>
    /// <param name="snapshot">The latest Snapshot (unfiltered).</param>
    /// <param name="settings">The shared settings: the Watched Repos and the stale threshold.</param>
    /// <param name="filter">The repo filter.</param>
    /// <param name="now">The export time, which names the file.</param>
    /// <param name="timeZone">The server time zone, used for the file name and every date and time shown.</param>
    /// <returns>The workbook and its file name.</returns>
    public static ExportFile Build(Snapshot snapshot, SharedSettings settings, RepoFilter filter, DateTimeOffset now, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(timeZone);

        var counts = SnapshotCounts.From(snapshot, settings, now, filter);
        var content = WorkbookBuilder.Build(
        [
            Summary(counts, settings, filter, now, timeZone),
            Items(snapshot.For(filter), timeZone),
        ]);
        return new ExportFile(ExportFileName.Open(now, timeZone), content);
    }

    private static SummarySheet Summary(SnapshotCounts counts, SharedSettings settings, RepoFilter filter, DateTimeOffset now, TimeZoneInfo timeZone)
    {
        var columns = HeatmapColumn.All;
        var groups = columns
            .GroupBy(c => c.Family)
            .Select(g => new ExportColumnGroup(g.Key.Label, [.. g.SelectMany(c => c.Levels).Select(g.Key.LevelLabel)]))
            .ToList();

        var withData = Heatmap.From(counts).Rows
            .Select(r => new SummaryRow(r.Repo.Name, [.. r.Cells.Select(c => c.Count is { } n ? ExportValue.Number(n) : ExportValue.Text(NotEnabled))]));
        var noDataYet = counts.NoDataYet
            .Select(r => new SummaryRow(r.Repo.Name, [.. columns.Select(_ => ExportValue.Text(NoDataYet))]));

        return new SummarySheet(SummarySheetName, Scope(counts, settings, filter, now, timeZone), "Repo", groups, [.. withData, .. noDataYet]);
    }

    private static List<string> Scope(SnapshotCounts counts, SharedSettings settings, RepoFilter filter, DateTimeOffset now, TimeZoneInfo timeZone) =>
    [
        "GitHub Informer: open items",
        ExportScope.Harvest("Open as of", "no Harvest yet", counts, timeZone),
        ExportScope.Repos(settings, filter),
        .. ExportScope.Closing(counts, now, timeZone),
    ];

    private static DetailSheet Items(Snapshot snapshot, TimeZoneInfo timeZone)
    {
        var rows = Signal.All
            .SelectMany(signal => snapshot.Repos
                .SelectMany(signal.ItemsOf)
                .OrderBy(i => IndexOf(signal.Levels, i.Level))
                .ThenBy(i => i.Repo.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(i => i.Number)
                .Select(i => ItemRow(signal, i, timeZone)))
            .ToList();
        return new DetailSheet(ItemsSheetName, _itemColumns, rows);
    }

    private static List<ExportValue> ItemRow(Signal signal, DrillDownItem item, TimeZoneInfo timeZone)
    {
        // Malware and Secrets carry no Level; their single Level would only read "Open".
        var level = item.Level == CountLevel.All ? ExportValue.Empty : ExportValue.Text(signal.LevelLabel(item.Level));
        return
        [
            ExportValue.Text(signal.Label),
            level,
            ExportValue.Text(item.Repo.Name),
            ExportValue.Number(item.Number),
            ExportValue.Text(item.Title),
            ExportValue.LinkTo(item.HtmlUrl),
            ExportValue.Date(TimeZoneInfo.ConvertTime(item.OpenedAt, timeZone).DateTime),
            signal == Signal.OpenPrs ? level : ExportValue.Empty,
        ];
    }

    private static int IndexOf(IReadOnlyList<string> levels, string level)
    {
        for (var i = 0; i < levels.Count; i++)
        {
            if (levels[i] == level)
            {
                return i;
            }
        }

        return levels.Count;
    }
}
