using System.Diagnostics.CodeAnalysis;

namespace GitHubInformer.GitHub;

/// <summary>The <c>rule</c> of a code scanning alert, trimmed to the fields used.</summary>
/// <param name="Id">The rule identifier.</param>
/// <param name="Description">The rule description, used as the alert title.</param>
/// <param name="Severity">The rule severity: <c>none</c>, <c>note</c>, <c>warning</c>, <c>error</c> or null.</param>
/// <param name="SecuritySeverityLevel">The security severity: <c>low</c>, <c>medium</c>, <c>high</c>, <c>critical</c> or null for quality-only findings.</param>
[SuppressMessage("Performance", "CA1812", Justification = "System.Text.Json creates it.")]
internal sealed record CodeScanningRule(string? Id, string? Description, string? Severity, string? SecuritySeverityLevel);
