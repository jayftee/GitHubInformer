namespace GitHubInformer.Core;

/// <summary>
/// The order Watched Repos are listed in wherever counts are shown per repo (the heatmap, the Cli's snapshot table): like a
/// SQL <c>ORDER BY</c> on every displayed column in display order, each descending, then by repo name.
/// </summary>
public static class RepoOrder
{
    /// <summary>Sorts rows by their counts, column by column, then by name.</summary>
    /// <typeparam name="T">The row type.</typeparam>
    /// <param name="rows">The rows.</param>
    /// <param name="name">The row's repo name, the final tie-breaker (case-insensitive).</param>
    /// <param name="counts">
    /// The row's counts in display order, a <see langword="null"/> count for a Not enabled cell (sorted below zero);
    /// <see langword="null"/> for a No data yet row, which goes after every row with data.
    /// </param>
    /// <returns>The rows, sorted.</returns>
    public static IReadOnlyList<T> Sort<T>(IEnumerable<T> rows, Func<T, string> name, Func<T, IReadOnlyList<int?>?> counts)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(counts);
        return
        [
            .. rows
                .Select(r => (Row: r, Counts: counts(r)))
                .OrderBy(r => r.Counts is null)
                .ThenBy(r => r.Counts, Comparer<IReadOnlyList<int?>?>.Create(CompareDescending))
                .ThenBy(r => name(r.Row), StringComparer.OrdinalIgnoreCase)
                .Select(r => r.Row),
        ];
    }

    // The first column that differs decides, the larger count first; Not enabled (null) counts as -1.
    private static int CompareDescending(IReadOnlyList<int?>? x, IReadOnlyList<int?>? y)
    {
        if (x is null || y is null)
        {
            return 0;
        }

        for (var i = 0; i < Math.Min(x.Count, y.Count); i++)
        {
            var order = (y[i] ?? -1).CompareTo(x[i] ?? -1);
            if (order != 0)
            {
                return order;
            }
        }

        return 0;
    }
}
