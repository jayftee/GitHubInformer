using System.Diagnostics.CodeAnalysis;

namespace GitHubInformer.GitHub;

/// <summary>One item of <c>GET /repos/{owner}/{repo}/pulls</c>, trimmed to the fields used.</summary>
/// <param name="Number">The pull request number.</param>
/// <param name="Title">The pull request title.</param>
/// <param name="HtmlUrl">The pull request page on GitHub.</param>
/// <param name="CreatedAt">When it was opened.</param>
/// <param name="User">Who opened it; absent for a deleted account.</param>
[SuppressMessage("Performance", "CA1812", Justification = "System.Text.Json creates it.")]
internal sealed record PullRequestItem(int Number, string Title, Uri HtmlUrl, DateTimeOffset CreatedAt, GitHubAccount? User)
{
    /// <summary>Gets when it last changed; closed pull requests are listed newest-updated first.</summary>
    public DateTimeOffset UpdatedAt { get; init; }

    /// <summary>Gets when it was closed, merged or not; <see langword="null"/> while open.</summary>
    public DateTimeOffset? ClosedAt { get; init; }

    /// <summary>Gets when it was merged; <see langword="null"/> when not merged.</summary>
    public DateTimeOffset? MergedAt { get; init; }

    /// <summary>Gets who merged it. Only the single pull request endpoint returns it; the list leaves it out.</summary>
    public GitHubAccount? MergedBy { get; init; }
}
