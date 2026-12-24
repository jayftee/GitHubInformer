using System.Diagnostics.CodeAnalysis;

namespace GitHubInformer.GitHub;

/// <summary>One item of <c>GET /repos/{owner}/{repo}/dependabot/alerts</c>, trimmed to the fields used.</summary>
/// <param name="Number">The alert number.</param>
/// <param name="HtmlUrl">The alert page on GitHub.</param>
/// <param name="CreatedAt">When it was opened.</param>
/// <param name="SecurityAdvisory">The advisory behind the alert.</param>
[SuppressMessage("Performance", "CA1812", Justification = "System.Text.Json creates it.")]
internal sealed record DependabotAlertItem(int Number, Uri HtmlUrl, DateTimeOffset CreatedAt, DependabotAdvisory SecurityAdvisory)
{
    /// <summary>Gets its state: <c>open</c>, <c>fixed</c>, <c>dismissed</c> or <c>auto_dismissed</c>.</summary>
    public string? State { get; init; }

    /// <summary>Gets when it last changed; closed alerts are listed newest-updated first.</summary>
    public DateTimeOffset UpdatedAt { get; init; }

    /// <summary>Gets when GitHub found it fixed; <see langword="null"/> otherwise.</summary>
    public DateTimeOffset? FixedAt { get; init; }

    /// <summary>Gets when a person dismissed it; <see langword="null"/> otherwise.</summary>
    public DateTimeOffset? DismissedAt { get; init; }

    /// <summary>Gets when a rule dismissed it; <see langword="null"/> otherwise.</summary>
    public DateTimeOffset? AutoDismissedAt { get; init; }

    /// <summary>Gets who dismissed it.</summary>
    public GitHubAccount? DismissedBy { get; init; }

    /// <summary>Gets the dismissal reason, e.g. <c>tolerable_risk</c>.</summary>
    public string? DismissedReason { get; init; }

    /// <summary>Gets the dismissal comment.</summary>
    public string? DismissedComment { get; init; }
}
