namespace GitHubInformer.Core;

/// <summary>
/// A known vulnerability in a dependency of a Watched Repo, as reported by Dependabot.
/// </summary>
/// <param name="Number">The alert number.</param>
/// <param name="Title">The advisory summary.</param>
/// <param name="Severity">The advisory Severity.</param>
/// <param name="HtmlUrl">The alert page on GitHub.</param>
/// <param name="OpenedAt">When the alert was opened.</param>
public sealed record DependabotAlert(int Number, string Title, Severity Severity, Uri HtmlUrl, DateTimeOffset OpenedAt);
