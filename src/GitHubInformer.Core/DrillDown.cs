namespace GitHubInformer.Core;

/// <summary>
/// The drill-down read model for one Signal: every Level per Watched Repo, and the items behind the counts.
/// </summary>
/// <param name="Family">The Signal.</param>
/// <param name="SelectedLevels">The Levels the item list is narrowed to, in <see cref="Signal.Levels"/> order; empty for every Level.</param>
/// <param name="Rows">One row per Watched Repo the filter keeps, in configuration order.</param>
/// <param name="Items">The items, most severe Level first, then by repo and number.</param>
public sealed record DrillDown(Signal Family, IReadOnlyList<string> SelectedLevels, IReadOnlyList<DrillDownRow> Rows, IReadOnlyList<DrillDownItem> Items)
{
    /// <summary>Gets the Signal's Levels, the table's columns.</summary>
    public IReadOnlyList<string> Levels => Family.Levels;

    /// <summary>Builds the drill-down from the latest Snapshot.</summary>
    /// <param name="snapshot">The latest Snapshot (unfiltered).</param>
    /// <param name="settings">The shared settings, for the Watched Repos.</param>
    /// <param name="filter">The repo filter.</param>
    /// <param name="family">The Signal.</param>
    /// <param name="levelNames">The Levels to narrow items to; none (or only unknown ones) for every Level.</param>
    /// <param name="now">The current time.</param>
    /// <returns>The drill-down.</returns>
    public static DrillDown From(Snapshot snapshot, SharedSettings settings, RepoFilter filter, Signal family, IEnumerable<string>? levelNames, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(family);

        var counts = SnapshotCounts.From(snapshot, settings, now);
        var rows = counts.Repos
            .Where(r => filter.Includes(r.Repo))
            .Select(r =>
            {
                var notEnabled = r.NotEnabledFamilies.Contains(family.CountFamily, StringComparer.Ordinal);
                return new DrillDownRow(r.Repo, r.State, r.LastHarvestedAt, notEnabled ? [] : LevelCounts(r, family))
                {
                    NotEnabled = notEnabled,
                    Failure = r.Failure,
                };
            })
            .ToList();

        var levels = family.FindLevels(levelNames ?? []);
        var items = snapshot.Repos
            .Where(r => filter.Includes(r.Repo))
            .SelectMany(family.ItemsOf)
            .Where(i => levels.Count == 0 || levels.Contains(i.Level))
            .OrderBy(i => family.Levels.ToList().IndexOf(i.Level))
            .ThenBy(i => i.Repo.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.Number)
            .ToList();

        return new DrillDown(family, levels, rows, items);
    }

    private static int[] LevelCounts(RepoCounts repo, Signal family) =>
        repo.State == RepoState.NoDataYet
            ? []
            : [.. family.Levels.Select(l => repo.Counts.Where(c => c.Family == family.CountFamily && c.Level == l).Sum(c => c.Count))];
}
