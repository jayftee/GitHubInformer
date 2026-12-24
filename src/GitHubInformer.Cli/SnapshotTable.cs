using System.Globalization;
using System.Text;
using GitHubInformer.Core;

namespace GitHubInformer.Cli;

/// <summary>
/// Formats Snapshot counts as a plain-text console table: a totals row, then one row per Watched Repo in <see cref="RepoOrder"/> on every column,
/// with one column per family and level found in the counts, in <see cref="Signal.All"/> order.
/// </summary>
public static class SnapshotTable
{
    private const string TimeFormat = "yyyy-MM-dd HH:mm";
    private const string Missing = "—";

    /// <summary>Formats the counts.</summary>
    /// <param name="counts">The Snapshot counts.</param>
    /// <param name="staleWarningAfterMinutes">The stale threshold, named in the stale warning.</param>
    /// <returns>The table and its freshness lines, ending with a new line.</returns>
    public static string Format(SnapshotCounts counts, int staleWarningAfterMinutes)
    {
        ArgumentNullException.ThrowIfNull(counts);
        var text = new StringBuilder();
        text.AppendLine(CultureInfo.InvariantCulture, $"Last harvested: {(counts.LastHarvestedAt is { } last ? $"{FormatTime(last)} {HarvestTime.ZoneAbbreviation(last, TimeZoneInfo.Local)}" : "never")}");
        if (counts.IsStale)
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"WARNING: data may be out of date (no Harvest in the last {staleWarningAfterMinutes} minutes).");
        }

        var noDataYet = counts.Repos.Where(r => r.State == RepoState.NoDataYet).ToList();
        if (noDataYet.Count > 0)
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"No data yet: {string.Join(", ", noDataYet.Select(r => r.Repo.Name))}");
        }

        foreach (var repo in counts.Repos)
        {
            if (repo.Failure is { } failure)
            {
                text.AppendLine(CultureInfo.InvariantCulture, $"Failed {repo.Repo.Name} at {FormatTime(failure.FailedAt)}: {failure.Error}");
            }
        }

        if (counts.Coverage.Count > 0)
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"Enabled in: {string.Join(", ", counts.Coverage.Select(c => FormattableString.Invariant($"{Signal.LabelOf(c.Family)} {c.Enabled}/{c.Of}")))}");
        }

        foreach (var repo in counts.Repos.Where(r => r.NotEnabledFamilies.Count > 0))
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"Not enabled on {repo.Repo.Name}: {string.Join(", ", repo.NotEnabledFamilies)} (shown as {Missing}, excluded from totals)");
        }

        text.AppendLine();

        // Columns are whatever family/level pairs the counts hold, in Signal.All and Level order (unknown pairs last).
        var columns = counts.Totals.Concat(counts.Repos.SelectMany(r => r.Counts))
            .Select(c => (c.Family, c.Level))
            .Distinct()
            .OrderBy(DisplayIndex)
            .ToList();

        var rows = new List<string[]> { Row("Watched Repo", columns.Select(c => c.Family), "Last harvested", "State") };
        if (columns.Any(c => c.Level != CountLevel.All))
        {
            rows.Add(Row(string.Empty, columns.Select(c => c.Level == CountLevel.All ? string.Empty : c.Level), string.Empty, string.Empty));
        }

        var headerRows = rows.Count;
        rows.Add(Row("Total", columns.Select(c => CountOf(counts.Totals, c) ?? "0"), string.Empty, string.Empty));
        var repos = RepoOrder.Sort(
            counts.Repos,
            r => r.Repo.Name,
            r => r.State == RepoState.NoDataYet ? null : [.. columns.Select(c => r.Counts.FirstOrDefault(s => s.Family == c.Family && s.Level == c.Level)?.Count)]);
        rows.AddRange(repos.Select(r => Row(
            r.Repo.Name,
            columns.Select(c => r.State == RepoState.NoDataYet ? Missing : CountOf(r.Counts, c) ?? Missing),
            FormatTime(r.LastHarvestedAt) ?? string.Empty,
            StateLabel(r.State))));

        var widths = Enumerable.Range(0, rows[0].Length).Select(i => rows.Max(row => row[i].Length)).ToList();
        for (var i = 0; i < rows.Count; i++)
        {
            text.AppendLine(FormatRow(rows[i], widths));
            if (i == headerRows - 1)
            {
                text.AppendLine(string.Join("-+-", widths.Select(w => new string('-', w))));
            }
        }

        return text.ToString();
    }

    private static string[] Row(string repo, IEnumerable<string> cells, string lastHarvested, string state) =>
        [repo, .. cells, lastHarvested, state];

    private static string FormatRow(string[] cells, List<int> widths)
    {
        var last = cells.Length - 1;
        var padded = cells.Select((cell, i) => i == 0 || i >= last - 1 ? cell.PadRight(widths[i]) : cell.PadLeft(widths[i]));
        return string.Join(" | ", padded).TrimEnd();
    }

    private static string? CountOf(IEnumerable<SignalCount> counts, (string Family, string Level) column) =>
        counts.FirstOrDefault(c => c.Family == column.Family && c.Level == column.Level)?.Count.ToString(CultureInfo.InvariantCulture);

    private static int DisplayIndex((string Family, string Level) column)
    {
        var order = Signal.All.SelectMany(s => s.Levels.Select(l => (s.CountFamily, Level: l))).ToList();
        var index = order.IndexOf((column.Family, column.Level));
        return index < 0 ? int.MaxValue : index;
    }

    private static string? FormatTime(DateTimeOffset? time) =>
        time?.ToLocalTime().ToString(TimeFormat, CultureInfo.InvariantCulture);

    private static string StateLabel(RepoState state) => state switch
    {
        RepoState.Stale => "stale",
        RepoState.NoDataYet => "No data yet",
        _ => string.Empty,
    };
}
