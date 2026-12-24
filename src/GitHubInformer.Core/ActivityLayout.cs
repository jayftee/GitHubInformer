namespace GitHubInformer.Core;

/// <summary>
/// What the Activity page, and the Activity Export, show: the table's column groups and the KPI tiles, in display order,
/// and the display names of Signals and outcomes. A new Alert Family's Activity joins by adding its columns and tiles here.
/// </summary>
public static class ActivityLayout
{
    private static readonly Dictionary<ActivityOutcome, string> _outcomeLabels = new()
    {
        [ActivityOutcome.Remediated] = "Remediated",
        [ActivityOutcome.Dismissed] = "Dismissed",
        [ActivityOutcome.AutoDismissed] = "Auto-dismissed",
        [ActivityOutcome.Merged] = "Merged",
        [ActivityOutcome.ClosedNotMerged] = "Closed (not merged)",
    };

    /// <summary>Gets the Alert Families, in the Remediated tile's order: what New alerts and Net change count.</summary>
    public static IReadOnlyList<Signal> AlertFamilies { get; } = [Signal.Dependabot, Signal.CodeQuality, Signal.Malware, Signal.Secrets];

    /// <summary>Gets alerts remediated, by Alert Family (and Level where it has several), with a total of every Remediated Activity.</summary>
    public static ActivityColumnGroup Remediated { get; } = ActivityColumnGroup.WithTotal(
        "remediated",
        "Remediated",
        IsRemediated,
        [
            .. ActivityColumnGroup.LevelColumns("remediated", Signal.Dependabot, IsRemediated),
            .. ActivityColumnGroup.LevelColumns("remediated", Signal.CodeQuality, IsRemediated),
            RemediatedColumn(Signal.Malware),
            RemediatedColumn(Signal.Secrets),
        ]);

    /// <summary>Gets alerts dismissed by a person without a comment: undocumented risk acceptance.</summary>
    public static ActivityColumn DismissedWithoutComment { get; } =
        new("dismissed-no-comment", "Without comment", a => a.IsDismissedWithoutComment);

    /// <summary>Gets Dependabot alerts closed by a rule: shown with the dismissals, but not counted in their total.</summary>
    public static ActivityColumn AutoDismissed { get; } =
        new("dismissed-auto", "Auto-dismissed", a => a.Outcome == ActivityOutcome.AutoDismissed);

    /// <summary>
    /// Gets alerts dismissed by a person, by reason, then those without a comment, with a total of every Dismissed
    /// Activity, then the Auto-dismissed ones, which the total leaves out.
    /// </summary>
    public static ActivityColumnGroup Dismissed { get; } = WithAutoDismissed(ActivityColumnGroup.WithTotal(
        "dismissed",
        "Dismissed",
        a => a.Outcome == ActivityOutcome.Dismissed,
        DismissedColumn("false_positive", "False positive"),
        DismissedColumn("wont_fix", "Won't fix"),
        DismissedColumn("used_in_tests", "Used in tests"),
        DismissedColumn("pattern_deleted", "Pattern deleted"),
        DismissedColumn("pattern_edited", "Pattern edited"),
        DismissedColumn("mitigated", "Mitigated"),
        DismissedColumn("fix_started", "Fix started"),
        DismissedColumn("inaccurate", "Inaccurate"),
        DismissedColumn("no_bandwidth", "No bandwidth"),
        DismissedColumn("not_used", "Not used"),
        DismissedColumn("tolerable_risk", "Tolerable risk"),
        DismissedWithoutComment));

    /// <summary>Gets PRs merged, by PR Group, with a total.</summary>
    public static ActivityColumnGroup PrsMerged { get; } =
        ActivityColumnGroup.ByLevel("merged", "PRs merged", Signal.OpenPrs, a => a.Outcome == ActivityOutcome.Merged);

