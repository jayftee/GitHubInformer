namespace GitHubInformer.Core;

/// <summary>
/// The current signals GitHub reports for one Watched Repo.
/// </summary>
/// <param name="OpenPrs">Every open pull request on the repo.</param>
public sealed record RepoSignals(IReadOnlyList<OpenPr> OpenPrs)
{
    /// <summary>Gets the open Dependabot Alerts, excluding Malware Alerts.</summary>
    public IReadOnlyList<DependabotAlert> DependabotAlerts { get; init; } = [];

    /// <summary>Gets the open Malware Alerts.</summary>
    public IReadOnlyList<MalwareAlert> MalwareAlerts { get; init; } = [];

    /// <summary>Gets the open Code Quality Alerts.</summary>
    public IReadOnlyList<CodeQualityAlert> CodeQualityAlerts { get; init; } = [];

    /// <summary>Gets the open Secret Scanning Alerts, default and generic secret types together.</summary>
    public IReadOnlyList<SecretScanningAlert> SecretScanningAlerts { get; init; } = [];

    /// <summary>Gets the items that closed since the retention start, as Activity.</summary>
    public IReadOnlyList<Activity> Activity { get; init; } = [];

    /// <summary>Gets the Alert Families (<see cref="CountFamily"/> names) GitHub reports as not enabled or not set up on this repo.</summary>
    public IReadOnlyList<string> NotEnabledFamilies { get; init; } = [];

    /// <summary>Gets the counts kept as this repo's Daily Counts, one per family and level; families that are Not enabled are omitted.</summary>
    public IReadOnlyList<SignalCount> Counts => [.. AllCounts().Where(c => IsEnabled(c.Family))];

    /// <summary>Whether the Alert Family is enabled on this repo.</summary>
    /// <param name="family">A <see cref="CountFamily"/> name.</param>
    /// <returns><see langword="false"/> when the family is Not enabled.</returns>
    public bool IsEnabled(string family) => !NotEnabledFamilies.Contains(family, StringComparer.Ordinal);

    /// <summary>Views the open items as the repo's Snapshot, so each <see cref="Signal.ItemsOf"/> lists them.</summary>
    /// <param name="repo">The Watched Repo.</param>
    /// <param name="harvestedAt">When the signals were harvested.</param>
    /// <returns>The repo's Snapshot.</returns>
    public RepoSnapshot ToSnapshot(WatchedRepo repo, DateTimeOffset harvestedAt) => new(repo, harvestedAt, OpenPrs)
    {
        DependabotAlerts = DependabotAlerts,
        MalwareAlerts = MalwareAlerts,
        CodeQualityAlerts = CodeQualityAlerts,
        SecretScanningAlerts = SecretScanningAlerts,
        NotEnabledFamilies = NotEnabledFamilies,
    };

    private SignalCount[] AllCounts() =>
    [
        .. Enum.GetValues<PrGroup>().Select(g => new SignalCount(CountFamily.OpenPr, g.ToString(), OpenPrs.Count(p => p.Group == g))),
        .. Enum.GetValues<Severity>().Select(s => new SignalCount(CountFamily.Dependabot, s.ToString(), DependabotAlerts.Count(a => a.Severity == s))),
        new(CountFamily.Malware, CountLevel.All, MalwareAlerts.Count),
        .. Enum.GetValues<CodeQualityLevel>().Select(l => new SignalCount(CountFamily.CodeQuality, l.ToString(), CodeQualityAlerts.Count(a => a.Level == l))),
        new(CountFamily.SecretScanning, CountLevel.All, SecretScanningAlerts.Count),
    ];
}
