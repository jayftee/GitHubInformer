namespace GitHubInformer.Core;

/// <summary>
/// One count column of the Activity table: the Activity it counts, under a group heading.
/// </summary>
/// <param name="Key">The column's URL key, unique across the table, e.g. <c>merged-Dependabot</c>; the feed filter uses it, case-insensitive.</param>
/// <param name="Label">The column heading under its group, e.g. <c>Dependabot</c>.</param>
/// <param name="Matches">Tells whether the column counts an Activity.</param>
public sealed record ActivityColumn(string Key, string Label, Func<Activity, bool> Matches)
{
    /// <summary>
    /// Gets the heading the dashboard table shows, which may break onto a second line at a <c>\n</c>
    /// (e.g. <c>Vulnerability\ncritical</c>, as on the Overview heatmap); <see cref="Label"/> unless set.
    /// </summary>
    public string Heading { get; init; } = Label;

    /// <summary>
    /// Gets a value indicating whether the column counts the alerts opened in the period, open or since closed, rather
    /// than the Activity it matches. Its cells don't link to the feed, which lists only Activity.
    /// </summary>
    public bool CountsNewAlerts { get; init; }
}