    /// <summary>Gets PRs closed without merging, by PR Group, with a total.</summary>
    public static ActivityColumnGroup PrsClosed { get; } =
        ActivityColumnGroup.ByLevel("closed", "PRs closed (not merged)", Signal.OpenPrs, a => a.Outcome == ActivityOutcome.ClosedNotMerged);

    /// <summary>Gets the alerts of every Alert Family opened in the period, whether still open or since closed; PRs are left out.</summary>
    public static ActivityColumnGroup NewAlerts { get; } =
        new("new", "New alerts", [new ActivityColumn("new-alerts", "Opened", _ => false) { CountsNewAlerts = true }]);

    /// <summary>Gets the table's column groups, in display order.</summary>
    public static IReadOnlyList<ActivityColumnGroup> Groups { get; } = [Remediated, PrsMerged, PrsClosed, Dismissed, NewAlerts];

    /// <summary>Gets the KPI tiles, in display order.</summary>
    public static IReadOnlyList<ActivityTileDefinition> Tiles { get; } =
    [
        new("remediated", "Remediated", Remediated.Total, BreakdownBySignal([.. AlertFamilies])),
        new("dismissed", "Dismissed", Dismissed.Total, activity => FormattableString.Invariant($"Without comment {activity.Count(DismissedWithoutComment.Matches)}")),
        new("prs-merged", "PRs merged", PrsMerged.Total, BreakdownByLevel(Signal.OpenPrs)),
    ];

    /// <summary>
    /// Builds the tiles that follow <see cref="Tiles"/>: New alerts, by Alert Family, and Net change (New alerts minus
    /// the alerts Remediated, Dismissed or Auto-dismissed), green when negative and red when positive.
    /// </summary>
    /// <param name="newAlerts">The Alert Family of each alert opened in the period.</param>
    /// <param name="activity">The Activity in the period, already narrowed to the repo filter.</param>
    /// <returns>The two tiles; neither links to the feed.</returns>
    public static IReadOnlyList<ActivityTile> FlowTiles(IReadOnlyList<Signal> newAlerts, IEnumerable<Activity> activity)
    {
        ArgumentNullException.ThrowIfNull(newAlerts);
        ArgumentNullException.ThrowIfNull(activity);
        var closed = activity.Count(ClosesAlert);
        var net = newAlerts.Count - closed;
        return
        [
            new("new-alerts", "New alerts", newAlerts.Count, string.Join(" · ", AlertFamilies.Select(s => FormattableString.Invariant($"{s.Label} {newAlerts.Count(n => n == s)}"))), null),
            new("net-change", "Net change", net, FormattableString.Invariant($"New {newAlerts.Count} − closed {closed}"), null)
            {
                Trend = net switch
                {
                    < 0 => ActivityTrend.Shrinking,
                    > 0 => ActivityTrend.Growing,
                    _ => ActivityTrend.Neutral,
                },
            },
        ];
    }

    /// <summary>Tells whether an Activity closes an alert: Remediated, Dismissed or Auto-dismissed, which Net change subtracts.</summary>
    /// <param name="activity">The Activity.</param>
    /// <returns><see langword="true"/> for an alert's Activity; <see langword="false"/> for a PR's.</returns>
    public static bool ClosesAlert(Activity activity)
    {
        ArgumentNullException.ThrowIfNull(activity);
        return activity.Outcome is ActivityOutcome.Remediated or ActivityOutcome.Dismissed or ActivityOutcome.AutoDismissed;
    }

    /// <summary>Gets a Signal's name in the activity feed: <c>PR</c> for pull requests, otherwise its <see cref="Signal.Label"/>.</summary>
    /// <param name="signal">The Signal.</param>
    /// <returns>The name.</returns>
    public static string SignalLabel(Signal signal)
    {
        ArgumentNullException.ThrowIfNull(signal);
        return signal == Signal.OpenPrs ? "PR" : signal.Label;
    }

