using GitHubInformer.Core;

namespace GitHubInformer.Components;

/// <summary>
/// One count column of a <see cref="CountTableModel"/>.
/// </summary>
/// <param name="Family">The Signal.</param>
/// <param name="Level">The level, one of <see cref="Signal.Levels"/>.</param>
public sealed record CountColumn(Signal Family, string Level)
{
    /// <summary>Gets where the column header links to, if anywhere.</summary>
    public string? Href { get; init; }

    /// <summary>Gets a value indicating whether the header is emphasized, e.g. the drill-down's selected level.</summary>
    public bool Emphasized { get; init; }

    /// <summary>Gets the level's display name (<see cref="Signal.LevelLabel"/>); single-Level Signals' only Level reads "Open".</summary>
    public string LevelLabel => Family.LevelLabel(Level);
}
