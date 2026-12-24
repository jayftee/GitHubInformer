using System.Diagnostics.CodeAnalysis;

namespace GitHubInformer.GitHub;

/// <summary>One item of <c>GET /repos/{owner}/{repo}/code-scanning/alerts</c>, trimmed to the fields used.</summary>
/// <param name="Number">The alert number.</param>
/// <param name="HtmlUrl">The alert page on GitHub.</param>
/// <param name="CreatedAt">When it was opened.</param>
/// <param name="Rule">The rule that raised the alert.</param>
[SuppressMessage("Performance", "CA1812", Justification = "System.Text.Json creates it.")]
internal sealed record CodeScanningAlertItem(int Number, Uri HtmlUrl, DateTimeOffset CreatedAt, CodeScanningRule Rule)
{
    /// <summary>Gets when it last changed; closed alerts are listed newest-updated first.</summary>
    public DateTimeOffset UpdatedAt { get; init; }

    /// <summary>Gets when it was fixed; <see langword="null"/> unless fixed.</summary>
    public DateTimeOffset? FixedAt { get; init; }

    /// <summary>Gets when it was dismissed; <see langword="null"/> unless dismissed.</summary>
    public DateTimeOffset? DismissedAt { get; init; }

    /// <summary>Gets who dismissed it; <see langword="null"/> unless dismissed.</summary>
    public GitHubAccount? DismissedBy { get; init; }

    /// <summary>Gets the dismissal reason: <c>false positive</c>, <c>won't fix</c>, <c>used in tests</c> or <c>mitigated</c>.</summary>
    public string? DismissedReason { get; init; }

    /// <summary>Gets the dismissal comment, if any.</summary>
    public string? DismissedComment { get; init; }
}
