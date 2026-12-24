using System.Diagnostics.CodeAnalysis;

namespace GitHubInformer.GitHub;

/// <summary>The <c>security_advisory</c> of a Dependabot alert, trimmed to the fields used.</summary>
/// <param name="Summary">The advisory title.</param>
/// <param name="Severity">The advisory severity: <c>low</c>, <c>medium</c>, <c>high</c> or <c>critical</c>.</param>
/// <param name="Classification">The advisory classification: <c>general</c> or <c>malware</c>; optional, missing means <c>general</c>.</param>
[SuppressMessage("Performance", "CA1812", Justification = "System.Text.Json creates it.")]
internal sealed record DependabotAdvisory(string Summary, string Severity, string? Classification);
