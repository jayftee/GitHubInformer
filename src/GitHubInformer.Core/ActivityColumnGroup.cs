namespace GitHubInformer.Core;

/// <summary>
/// A group of Activity table columns under one heading, e.g. <c>PRs merged</c> split by PR Group with a total.
/// </summary>
/// <param name="Key">The group's key, e.g. <c>merged</c>; its columns' keys start with it.</param>
/// <param name="Label">The group heading.</param>
/// <param name="Columns">The columns, in display order.</param>
public sealed record ActivityColumnGroup(string Key, string Label, IReadOnlyList<ActivityColumn> Columns)
{
    /// <summary>Gets the group's Total column: its last column, unless set to another one (e.g. Dismissed, followed by Auto-dismissed).</summary>
    public ActivityColumn Total { get; init; } = Columns[^1];

    /// <summary>
    /// Builds the columns counting one Signal's Activity at each of its Levels, in a group spanning several Signals,
    /// labelled e.g. <c>Vulnerability Critical</c> and headed like the heatmap, e.g. <c>Vulnerability\ncritical</c>.
    /// </summary>
    /// <param name="key">The group's key; columns are keyed <c>{key}-{signal}-{level}</c>, e.g. <c>remediated-dependabot-Critical</c>.</param>
    /// <param name="signal">The Signal.</param>
    /// <param name="matches">Which of the Signal's Activity the columns count, e.g. Remediated.</param>
    /// <returns>The columns, in Level order.</returns>
    public static IReadOnlyList<ActivityColumn> LevelColumns(string key, Signal signal, Func<Activity, bool> matches)
    {
        ArgumentNullException.ThrowIfNull(signal);
        ArgumentNullException.ThrowIfNull(matches);
        return
        [
            .. signal.Levels.Select(level => new ActivityColumn($"{key}-{signal.Key}-{level}", $"{signal.Label} {signal.LevelLabel(level)}", a => a.Signal == signal && a.Level == level && matches(a))
            {
                Heading = HeatmapColumn.HeadingOf(signal, level),
            }),
        ];
    }

    /// <summary>
    /// Builds a group with one column per Level of a Signal, then a Total column, each counting the Activity of that Signal
    /// that a predicate keeps.
    /// </summary>
    /// <param name="key">The group's key; columns are keyed <c>{key}-{level}</c>, e.g. <c>merged-AiGarage</c>, and <c>{key}-total</c>.</param>
    /// <param name="label">The group heading.</param>
    /// <param name="signal">The Signal whose Levels make the columns.</param>
    /// <param name="matches">Which of the Signal's Activity the group counts, e.g. Merged.</param>
    /// <returns>The group.</returns>
    public static ActivityColumnGroup ByLevel(string key, string label, Signal signal, Func<Activity, bool> matches)
    {
        ArgumentNullException.ThrowIfNull(signal);
        ArgumentNullException.ThrowIfNull(matches);
        bool InGroup(Activity a) => a.Signal == signal && matches(a);
        return new(
            key,
            label,
            [
                .. signal.Levels.Select(level => new ActivityColumn($"{key}-{level}", signal.LevelLabel(level), a => InGroup(a) && a.Level == level)),
                new ActivityColumn($"{key}-total", "Total", InGroup),
            ]);
    }

    /// <summary>
    /// Builds a group from columns that may span several Signals, then a Total column counting every Activity a predicate
    /// keeps, e.g. every Remediated alert whatever its family.
    /// </summary>
    /// <param name="key">The group's key; the Total column is keyed <c>{key}-total</c>.</param>
    /// <param name="label">The group heading.</param>
    /// <param name="total">Which Activity the Total column counts.</param>
    /// <param name="columns">The columns before the Total, in display order.</param>
    /// <returns>The group.</returns>
    public static ActivityColumnGroup WithTotal(string key, string label, Func<Activity, bool> total, params ActivityColumn[] columns) =>
        new(key, label, [.. columns, new ActivityColumn($"{key}-total", "Total", total)]);
}
