namespace GitHubInformer.Core;

/// <summary>
/// One Watched Repo's part of the latest Snapshot.
/// </summary>
/// <param name="Repo">The Watched Repo.</param>
/// <param name="LastHarvestedAt">When this repo was last harvested.</param>
/// <param name="OpenPrs">Its open pull requests.</param>
public sealed record RepoSnapshot(WatchedRepo Repo, DateTimeOffset LastHarvestedAt, IReadOnlyList<OpenPr> OpenPrs)
{
    /// <summary>Gets the repo's open Dependabot Alerts, excluding Malware Alerts.</summary>
    public IReadOnlyList<DependabotAlert> DependabotAlerts { get; init; } = [];

    /// <summary>Gets the repo's open Malware Alerts.</summary>
    public IReadOnlyList<MalwareAlert> MalwareAlerts { get; init; } = [];

    /// <summary>Gets the repo's open Code Quality Alerts.</summary>
    public IReadOnlyList<CodeQualityAlert> CodeQualityAlerts { get; init; } = [];

    /// <summary>Gets the repo's open Secret Scanning Alerts.</summary>
    public IReadOnlyList<SecretScanningAlert> SecretScanningAlerts { get; init; } = [];

    /// <summary>Gets the Alert Families (<see cref="CountFamily"/> names) that were Not enabled at the repo's last successful Harvest.</summary>
    public IReadOnlyList<string> NotEnabledFamilies { get; init; } = [];

    /// <summary>Gets the repo's counts, one per family and level, as its Harvest counted them.</summary>
    public IReadOnlyList<SignalCount> Counts =>
        new RepoSignals(OpenPrs) { DependabotAlerts = DependabotAlerts, MalwareAlerts = MalwareAlerts, CodeQualityAlerts = CodeQualityAlerts, SecretScanningAlerts = SecretScanningAlerts, NotEnabledFamilies = NotEnabledFamilies }.Counts;

    /// <summary>Gets the repo's Open PR count.</summary>
    public int OpenPrCount => OpenPrs.Count;

    /// <summary>Gets the repo's Malware Alert count.</summary>
    public int MalwareCount => MalwareAlerts.Count;

    /// <summary>Gets the repo's Secret Scanning Alert count.</summary>
    public int SecretScanningCount => SecretScanningAlerts.Count;

    /// <summary>Counts the repo's open Dependabot Alerts of one Severity.</summary>
    /// <param name="severity">The Severity.</param>
    /// <returns>The count.</returns>
    public int DependabotCount(Severity severity) => DependabotAlerts.Count(a => a.Severity == severity);

    /// <summary>Counts the repo's open Code Quality Alerts of one level.</summary>
    /// <param name="level">The level.</param>
    /// <returns>The count.</returns>
    public int CodeQualityCount(CodeQualityLevel level) => CodeQualityAlerts.Count(a => a.Level == level);
}
