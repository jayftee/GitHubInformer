using System.Globalization;
using GitHubInformer.Core;

namespace GitHubInformer.Components;

/// <summary>
/// What a <see cref="CountTable"/> shows: one column per level of a Signal, and rows of counts. Built for one Signal's drill-down.
/// </summary>
/// <param name="Columns">The count columns, in level order.</param>
/// <param name="Rows">The rows, one per Watched Repo.</param>
public sealed record CountTableModel(IReadOnlyList<CountColumn> Columns, IReadOnlyList<CountRow> Rows)
{
    /// <summary>Gets a value indicating whether a Total column sums each row.</summary>
    public bool ShowRowTotal { get; init; }

    /// <summary>Gets a value indicating whether each row shows its last-harvested time and stale marker.</summary>
    public bool ShowLastHarvested { get; init; }

    /// <summary>Gets the text shown for a zero count.</summary>
    public string ZeroText { get; init; } = "0";

    /// <summary>Builds a drill-down's counts-by-repo table: every level of its family, a row total and each repo's last-harvested time.</summary>
    /// <param name="drillDown">The drill-down.</param>
    /// <param name="query">The current dashboard state; level headers link to the drill-down narrowed to that level.</param>
    /// <returns>The table.</returns>
    public static CountTableModel ForDrillDown(DrillDown drillDown, DashboardQuery query)
    {
        ArgumentNullException.ThrowIfNull(drillDown);
        ArgumentNullException.ThrowIfNull(query);
        var family = drillDown.Family;
        var columns = drillDown.Levels
            .Select(l => new CountColumn(family, l) { Href = query.DrillDownHref(family, l), Emphasized = query.Levels.Contains(l) })
            .ToList();
        var rows = drillDown.Rows.Select(r => new CountRow(r.Repo.Name, [.. r.Counts.Select(c => new CountCell(c))])
        {
            State = r.State,
            LastHarvestedAt = r.LastHarvestedAt,
            StaleReason = r.Failure?.Error,
            RowTotal = r.State == RepoState.NoDataYet || r.NotEnabled ? null : r.Total,
            Note = r.State == RepoState.NoDataYet ? NoDataYetNote(r.Failure)
                : r.NotEnabled ? $"— {family.Label} not enabled on this repo"
                : null,
        });
        return new CountTableModel(columns, [.. rows]) { ShowRowTotal = true, ShowLastHarvested = true, ZeroText = "·" };
    }

    /// <summary>Formats a count, using <see cref="ZeroText"/> for zero.</summary>
    /// <param name="count">The count.</param>
    /// <returns>The text.</returns>
    public string FormatCount(int count) => count == 0 ? ZeroText : count.ToString("N0", CultureInfo.InvariantCulture);

    private static string NoDataYetNote(RepoFailure? failure) =>
        failure is null ? "No data yet" : $"No data yet: {failure.Error}";
}
