using System.Diagnostics.CodeAnalysis;

namespace GitHubInformer.GitHub;

/// <summary>One item of <c>GET /repos/{owner}/{repo}/secret-scanning/alerts</c>, trimmed to the fields used. Deliberately has no field for the secret value.</summary>
/// <param name="Number">The alert number.</param>
/// <param name="HtmlUrl">The alert page on GitHub.</param>
/// <param name="CreatedAt">When it was opened.</param>
/// <param name="SecretTypeDisplayName">The secret type's display name.</param>
[SuppressMessage("Performance", "CA1812", Justification = "System.Text.Json creates it.")]
internal sealed record SecretScanningAlertItem(int Number, Uri HtmlUrl, DateTimeOffset CreatedAt, string SecretTypeDisplayName)
{
    /// <summary>Gets when it last changed; resolved alerts are listed newest-updated first.</summary>
    public DateTimeOffset UpdatedAt { get; init; }

    /// <summary>Gets how it was resolved, e.g. <c>revoked</c> or <c>false_positive</c>; <see langword="null"/> while open.</summary>
    public string? Resolution { get; init; }

    /// <summary>Gets when it was resolved; <see langword="null"/> while open.</summary>
    public DateTimeOffset? ResolvedAt { get; init; }

    /// <summary>Gets who resolved it, when GitHub says.</summary>
    public GitHubAccount? ResolvedBy { get; init; }

    /// <summary>Gets the comment left when resolving it, if any.</summary>
    public string? ResolutionComment { get; init; }
}
