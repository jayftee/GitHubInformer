namespace GitHubInformer.Core;

/// <summary>
/// One row of the Activity table: a Watched Repo, or the totals.
/// </summary>
/// <param name="Repo">The Watched Repo, or <see langword="null"/> for the totals row.</param>
/// <param name="Counts">One count per <see cref="ActivityReport.Columns"/> entry.</param>
/// <param name="Total">Every Activity of the row in the period, whatever its column; rows sort by it.</param>
public sealed record ActivityTableRow(WatchedRepo? Repo, IReadOnlyList<int> Counts, int Total);
