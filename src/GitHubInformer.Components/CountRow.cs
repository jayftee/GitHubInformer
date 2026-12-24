using GitHubInformer.Core;

namespace GitHubInformer.Components;

/// <summary>
/// One row of a <see cref="CountTableModel"/>: one Watched Repo.
/// </summary>
/// <param name="Label">The row header: the repo name.</param>
/// <param name="Cells">One cell per column; empty when <see cref="Note"/> replaces them.</param>
public sealed record CountRow(string Label, IReadOnlyList<CountCell> Cells)
{
    /// <summary>Gets how current the repo's counts are.</summary>
    public RepoState State { get; init; } = RepoState.Current;

    /// <summary>Gets when the repo was last harvested.</summary>
    public DateTimeOffset? LastHarvestedAt { get; init; }

    /// <summary>Gets the error behind a stale row, if known.</summary>
    public string? StaleReason { get; init; }

    /// <summary>Gets a note that replaces the counts, such as "No data yet".</summary>
    public string? Note { get; init; }

    /// <summary>Gets the row's total, shown when the table has a Total column.</summary>
    public int? RowTotal { get; init; }
}