    /// <summary>Gets an outcome's display name, e.g. <c>Closed (not merged)</c>.</summary>
    /// <param name="outcome">The outcome.</param>
    /// <returns>The name.</returns>
    public static string OutcomeLabel(ActivityOutcome outcome) => _outcomeLabels.GetValueOrDefault(outcome, outcome.ToString());

    /// <summary>Gets an Activity's Level in the activity feed: its Severity or PR Group, or its Signal's name for a single-Level Signal (Malware, Secrets).</summary>
    /// <param name="activity">The Activity.</param>
    /// <returns>The name, e.g. <c>Critical</c>, <c>AI Garage</c> or <c>Malware</c>.</returns>
    public static string LevelLabel(Activity activity)
    {
        ArgumentNullException.ThrowIfNull(activity);
        return activity.Level == CountLevel.All ? activity.Signal.Label : activity.Signal.LevelLabel(activity.Level);
    }

    /// <summary>Gets a dismissal reason's display name: its Dismissed column's label, e.g. <c>Won't fix</c> for <c>wont_fix</c>, otherwise the reason with spaces for underscores.</summary>
    /// <param name="reason">The reason as GitHub reports it.</param>
    /// <returns>The name.</returns>
    public static string ReasonLabel(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        var key = $"dismissed-{ReasonKey(reason)}";
        return Dismissed.Columns.FirstOrDefault(c => string.Equals(c.Key, key, StringComparison.OrdinalIgnoreCase))?.Label
            ?? reason.Trim().Replace('_', ' ');
    }

    /// <summary>Builds a breakdown line counting Activity of each of some Signals, e.g. <c>Vulnerability 3 · Secrets 1</c>.</summary>
    /// <param name="signals">The Signals, in display order.</param>
    /// <returns>The breakdown builder.</returns>
    public static Func<IReadOnlyList<Activity>, string?> BreakdownBySignal(params Signal[] signals) =>
        activity => string.Join(" · ", signals.Select(s => FormattableString.Invariant($"{s.Label} {activity.Count(a => a.Signal == s)}")));

    /// <summary>Builds a breakdown line counting Activity at each of a Signal's Levels, e.g. <c>Dependabot 2 · AI Garage 1 · Other automation 0 · Human 1</c>.</summary>
    /// <param name="signal">The Signal whose Levels split the count.</param>
    /// <returns>The breakdown builder.</returns>
    public static Func<IReadOnlyList<Activity>, string?> BreakdownByLevel(Signal signal)
    {
        ArgumentNullException.ThrowIfNull(signal);
        return activity => string.Join(
            " · ",
            signal.Levels.Select(level => FormattableString.Invariant($"{signal.LevelLabel(level)} {activity.Count(a => a.Signal == signal && a.Level == level)}")));
    }

    private static bool IsRemediated(Activity activity) => activity.Outcome == ActivityOutcome.Remediated;

    // The Dismissed total is not the last column: Auto-dismissed follows it.
    private static ActivityColumnGroup WithAutoDismissed(ActivityColumnGroup group) =>
        group with { Columns = [.. group.Columns, AutoDismissed], Total = group.Total };

    // One Remediated column for a single-Level Signal, e.g. Secrets.
    private static ActivityColumn RemediatedColumn(Signal signal) =>
        new($"remediated-{signal.Key}", signal.Label, a => a.Signal == signal && IsRemediated(a));

    // One Dismissed column per reason, across Alert Families: GitHub spells a reason "false_positive" or "false positive"
    // depending on the family, so reasons are compared by their key, e.g. "false-positive", ignoring case.
    private static ActivityColumn DismissedColumn(string reason, string label)
    {
        var key = ReasonKey(reason);
        return new($"dismissed-{key}", label, a => a.Outcome == ActivityOutcome.Dismissed && a.Reason is not null && string.Equals(ReasonKey(a.Reason), key, StringComparison.OrdinalIgnoreCase));
    }

    private static string ReasonKey(string reason) =>
        reason.Trim().Replace("'", string.Empty, StringComparison.Ordinal).Replace(' ', '-').Replace('_', '-');
}
