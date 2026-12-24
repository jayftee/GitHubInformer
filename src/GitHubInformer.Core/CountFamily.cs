namespace GitHubInformer.Core;

/// <summary>
/// The storage key of each Signal's counts, as kept in Daily Counts and the Snapshot: one per Alert Family, plus Open PR
/// (see <see cref="Signal.CountFamily"/>). Counts are keyed by these names and by Level names as plain strings; a
/// dedicated value type for both is deferred.
/// </summary>
public static class CountFamily
{
    /// <summary>Open PRs; counted at the single level <see cref="CountLevel.All"/>.</summary>
    public const string OpenPr = "OpenPr";

    /// <summary>Dependabot Alerts, excluding Malware Alerts; counted per <see cref="Severity"/> name.</summary>
    public const string Dependabot = "Dependabot";

    /// <summary>Malware Alerts; counted at the single level <see cref="CountLevel.All"/>.</summary>
    public const string Malware = "Malware";

    /// <summary>Code Quality Alerts; counted per <see cref="CodeQualityLevel"/> name.</summary>
    public const string CodeQuality = "CodeQuality";

    /// <summary>Secret Scanning Alerts, default and generic secret types together; counted at the single level <see cref="CountLevel.All"/>.</summary>
    public const string SecretScanning = "SecretScanning";
}
